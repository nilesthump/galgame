# 游戏机 · 安装与编写插件

## 自由闯关与剧情挑战

从标题页打开「游戏机」，选择随包卡带和已解锁的关卡。每张卡有 6 关，过关即可进下一关。每次选关都生成新布局。重新开始（R）保留当前题目，点「换一局」（N）在本关重新出题。每关最高分和解锁进度自动保存在 `profile.json`。剧情中仍用固定布局，成绩不解锁自由关。

| 卡带 | 游戏机 | 剧情挑战 |
| --- | --- | --- |
| 接线深夜档 | 随机关卡，线路逐步加长 | 固定接线板 |
| 流星快递 | 随机星星和障碍，波次逐关加密 | 固定飞行波次 |
| 海底交换机 | 翻转联动信标，点亮全场 | 原有海底光缆接线板 |

《海底交换机》的普通信标同时翻转自身和上下左右的灯，第 3 关起还会出现翻转自身和四个斜邻格的信标。金色连线标出所选信标的联动范围。点同一格两次会抵消。关卡从 3×3 增长到 5×5，超过参考步数后每多一步扣 2 分，通关最低 60 分。

## 安装《星轨弹射》

1. 从 [v2026.12.3 的附件](https://github.com/nilesthump/galgame/releases/tag/v2026.12.3) 下载 `AfterHours-v2026.12.3-orbit.zip`。保持压缩包原样。
2. 在 Windows 或 Android 上打开「游戏机」，点与其他卡片等大的「＋ 导入卡带」。用系统文件选择器选中刚下载的 ZIP。校验通过后，宿主自动解压并刷新列表。
3. 点《星轨弹射》，确认信任来源后开始挑战。拖动星图瞄准，松开发射，五发内击碎全部星晶。点星图结算。键盘也可用左右键瞄准、空格发射、回车结算。
4. 退出本局后，点已导入卡带上的「移除」并确认。更新同一 ID 时先移除旧版，再用「＋」导入新版。最高分按 ID 保留。

新版卡带从游戏机进入时会重新生成星图，重开保留同一张图。三种颜色各对应一条反射路径，同色星晶可以一发打完。剧情换卡仍使用原星图。升级游戏本体不会替换已安装的插件。手动放置的旧版请先移出原目录，再导入新 ZIP。

**只运行可信插件。** 导入和扫描只做格式校验，包括压缩包结构、文件路径、清单、入口文件和关卡数据。此时不执行脚本，也无法据此判断脚本是否安全。确认启动后，GDScript 与宿主共享进程和权限，没有沙箱隔离。脚本死循环也会阻塞整个游戏。只需分享关卡时可以使用下方的纯数据格式。

### Windows 的三种安装方式

以下 `expansions/` 指 `AfterHours.exe` 同目录下的扩展目录。安装版默认位于 `%LOCALAPPDATA%\Programs\AfterHours\expansions\`。开发时使用项目根目录下的 `expansions/`，源码中已包含《星轨弹射》示例。

| 操作 | 安装位置与生效时间 | 移除与重新安装 |
| --- | --- | --- |
| 点「＋」选择 ZIP | 可从下载目录直接选择，安装到 `expansions/<id>/`，完成后刷新游戏机 | 点「移除」。再次安装时用「＋」选中原包 |
| 将 ZIP 直接放入 `expansions/` | 进入游戏机或点「重新扫描」时尝试安装到 `expansions/<id>/`，保留源 ZIP | 点「移除」后，重扫会跳过内容摘要相同的原包，防止刚卸载就自动装回。可用「＋」主动重新导入 |
| 手动放入已解压的目录 | 继续支持原有卡带目录。确认有 `expansions/orbit/manifest.json` 和 `expansions/orbit/main.gd`，然后重新扫描 | 手动目录没有「移除」按钮。移走整个卡带目录再重扫。若该目录对应的 ZIP 也在扫描范围内，请一并移走 |

导入器把安装记录保存在扩展目录里。若玩家修改了卡带文件，菜单移除会中止以保留改动，此时可自行备份后移走文件夹和对应的 ZIP。

这三种方式都无需重编或重启游戏。Android 的「＋」将用户卡带安装到 `user://expansions/<id>/`，详见 [Android 卡带安装](next-mobile.md#安装卡带)。

### ZIP 格式和故障处理

一个 ZIP 只装一款游戏。清单可以是 `manifest.json`、`<文件夹>/manifest.json` 或 `expansions/<文件夹>/manifest.json`。入口脚本及配套文件放在清单所在目录内。ZIP 最大 16 MiB，展开总量最多 32 MiB，最多 512 项。请勿包含链接、越界路径、重名文件或多份清单。已有同一 ID 的卡带时，不会用新包覆盖它。

Windows 游戏机会把损坏的 ZIP 或目录列为独立的不可用卡片。点击会提示「该游戏暂不可用」，其他有效卡带仍可启动。

- 通过「＋」选到无效 ZIP 时，点「重新扫描」可清掉这次的临时卡片。修好 ZIP 后请重新选择。
- 若坏包或坏目录位于 `expansions/`，每次扫描仍会发现它。修复或移走源文件后再重扫。手动解压时先检查 `manifest.json` 是否多嵌套了一层目录。
- 若卡片可用，确认启动后却失败，请检查入口脚本的语法、基类、方法和信号签名。宿主只在确认后执行这部分检查。

## 独立玩法（B）

每款插件独占 `expansions/<目录>/`，至少包含一个 UTF-8 清单和一个 GDScript 入口。不需要安装编辑器、编译项目、在主程序里登记游戏 ID 或修改 `Cabinet.cs`。可以参考 [星轨弹射入口](../expansions/orbit/main.gd) 和 [配套清单](../expansions/orbit/manifest.json)。

下面的最小插件让玩家按空格收集三次信号。创建 `expansions/pulse/manifest.json`。

```json
{
  "format": 1,
  "id": "pulse",
  "kind": "gdscript",
  "entry": "play.gd",
  "title": "电台收信",
  "description": "接收三次信号。",
  "instructions": ["按空格接收一次信号。"],
  "strings": { "status": "按空格收信　%d / 3" }
}
```

把以下内容保存到同目录的 `play.gd`。

```gdscript
extends Control

signal finished(score: int)

var count := 0
var template: String
var message := Label.new()

func start(info: Dictionary) -> void:
    template = info.strings.status
    message.text = template % count
    message.position = Vector2(620, 390)
    message.add_theme_font_size_override("font_size", 34)
    add_child(message)

func _input(event: InputEvent) -> void:
    if event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_SPACE:
        get_viewport().set_input_as_handled()
        count += 1
        message.text = template % count
        if count == 3:
            finished.emit(100)
```

### 接口约定

| 项目 | 约定 |
| --- | --- |
| 入口 | Godot 4.8 GDScript，直接 `extends Control`，无参构造。文件名使用 1–64 个英文字母、数字、下划线或短横线，扩展名 `.gd`。1 字节到 1 MiB，UTF-8，禁止路径跳转和链接 |
| 启动 | 每局新建一个实例。宿主加入场景树后调用 `func start(info: Dictionary) -> void`。请在这里初始化依赖清单的数据，`_ready` 先于它执行 |
| 数据 | `info` 有公共字段、`entry`、`strings` 字符串字典和绝对目录 `folder`。文案放在清单中。额外数据可用 `info.folder.path_join("level.json")` 配合 `FileAccess` 读取。入口用源代码动态创建，不能假设外部资源已被编辑器导入 |
| 随机种子 | 通过 `int(info.get("free_seed", 0))` 读取。剧情为 0，自由游玩为正整数，重开沿用相同值。旧宿主缺少该字段时可沿用固定布局。脚本自行决定如何使用种子 |
| 显示与输入 | 逻辑分辨率 1600 × 900，顶端 78 像素由宿主管理。所有插件节点挂在根控件下，继承处理模式。自行实现绘制、物理、交互和计分。只消费本局使用的输入，保留 Esc、R、Q 和顶栏点击给宿主 |
| 生命周期 | Esc 暂停或恢复，失去焦点自动暂停，R 用同一脚本创建新实例，Q 以 0 分退出。退出后再次启动会重读脚本。更换清单后点「重新扫描」 |
| 返回 | 声明 `signal finished(score: int)`，结束时发出一次。宿主只接收当前局的首次结算，分数限制到 0–100。游戏机更新最高分并返回列表。剧情里可以在挑战页换卡，或把 `arcade.id` 设为默认插件的 ID。分数 90–100 走 `excellent`，60–89 走 `win`，0–59 走 `lose`。开局前跳过走 `skip`。缺少默认卡带时可换一张、直接跳过，或补装后退回上一句再进入挑战。构建时会严格校验默认剧情的依赖 |

插件只报告最终分数。宿主不把操作过程、弹射次数、飞行路线等信息传入剧情。玩家主动中途退出按 0 分结算，开局前主动跳过的玩家不计分。内置游戏失败后回车可接受成绩，R 可重试。插件退出时以已发出的第一次结算为准。

脚本解析或入口签名校验失败时返回菜单或剧情挑战页，详情见 Godot 日志。插件自身的运行时错误由作者处理。

### 自动验证

在 Windows 运行 `pwsh -File tools/export.ps1 -InstallGodot`。打包脚本从干净的临时工程构建，工程中没有脚本插件和输入序列。先测试并封装本体，再将插件单独打包并解压，交给同一份已导出的程序做集成测试。测试开始时插件尚未安装。

测试使用临时存档，模拟选择器返回 ZIP 文件路径，检查坏包提示和有效包安装，再将 ZIP 放入扩展目录并触发扫描。还会取消和确认启动、暂停、重开，按 [独立输入序列](../tests/orbit.json) 发送正常按键。检查 100 分落盘、再次启动和退出、移除后列表恢复，并比较 EXE、PCK、主程序集的 SHA-256。成功日志包含 `AFTERHOURS_PLUGIN_OK`。没有样例插件目录时可单独构建本体。

## 内置玩法（A）和纯数据卡带

在 Windows 可执行文件旁的 `expansions/` 下新建文件夹，例如 `expansions/harbor`。把下面的内容以 UTF-8 保存为该文件夹内的 `manifest.json`，在游戏机点「重新扫描」就能找到《港口支线》。也可以把这个文件夹压缩为 ZIP，使用「＋」导入。

```json
{
  "format": 1,
  "id": "harbor",
  "kind": "cable",
  "title": "港口支线",
  "description": "把栈桥上的电话接进灯塔。",
  "instructions": [
    "点击线缆，每次顺时针旋转九十度。",
    "让电流从左上进入，从右下离开。"
  ],
  "board": ["─┐.", ".└─"],
  "turns": ["010", "030"]
}
```

这个示例只需旋转中间一列。上格转三次，下格转一次即可接通。换成自己的文案和布局，就得到一张新卡带。删除对应的扩展文件夹可以移除卡带。这种卡带只提供数据，逻辑由内置的 C# 玩法执行。

## 扫描范围

| 路径 | 用途 |
| --- | --- |
| `content/languages/<代码>/cabinet.json` | 当前语言的游戏机公共按钮、状态和规则提示 |
| `content/languages/<代码>/games.json` | 内置卡带、随包的 `relay` 和配套示例 `orbit` 的译文 |
| `content/languages/<代码>/ui.json` | 宿主的游戏机菜单、自由玩法简介和关卡名 |
| `content/arcade/cable/manifest.json` | 内置接线玩法 |
| `content/arcade/dash/manifest.json` | 内置飞行玩法 |
| `expansions/*.zip` | Windows 游戏机自动导入的 ZIP，仅检查扩展目录这一层 |
| `expansions/orbit/manifest.json` | 独立安装的脚本插件《星轨弹射》 |
| `expansions/relay/manifest.json` | 随包的《海底交换机》，剧情接线、自由闯关联动信标 |
| `expansions/<自选目录>/manifest.json` | 其他扩展 |
| `user://expansions/<id>/manifest.json` | Android 用户导入的卡带 |

目录扫描只检查各卡带根目录的直接子文件夹，按目录名排序，内置优先。重名 ID 保留第一份有效记录。每份清单最大 64 KiB。脚本插件只能放在扩展目录。剧情挑战只会列出有效卡带。

## 清单公用字段

使用标准 JSON，键名区分大小写。请勿添加未知字段。每张卡带的清单都要提供标题、简介和玩法提示。下表中的文字长度限制用于校验清单。

| 字段 | 格式 |
| --- | --- |
| `format` | 整数 1 |
| `id` | 小写英文字母开头，余下可含小写字母、数字、下划线、短横线，最长 32 位。新增卡带务必换一个 ID |
| `kind` | 纯数据卡带选 `cable` 或 `dash`，脚本插件选 `gdscript` 并指定 `entry`，按需提供 `strings` |
| `freePlay` | 可选，仅用于纯数据卡带。省略或留空时游戏机沿用清单中的固定关卡。`cable` 卡带可选 `cable` 或 `tide`，`dash` 卡带可选 `dash` |
| `title` | 标题，1～12 字 |
| `description` | 一句话简介，1～32 字 |
| `instructions` | 1～5 行操作提示，每行 1～18 字 |

例如 [海底交换机](../expansions/relay/manifest.json) 同时设置 `"kind": "cable"` 和 `"freePlay": "tide"`。仍须提供有效的 `board` 和 `turns`，供剧情挑战使用。只想制作一张固定图时，复制随包清单后删掉 `freePlay`。

### 语言和卡带文案

在标题页或对话中打开「设置 → 语言」。下次进入游戏机或剧情挑战时，公共按钮和提示采用选中语言的 [cabinet.json](../content/languages/zh-CN/cabinet.json)。自制卡带保留清单中的标题、简介、操作说明及脚本 `strings`，无需修改宿主语言包。

维护随包内容时，先保证清单本身有效，再编辑各语言包的 [games.json](../content/languages/zh-CN/games.json)。[Catalog](../src/Arcade/Catalog.cs) 校验清单后按 ID 应用译文。外部目录中只对采用 `cable` 和 `freePlay: tide` 的 `relay`、以及 `strings` 键集合匹配的 `orbit` 脚本应用配套翻译。译文不会改变关卡或评分。翻译脚本提示时保留 `%d` 等格式参数，详见[编写语言包](../README.md#编写语言包)。

### cable · 接线

`board` 按行描述**已接通**的线路，2～6 行，3～8 列，所有行等宽。每格使用 `─ │ ┌ ┐ └ ┘` 中的一种线段，或用英文句点标记损坏格。电流从左上角左侧进入，从右下角右侧离开。允许额外的干扰线路。

`turns` 是同尺寸的字符串数组。每个数字 `0`、`1`、`2`、`3` 表示将该格顺时针转多少个直角，生成初始盘面。加载时同时验证原线路可通、打乱后未通。

鼠标点格子或方向键选格后按空格旋转。按设计路线还原的最少顺时针转数为参考步数，超过后每多一步扣 2 分，通关得 60～100 分。

### dash · 飞行

复制 `content/arcade/dash` 到 `expansions`，换一个 ID，即可修改夜航关卡。

| 字段 | 格式 |
| --- | --- |
| `waves` | 依次到来的 4～100 排目标。每排 3～7 条航道，等宽。用 `o` 表示星星，`x` 表示障碍，`.` 表示空位。每排至少留出一个可通过的位置 |
| `goal` | 目标星数，至少 1，最多为有星星的排数 |
| `lives` | 初始耐久，1～5 |
| `intervalMs` | 两排目标的间隔，600～2000 毫秒 |

用鼠标或左右键切换航道。撞到障碍会扣一点耐久。集齐星星即通关，每损失一点耐久扣 10 分，最低 60 分。用尽耐久或在终点前没集齐可以重试。请实际试玩自建关卡，确认移动时间足够。

## 内置玩法的运行时

`Catalog.Scan` 返回可用卡带。纯数据卡带传给 `Cabinet.Start` 后，柜机接管当前输入。失焦会暂停，Esc 切换暂停，R 重开，Q 放弃。失败时可以重试。通关确认后回调得分，未通关时主动退出回调 0。小游戏自身不写存档，由调用方处理结果并释放柜机节点。
