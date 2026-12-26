# 《零点续币》总体架构

**当前源码 · Windows x64 与 Android ARM64**　[构件设计](components.md) · [卡带接口](arcade.md) · [构建与协作](github.md) · [返回首页](../README.md)

游戏在一个 Godot 4.8 .NET 进程内运行。C# 宿主负责界面、剧情、内置玩法和存档。剧情和素材随游戏安装在本地，进度写入各平台的用户数据目录。正常游玩无需连接 GitHub、登录账号或启动数据库。

## 运行边界

图中实线表示运行时调用或读写，虚线表示返回小游戏成绩。自由游戏和剧情挑战都由宿主启动。只有玩家在设置页点击「检查更新」时，宿主才会读取 GitHub Pages 上的 [version.json](https://nilesthump.github.io/galgame/version.json)。检查过程不调用 GitHub API，断网或检查失败均可继续游玩。

```mermaid
flowchart TD
    User["玩家"] -->|键鼠或触控| Host["Godot 主场景 · Main"]
    Host -->|加载并推进| Story["剧情 · Book 与 Session"]
    Host -->|调用| Screen["界面与影音演出"]
    Host -->|保存和恢复| Save["存档 · Saves"]
    Story -->|读取| Scripts["场景与分支 JSON"]
    Story -->|按场景 ID 取正文| Language["当前语言包"]
    Screen -->|菜单与提示| Language
    Screen -->|读取| Media["图片、音乐和视频"]
    Screen -->|手动检查更新| Manifest["GitHub Pages · version.json"]
    Screen -->|玩家确认下载| Browser["浏览器打开 GitHub 发布页"]
    Screen -->|选择卡带| Games["游戏机 · 扫描与启动"]
    Games -->|公共及配套卡带文案| Language
    Games -->|关卡数据| Builtin["A · 接线、飞行和信标联动"]
    Games -->|确认信任后| Plugin["B · GDScript 插件"]
    Save -->|读写| Disk["当前用户的 JSON 文件"]
    Builtin -.-> Result["本局得分"]
    Plugin -.-> Result
    Result -.-> Host
```

`Main`、界面和影音在代码中属于同一个分部类。图中将职责分开，便于定位修改。独立小游戏和宿主共享进程权限。**只运行可信插件**，脚本的死循环也会阻塞宿主。

### 运行目录决定数据归属

| 位置 | 所有者和用途 | 更改何时生效 |
| --- | --- | --- |
| `AfterHours.exe`、`AfterHours.pck`、`data_AfterHours_windows_x86_64/` | Godot 启动器、场景与 .NET 运行库，含 `AfterHours.dll` | 修改 C#、主场景或引擎配置后，重新导出成套程序 |
| [content/languages/](../content/languages) | 按语言代码分目录，包含界面、剧情、游戏机与配套卡带文案 | 启动时读取默认包与选中包。可在「设置 → 语言」重扫列表并切换 |
| [content/story/](../content/story) | 所有语言共用的场景 ID、说话人、动作、资源和分支 | 启动和切换语言时与相应文案一起装配 |
| [assets/](../assets) | WebP 图片、Ogg Vorbis 音乐、Ogg Theora 视频 | 启动时加载音乐，图片按需缓存，视频按文件播放。替换后重启可避免混用新旧素材 |
| [content/arcade/](../content/arcade)、[expansions/](../expansions) | 内置卡带、外部关卡与脚本 | 游戏机和挑战页读取可用目录。Windows 进入游戏机或手动重扫时还尝试安装 ZIP。脚本只在确认启动后执行 |
| `user://saves/` | 用户进度、跨周目解锁与设置 | 随读写生效，升级时保留 |

在编辑器里，根目录由 `res://` 转为本地路径。Windows 导出后，[Main._Ready](../src/Main.cs) 以可执行文件所在目录为根，启动游戏时的工作目录不会改变查找位置。Windows 默认存档位于 `%APPDATA%/Godot/app_userdata/AfterHours/saves/`。修改 [project.godot](../project.godot) 的项目名之前，要安排旧存档目录迁移。

### Windows 卡带导入与发现

[游戏机](../src/Menus.cs) 在 Windows 和 Android 上都提供与游戏卡片等大的「＋ 导入卡带」。[文件选择器](../src/MobileFiles.cs) 将选中的 ZIP 交给[导入器](../src/Core/MobileFiles.cs)。Windows 还允许玩家直接管理程序旁的 `expansions/` 目录。

```mermaid
flowchart TD
    Picker["＋ 选择 ZIP"] --> Check{"暂存解包并校验"}
    Scan["进入游戏机或重新扫描"] --> Zip["检查 expansions/*.zip"]
    Zip --> Check
    Check -->|有效且未安装| Install["移动到扩展目录"]
    Scan --> Folder["保留原有卡带目录"]
    Folder --> Index{"读取清单和入口文件信息"}
    Install --> Index
    Check -->|损坏| Bad["不可用卡片"]
    Index -->|无效| Bad
    Index -->|有效| List["可用卡带"]
    List --> A["内置规则或数据关卡"]
    List -->|确认来源| B["载入独立玩法脚本"]
```

1. **安装。** 每个 ZIP 只允许一张卡带。校验通过后将暂存目录移动到 `expansions/<id>/`，不覆盖已有 ID。Windows 会保留源 ZIP。通过菜单移除自动导入的卡带后，后续扫描跳过相同摘要的原包，玩家仍可用「＋」主动装回。手动放入的已解压目录由玩家自行管理。
2. **发现。** [Catalog](../src/Arcade/Catalog.cs) 读取目录，游戏机为损坏的 ZIP 或目录单独显示不可用卡片。点它只提示「该游戏暂不可用」，不会启动或结算。选择器导入失败产生的临时卡片在重扫时清除，留在 `expansions/` 的错误项则会再次检出。剧情只接收可用卡带。
3. **执行。** 导入和扫描只校验格式，无法证明脚本安全。玩家确认信任来源后，[PluginHost](../src/PluginHost.cs) 才加载 GDScript 并检查入口签名。脚本与宿主共享进程权限，没有沙箱。包结构、移除和异常恢复见[卡带指南](arcade.md)。

### Android 平台适配

[构建脚本](../tools/android/build.py) 将 `assets/`、`content/`、`expansions/relay/` 与 `credits/` 打进 APK。启动时 [Main](../src/Main.cs) 在读取 UI 和剧情之前调用 [InitializeMobileContent](../src/MobileFiles.cs)，把解包后的绝对路径交给原有的 C# 文件读取逻辑。

| 位置 | 用途 |
| --- | --- |
| `res://bootstrap/base.zip`、`base.sha256` | 随包只读内容和摘要。相同版本号重打包也能按内容区别更新 |
| `user://base/<摘要>/` | 可复用的基础内容。首次或摘要变化时在 `base/staging/` 校验解包，完成后再切换目录 |
| `user://expansions/<id>/` | 独立导入的用户卡带。基础内容更新不触碰此目录和 `user://saves/` |
| `user://expansions/.afterhours-stage-<令牌>/` | [导入器](../src/Core/MobileFiles.cs) 在扫描器忽略的临时目录校验 ZIP，通过后改名为卡带 ID。Windows 在程序的 `expansions/` 下执行同样的操作 |

[移动端布局](../src/MobileLayout.cs) 将 1600 × 900 交互画布等比放入安全区，背景延伸至视口边缘。[游戏机](../src/Menus.cs) 的「＋」打开原生文件选择器，Godot `FileAccess` 读取系统返回的 URI。[Catalog](../src/Arcade/Catalog.cs) 依次扫描内置卡带、随包扩展、用户卡带。启动脚本仍需确认来源，A、B 共用下方的结算路径。

切后台时停止自动推进，暂停小游戏与场景树，写入已签名周目的自动档和全局设置。恢复后重新计算安全区。进程被回收时按磁盘断点恢复，未结算的挑战回到开局前，已结算则回到结果台词。

## 一次游玩的数据流

```mermaid
flowchart TD
    Start["启动 · 读取用户设置和外置内容"] --> Title["标题页"]
    Title -->|新游戏| Sign["序章 · 工牌签名"]
    Title -->|继续或读取| Resume["恢复节点和行号"]
    Sign --> Scene["根据行号还原场景、动作、台词与配乐"]
    Resume --> Scene
    Scene -->|走到末行| Exit{"场景出口"}
    Exit -->|next| Scene
    Exit -->|choices| Choice["按已解锁结局筛选选项"]
    Choice --> Scene
    Exit -->|arcade| Challenge["选择卡带或跳过"]
    Challenge --> Reaction["进入结果节点并自动存档"]
    Reaction -->|可选视频结束或略过| Scene
    Exit -->|ending| Finale["解锁结局并保存进度"]
    Finale --> Title
```

1. [Main.tscn](../Main.tscn) 挂载 `Main`。启动时读取 `Profile`，[加载语言](../src/Languages.cs)并装配剧情图，准备音乐并显示标题。若上次选择的语言包缺失或校验失败，改用默认的简体中文。默认包、剧本或必要依赖校验失败时，启动流程进入错误页。
2. 新游戏从 [index.json](../content/story/index.json) 指向的 `door` 开始。签名完成后进入 `door_reply` 并写自动档。签名前退出保留原自动档。没有姓名的旧档先补签，再回到原来的位置。
3. `Session` 保存当前节点、行号、回退历史和姓名。`Main` 按当前节点显示场景。剧情倍速只影响文字显示与自动推进的计时，不改变配乐、CG 演出和小游戏的速度。确认跳过本节时，仍须由玩家签名、选择分支或处理挑战。结局节点停在最后一句。进入新节点、挑战前、结算后及正常退出等时机会更新自动档。
4. 结局、已播放视频、卡带最高分和偏好设置由 `Profile` 跨周目保留。例如 [meet](../content/story/00_opening/13_meet.json) 的隐藏选项检查五个个人结局 ID。完成五条线后，重读分线前的存档也可使用该选项。

标题页的「游戏机」按卡带的 `freePlay` 进入自由闯关。三张随包卡带各有 6 关，按关号和本局种子生成布局。重试沿用原局，换一局重新取种子。各关最高分和解锁进度写入 `Profile`，不推进 `Session`。剧情挑战继续读取清单里的固定关卡，只按结算结果推进剧情。脚本卡带通过 [`info.free_seed`](arcade.md#接口约定) 区分两种入口。

「回忆相册」可回看已解锁的插画、视频，也可进入点唱机。这些操作无需创建新周目。

玩家在标题或对话的「设置 → 语言」选择语言时，宿主用新文本重新装配 `Book`。若正在游玩，先将当前进度快照恢复到新 `Session`，确认当前位置和回退历史可以保留，再更新界面和语言偏好。切换失败时继续使用原语言。具体目录与格式见[编写语言包](../README.md#编写语言包)。

## 改动会影响哪里

| 维护任务 | 修改入口 | 需要保持的行为 |
| --- | --- | --- |
| 改一段对白或增加语言 | [语言包目录](../content/languages)、[LanguagePack](../src/Core/LanguagePack.cs) | 各包的键名、占位符、行数与选项次序一致。检查切换后的文字、工牌、读档和回退 |
| 插入往事或修改分支 | [分章剧本](../content/story)、[Book](../src/Core/Book.cs) | 同步更新所有语言包。尽量保留节点 ID 与行顺序，检查旧位置是否仍指向原句 |
| 改姓名、存档字段或结局门槛 | [Session 与 Saves](../src/Core/Session.cs)、[读档界面](../src/Menus.cs) | 用无姓名旧档、已签名档和已解锁档各走一遍。确保回退不会清掉全局进度 |
| 改对白立绘 | [动作表](characters.md#对话立绘)、[StageAt](../src/Core/Book.cs)、[DrawScene](../src/Dialogue.cs) | 普通对话、隐藏界面与存档预览共用演出状态。检查定格切换、读档回退和透明通道 |
| 新增胜负演出或替换音乐 | [结算](../src/Dialogue.cs)、[视频](../src/Movies.cs)、[配乐](../src/Music.cs) | 同一视频的曲目一致，跳过挑战与中断视频分别验证。按[角色设定](characters.md)检查镜头 |
| 复用已有规则制作新关卡 | [relay 数据卡带](../expansions/relay/manifest.json) | 核对剧情固定布局和可选的 `freePlay` 规则。省略该字段时两种入口都沿用固定布局 |
| 增加独立玩法 | [orbit 脚本卡带](../expansions/orbit)、[接口约定](arcade.md) | 用「＋」导入单卡 ZIP，或在 Windows 直接部署目录。剧情只依赖结算结果 |
| 修改导入和扫描 | [导入器](../src/Core/MobileFiles.cs)、[Catalog](../src/Arcade/Catalog.cs)、[游戏机](../src/Menus.cs) | 测试选择器取消、有效与损坏 ZIP 混放、重复 ID、移除后重扫、重新导入及手动目录保留 |
| 修改内置玩法或脚本接口 | [Arcade](../src/Arcade)、[PluginHost](../src/PluginHost.cs) | 验证随机局可解、原局重试、换局、逐关解锁和存档恢复。另测固定数据关、独立插件及未安装插件的情形 |

## 交付前如何验证

从仓库根目录执行下列检查。第一组需要 .NET 10 SDK，第二组还需要 Godot 4.8 .NET。Windows 导出检查使用 PowerShell 7.2 或更新版本，Android 导出与设备测试见 [Android 指南](next-mobile.md)。

```sh
dotnet build AfterHours.csproj
dotnet run --project tests/Checks.csproj -- .
```

```sh
godot --headless --import
godot --headless -- --smoke
```

```powershell
pwsh -File tools/export.ps1 -InstallGodot
```

| 检查层次 | 检查内容与证据 |
| --- | --- |
| [本地提交钩子](../.githooks/pre-commit) | 执行 `git config core.hooksPath .githooks` 后生效。从暂存区还原临时工作树，检查差异、构建并运行测试，避免未暂存文件掩盖缺漏 |
| [.NET 测试](../tests/Program.cs) | [测试项目](../tests/Checks.csproj) 直接编译核心和规则源码。检查三种随包语言的节点、分支、动作、姓名占位符与存档兼容性，以及场景可达性、解锁门槛、分数边界与卡带校验。按简体中文正文估算不重复经过同一节点的路径时长 |
| Godot 冒烟测试 | `--smoke` 使用临时存档，检查签名、界面、内置游戏和音乐，逐段播放视频到自然结束。通过设置页切换三种语言后输出 `AFTERHOURS_LANGUAGES_OK`，全部完成后输出 `AFTERHOURS_OK`。普通冒烟测试不会启动外部脚本 |
| [Windows 导出](../tools/export.ps1) 与 [CI](../.github/workflows/ci.yml) | 在干净目录导出，先验证无外部脚本的本体。用单独的示例插件包和[输入序列](../tests/orbit.json)验证运行中装卸、通关及剧情回调，检查 `AFTERHOURS_PLUGIN_OK`，再比对 EXE、PCK、DLL 的 SHA-256 |
| [Android 构建与测试](../.github/workflows/android.yml) | 构建 ARM64 和 x86_64 测试 APK，检查离线内容和签名。在 Android Studio 虚拟设备上运行 [卡带导入测试](../tools/android/smoke.py)，保存截图和日志 |

自动检查无法判断文字遮挡、镜头连贯性和配乐衔接。发布前还需在 Windows 实际运行发行包，检查输入法签名、快速回退、存档重启、插件授权取消、结果视频跳过及切换曲目。Android 还需完成[真机验收](next-mobile.md#真机待验收)。
