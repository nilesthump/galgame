# 《零点续币》构件设计

**当前源码**　[总体架构与验证](architecture.md) · [卡带协议](arcade.md) · [返回首页](../README.md)

排查问题时先区分三个对象。`Book` 描述所有可能的剧情，`Session` 记录这个周目走到了哪一句，`Main` 把该位置呈现给玩家。换页可以销毁当前控件，剧情位置和持久化进度各有自己的生命周期。

## 1. 代码依赖和职责

```mermaid
flowchart TD
    Root["Main · Godot Control"] -->|推进剧情| State["Session"]
    Root -->|文件读写| IO["Saves"]
    Root -->|发现卡带| Index["Catalog"]
    Root -->|加载或切换| Pack["LanguagePack"]
    State --> Graph["Book 与 Episode"]
    Graph -->|按 ID 绑定正文| Pack
    Index -->|读取卡带文案| Pack
    State --> Profile["Profile"]
    IO --> Data["Slot 与 Profile 文件"]
    Index --> Cart["Cartridge 清单"]
    Cart -->|宿主传入所选卡带| Play["StartCabinet"]
    Play -->|内置规则| A["Cabinet"]
    Play -->|独立脚本| B["PluginHost"]
    A --> Logic["Cable、Dash 或 Tide"]
    B --> Script["外部 Control 实例"]
```

箭头表示主要调用或数据依赖。图中的 `PluginHost` 是 [Main 分部类](../src/PluginHost.cs) 的文件名。宿主可直接访问共享字段，修改同名回调时要一起检查其他分部文件。

| 构件 | 拥有的状态 | 关键入口和责任 |
| --- | --- | --- |
| [Main.cs](../src/Main.cs) | `_page`、`_surface`、`_escape`、图片缓存 | `_Ready` 初始化。每次 `Screen` 隐藏旧页面并排队释放，创建新容器，更新返回动作 |
| [Languages.cs](../src/Languages.cs) | `_defaultLanguage`、`_language` | `InitializeLanguages` 加载简体中文及上次选择的语言。`Languages` 显示列表，`ApplyLanguage` 重建剧情、恢复当前进度并切换界面字体和文字 |
| [LanguagePack.cs](../src/Core/LanguagePack.cs) | 语言名称、界面、游戏机、卡带和剧情文本 | `Discover` 读取各包的 `language.json`，`Load` 加载并校验整包，`Bind` 按场景 ID 及行序组装 `Episode` |
| [Dialogue.cs](../src/Dialogue.cs) | 打字、自动播放、剧情倍速和快进计时器 | `ShowLine` 根据当前节点绘制，`Advance` 决定是否切页。倍速只作用于打字和自动推进。确认跳过本节后仍保留签名、分支、挑战及结局交互 |
| [Badge.cs](../src/Badge.cs) 与 [Menus.cs](../src/Menus.cs) | 签名输入、档位和菜单状态 | 读档先尝试恢复临时 `Session`，补签确认后再替换 `_run`。设置和相册访问 `Profile` |
| [Updates.cs](../src/Updates.cs) 与 [ReleaseCheck.cs](../src/Core/ReleaseCheck.cs) | 设置页的一次手动检查 | 读取官网的 [version.json](github.md#检查更新)，先比较版本，版本相同时只比较本平台构建号。离开页面后忽略旧响应，玩家确认后才用已校验的版本号构造本仓库的发布页地址 |
| [Book.cs](../src/Core/Book.cs) | `Start` 和 `Nodes` | 启动时装配、展开并校验外部剧情。`Episode.Paths()` 枚举静态出口 |
| [Session.cs](../src/Core/Session.cs) | `At`、`Past`、`Hero` 和共享的 `Profile` 引用 | `Step`、`Choose`、`Settle`、`Undo`、`Restore` 操作位置。该文件也包含独立的文件读写类 `Saves` |
| [Music.cs](../src/Music.cs) 与 [Movies.cs](../src/Movies.cs) | 常驻音乐播放器和当前短片 | `Cue` 选曲，`FadeMusic` 每帧混音，`PlayMovie` 管理短片、解锁和返回动作 |

`src/Core`、[Catalog](../src/Arcade/Catalog.cs)、[Cable](../src/Arcade/Cable.cs)、[Dash](../src/Arcade/Dash.cs)、[Tide](../src/Arcade/Tide.cs) 和 [FreeBoards](../src/Arcade/FreeBoards.cs) 仅依赖 .NET。新增规则时，将可独立检查的数据和计算留在这些文件中，将 Godot 控件、输入事件和媒体播放放在宿主一侧。[Checks.csproj](../tests/Checks.csproj) 会把这些纯 C# 源码编入独立测试程序。

## 2. 剧情文件怎样进入存档

```mermaid
flowchart TD
    Files["分章场景 JSON"] --> Parse["解析 Episode 并登记唯一 ID"]
    Parse --> Bind["按源 ID 和行序合并"]
    Text["语言包的 story/*.json"] --> Bind
    Bind --> Normal["普通场景"]
    Bind --> Shared["按文件名排序的共享往事"]
    Normal --> Join["展开 memories 并接回 next"]
    Shared --> Join
    Join --> Check["检查出口、资源与解锁条件"]
    Check --> Graph["Book.Nodes"]
    Graph --> Position["Position · 节点键和行号"]
    Position --> Save["Slot · 当前与历史位置"]
```

一个 session 文件存放一场戏的演出和分支。每个[语言包](../README.md#编写语言包)在 `story/*.json` 中以原始场景 ID 提供对应文字。运行时的 `Session` 对象管理整个周目。247 个场景文件包含 23 个共享往事文件。按各个入口展开后，224 个普通节点加上 153 个往事节点，共有 377 个可供存档定位的节点。

「跳过本节」只处理当前节点的文字对话。静态 CG 和视频期间，不提供剧情倍速和跳过本节按钮。`Episode.WarnOnSkip` 根据 `important`、签名、选项、挑战、结局及演出信息决定是否显示红字提醒。确认后，`Session.SkipToBoundary()` 把位置移到本节最后一句。普通节点可进入下一节，交互节点仍需玩家操作，结局保留最后一句。取消跳过则保持原位置。

**实际例子。** [gpt_recall](../content/story/01_gpt/04_gpt_recall.json) 声明 `memories: ["memory_gpt"]` 和 `next: "gpt_return"`。装配时，`Book.LoadSessions` 把 [memory_gpt](../content/story/memory_gpt) 的四场戏接到该入口后面。第一场在[语言包](../content/languages/zh-CN/story/memory_gpt.json)中的键是 `gpt_memory_01`，展开后的运行时键是 `gpt_recall.gpt_memory_01`。另一条线引用同一份文件时，键的前缀随入口变化。读档无需额外保存返回栈。

| 字段或操作 | 运行时约定 | 维护时容易遗漏的地方 |
| --- | --- | --- |
| `id` 和 `lines` | 源 ID 只含 ASCII 字母、数字或下划线，忽略大小写判重。引用按实际大小写查找。场景每行含说话人和可选动作，`Bind` 将语言包同一行的正文插入第二项 | 更名会影响跳转或旧档。行号从 0 开始，前插一行可能使旧档合法却错位 |
| `signature` 和 `{hero}` | 签名只在起始场景的末行触发。新签名先过滤表情、所有空白、零宽及其他不可见字符，再限制为 12 个 Unicode 标量值。提交时拒绝空名、非法字符和占位符本身，已有签名的旧档保留原名 | `Sign` 每局只成功一次。角色称呼用完整输入，签名前的台词不得引用姓名 |
| `next` 和 `memories` | `Step` 优先移到下一行，末行才沿 `next` 转移。往事只在装配阶段获得出口 | 共享文件不能自带出口或嵌套往事。普通文件改名不影响 ID，往事文件改名可能改变顺序 |
| `choices` 和 `requires` | 1 至 4 个选项，至少一个无门槛。按顺序绑定语言包的选项文字后，`Available` 过滤未解锁项，`Choose` 再次检查 | 译文必须包含隐藏选项。`Paths()` 包含未解锁出口，仅按其枚举不能判断玩家此刻可走的路线 |
| `arcade` 和 `ending` | 挑战由 `Settle` 跳转。场景的 `ending.id` 由 `Unlock` 加入 `Profile.Endings`，语言包的 `ending` 字符串提供显示名 | `next`、`choices`、`arcade`、`ending` 四类出口必须且只能选一类。改结局 ID 还会影响门槛和相册 |

**运行中切换语言。** 列表重扫只读各目录的名称。选择后，`LanguagePack.Load` 对照缓存的简体中文包检查键名、文本行数与占位符。`ApplyLanguage` 先调用 `Book.Open`，再通过 `Snapshot` 和 `Restore` 将当前位置、工牌姓名与回退历史带到新周目对象。若恢复失败或历史条数减少，放弃切换。成功后刷新设置页，将语言代码写入 `profile.json`。返回剧情时从同一行重新显示。

## 3. 游戏机与结果契约

```mermaid
sequenceDiagram
    participant H as Main 宿主
    participant C as Catalog
    participant G as 本局游戏
    participant S as Session
    H->>C: 扫描内置与扩展目录
    C-->>H: 返回有效卡带和警告
    alt 挑战前跳过
        H->>S: Settle(null)
    else 进入游戏
        alt A 内置玩法或数据关卡
            H->>G: Cabinet.Start 并传入回调
            G-->>H: completed(score)
        else B 玩家已确认插件来源
            H->>G: 创建 Control 并连接 finished
            H->>G: start(info)
            G-->>H: finished(score)
        end
        H->>H: 处理本局成绩
        alt 来自剧情
            H->>S: Settle(score)
        else 自由闯关
            H->>H: 保存分关最高分，可继续下一关
        else 其他自由卡带
            H->>H: 返回卡带列表
        end
    end
```

**发现与导入**　[系统选择器](../src/MobileFiles.cs)和 Windows 手动放包共用 [ZIP 导入器](../src/Core/MobileFiles.cs)。[Catalog.Scan](../src/Arcade/Catalog.cs) 从当前语言包取得公共文案，依次检查内置、随包和用户卡带。先通过校验的 ID 优先。`Cartridge.Localize` 为[配套卡带](arcade.md#语言和卡带文案)应用译文。Windows 游戏机还扫描 `expansions/*.zip`。安装前先在临时目录检查清单与入口，保留原包。异常路径单独回传给[游戏机](../src/Menus.cs)绘制红叉卡片，不参与启动、成绩或剧情换卡。脚本只有在玩家确认后才会编译执行。启动失败会将该卡标记为不可用，重新扫描可重试。

**启动。** `External` 标记目录来源，`kind` 决定固定关卡的规则或脚本入口。数据卡带可另填 `freePlay`。例如 [relay](../expansions/relay/manifest.json) 在剧情中使用固定接线板，在游戏机中使用 `tide` 联动信标。[orbit](../expansions/orbit/main.gd) 在玩家确认后才会加载，剧情收到 `free_seed = 0`，自由局收到正整数种子。

**关卡。** 每张启用 `freePlay` 的数据卡带有 6 关。`FreeBoards` 根据关号和种子生成接线板或飞行波次。`Tide` 从全亮状态反推初始局面，每次点击翻转一组灯。重试复用种子，换一局更换种子。即使卡带 ID 相同，剧情成绩也不会解锁自由关。

| 契约 | A · 内置规则 | B · 独立玩法 |
| --- | --- | --- |
| 实例 | [Cabinet](../src/Arcade/Cabinet.cs) 接管当前输入。接线用端口位掩码追踪通路，飞行按最多 1/120 秒的子步判定碰撞 | [PluginHost](../src/PluginHost.cs) 重新检查并加载入口，要求直接继承 `Control`，接收 `start(info: Dictionary)` 并声明 `finished(score: int)` |
| 暂停与重开 | `Cabinet` 持有准备、运行、暂停、胜负和关闭状态。重试时用相同布局创建新规则对象 | 宿主控制根节点的 `ProcessMode`。重开沿用已加载的脚本和原种子并新建实例，下一次从列表启动才重读源文件 |
| 结算一次 | `Close` 清空回调后再调用它，宿主释放柜机 | `Finish` 比对当前实例，清理后将分数限制为 0 至 100，忽略旧实例或重复信号 |
| 用户放弃 | 未获胜时退出返回 0，已胜利时退出保留成绩 | 宿主的退出动作返回 0，取消启动授权则回到之前的选择页 |

**分支。** `ArcadeResult` 按实际游玩的卡带 ID 更新最高分。剧情仍由当前场景的 `Challenge.Result(int?)` 决定，换卡不会替换这四个出口。以 [gpt_game](../content/story/01_gpt/18_gpt_game.json) 为例，默认卡带是 `dash`，换成 `orbit` 后同样适用下表。

| 值 | 出口 | 结果场景 | 视频 | 音乐 |
| --- | --- | --- | --- | --- |
| 90–100 | `excellent` | [gpt_best](../content/story/01_gpt/19_gpt_best.json) | `gpt_1` | `gpt` |
| 60–89 | `win` | [gpt_win](../content/story/01_gpt/20_gpt_win.json) | `gpt_1` | `gpt` |
| 0–59 | `lose` | [gpt_lose](../content/story/01_gpt/21_gpt_lose.json) | `gpt_2` | `memory` |
| `null` | `skip` | [gpt_skip](../content/story/01_gpt/22_gpt_skip.json) | 无 | `gpt` |

## 4. 先记录结果，再播放视频

```mermaid
sequenceDiagram
    participant H as 宿主
    participant S as Session
    participant F as Saves
    participant V as 视频播放器
    H->>S: Settle 并移到结果节点首行
    H->>F: 写入自动档 slot-0
    opt 结果节点指定了可播放的视频
        H->>V: 选曲并启动播放
        H->>F: 首次播放时保存视频解锁
        V-->>H: 播完或玩家略过
    end
    H->>H: ShowLine 显示结果台词
```

`Settle` 的顺序决定了读档语义。游戏在挑战前和结果节点首行各尝试保存一次。保存成功后，中途关闭小游戏会回到挑战位置，在视频中退出则会回到结果台词。加载存档直接调用 `ShowLine`，不会自动重播短片。单纯在普通 `next` 目标上添加 `movie` 也不会触发这条播放路径。

- `PlayMovie` 的结束回调由 `closed` 防止重复执行。正常模式下，缺文件或无法启动会提示并继续。播放超过 15 秒仍未结束时，看门狗会结束播放。引入更长的短片需同步评估这项限制和导出脚本的测试超时。
- `ShowLine`、隐藏界面和存档缩略图共用 `DrawScene`。`Episode.StageAt` 从当前位置向前找同一场内最近的女主及她最近的[动作](characters.md#对话立绘)，按背景、透明立绘和界面顺序绘制。旁白与玩家台词不换人。场景没有女主出场时只画背景。
- 结局背景 `cg_*` 直接显示整幅图。结算有 `still` 时，先显示定格，遇到本场第一条带动作的台词再回到普通背景。恢复和回退都根据当前行重算，存档不用额外记录演出状态。
- `Cue` 忽略与当前相同的曲目 ID。换曲时从当前混音开始，1.25 秒内完成交叉淡化。视频与其结果台词共用曲目。相册播放按视频 ID 查找关联场景，因此同一短片的所有引用必须使用相同 `bgm`。

## 5. 存档兼容与恢复

| 文件 | 内容 | 生命周期 |
| --- | --- | --- |
| `slot-0.json`、`slot-1.json` 到 `slot-6.json` | `current`、`past`、`saved`、`hero` | 自动档和六个手动档。每档独立记录姓名与位置，历史最多 512 条 |
| `profile.json` | `endings`、`movies`、`best`、`stageBest`、`language`、`music`、`speed`、`playbackRate`、`fullscreen` | 跨周目共享。`language` 默认 `zh-CN`，`speed` 为设置中的文字速度，`playbackRate` 为剧情倍速，旧档默认 1×。读档和回退不会降低最高分或撤销已解锁内容 |

`best` 按卡带 ID 保存最高分。`stageBest` 仅记录自由闯关，以 `卡带ID:关号` 为键，例如 `"relay:3": 94` 表示《海底交换机》第 3 关最高 94 分。`Profile.Cleared` 从第 1 关起连续统计 60–100 分的记录，开放下一关。旧档缺少此字段时从第 1 关开始。

`Saves.Write` 先写同目录的 `.json.tmp`。新档用 `File.Move`，覆盖已有档用 `File.Replace` 并保留上一版 `.json.bak`。写入失败会在界面提示。自动档、手动档与全局进度分别写入，跨文件没有事务保证。

1. `Saves.Read` 先读主文件，读取或反序列化失败时会尝试备份。使用 camelCase 字段名，未声明的 JSON 属性会被拒绝。新增字段应允许旧档缺失，并在发布前测试旧档。
2. `Session.Restore` 检查当前位置是否存在且行号有效，过滤无效历史并保留最后 512 条。**主文件能解析但节点失效时，恢复会失败，不会自动再试备份。**
3. `Load` 先构造候选周目。旧档缺少有效姓名时，补签确认后才继续，手动旧档也会回写姓名。取消补签不会把候选周目写入自动档。

## 6. 维护时怎样定位故障

| 可观察现象 | 优先检查 | 可复用验证 |
| --- | --- | --- |
| 启动报场景或字段错误 | `Book.Open` 及异常中的路径、节点 ID 和字段名。检查大小写、出口数量与引用 | `CheckSessions`、`CheckStory` |
| 语言不在列表中或无法切换 | 先查目录名和 `language.json`，再对照默认包检查键名、行数、选项及占位符，最后核对场景 ID 和动作格式 | `CheckLanguages`、`SmokeLanguages`，自制包需实际选中验证 |
| 读档跳错句或回忆结束走错线 | 旧档的 `current.node`、`current.line`，入口 ID、共享文件顺序和 `next` | `CheckName`、`CheckSaves`，另取上一版真实档位验证 |
| 列表为空或新插件不出现 | 公共文案、清单层级、重复 ID 和 `Catalog.Scan` 的警告。确认在插件目录上一级执行扫描 | `CheckArcade`、`CheckPlugins` |
| 插件能显示却无法启动 | 确认来源后检查入口的类、方法、信号签名及 Godot 日志。脚本与宿主共用进程，不能依赖宿主隔离脚本错误 | [PluginCheck.cs](../src/PluginCheck.cs) 和 [orbit.json](../tests/orbit.json) |
| 视频缺失或音乐不切换 | 先查结果节点 `movie`、`bgm`、`track.*` 和文件路径，再查播放启动与解码。正常模式下无法加载的曲目会被跳过 | `CheckResults`、`CheckMusic`、`SmokeMovie` 和 `SmokeMusic` |

测试入口见 [Program.cs](../tests/Program.cs)，运行命令见[总体架构](architecture.md)。运行时允许玩家移除默认卡带或出现短片缺失，构建测试会向 `Book.Open` 传入卡带 ID 集合，从而严格检查默认卡带与视频依赖。
