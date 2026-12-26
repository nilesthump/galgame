# 零点续币 · After Hours

[游戏主页](https://nilesthump.github.io/galgame/) · [76 秒实机预告](https://nilesthump.github.io/galgame/trailer.mp4) · [Android ARM64 APK](https://github.com/nilesthump/galgame/releases/download/v2026.12.3/AfterHours-v2026.12.3-android-arm64.apk) · [Windows 安装包](https://github.com/nilesthump/galgame/releases/download/v2026.12.3/AfterHours-v2026.12.3-Setup-x64.exe) · [v2026.12.3 全部下载与校验值](https://github.com/nilesthump/galgame/releases/tag/v2026.12.3)

[总体架构](docs/architecture.md) · [构件设计](docs/components.md) · [卡带接口](docs/arcade.md) · [发布与维护](docs/github.md) · [Android 构建与验收](docs/next-mobile.md)

面向 Windows x64 与 Android ARM64 的离线视觉小说，随包提供三张游戏卡带，支持从扩展目录载入独立玩法。Godot 4.8 .NET、C#、.NET 10。第一人称视角，男主只出现在台词和旁白里。

![主界面原图](assets/art/title.webp)

## 运行

**切换语言。** 在标题页或对话中打开「设置」，点击「语言」右侧的当前语言名，选择「简体中文」「English」或「日本語」。切换后立即生效，返回剧情仍是原来那一句，工牌姓名和回退记录都保留。游戏会记住选择，所有存档共用。自制翻译见[编写语言包](#编写语言包)。

**剧情倍速。** 点击对话界面上的倍速按钮，依次切换 1×、2×、4×、8×、16×，再点一次回到 1×。游戏会记住上次选择的倍速。手动阅读时只加快文字显示，仍需点击继续。开启「自动播放」后，句间等待也会缩短。音乐、CG 演出和小游戏不受影响。

**跳过本节。** 只跳过本节剩余的文字对话。点击后需确认，涉及重要剧情时会显示红字提醒。确认后进入下一节，遇到签名、分支或小游戏会停下等你操作。普通文字结局保留最后一句。静态 CG 和视频期间不提供剧情倍速和「跳过本节」，视频和挑战页各有独立操作。

**检查更新。** 在标题或剧情中打开「设置」，点击「检查更新」。游戏只读取[官网的版本信息](https://nilesthump.github.io/galgame/version.json)，不调用 GitHub API。当前平台有新版本或同版本的新构建时，选择「前往下载」可在浏览器打开 GitHub 发布页，选择「稍后再说」即可继续游戏。游戏本体只在手动检查时联网，不上传存档、昵称或卡带信息，不会自动下载安装。

### Windows x64

安装版运行 `AfterHours-v2026.12.3-Setup-x64.exe`，然后从开始菜单打开「零点续币」。默认安装到 `%LOCALAPPDATA%\Programs\AfterHours`，卸载保留额外安装的卡带和存档。新装或覆盖更新成功后，安装程序会自动删除本次运行的 Setup 文件。取消、安装失败或文件不可删除时会保留。免安装版和卡带 ZIP 不受影响。本版未签名，Windows 可能提示未知发布者，可按[发行说明](docs/releases/v2026.12.3.md)核对校验值。

免安装版完整解压 `AfterHours-v2026.12.3-win-x64.zip` 后运行 `AfterHours.exe`。程序会从同目录读取 `assets/`、`content/`、`expansions/`，保留同包的 PCK 和运行库文件夹。无需安装编辑器、联网、账号或数据库。

- 单击、空格或回车（含小键盘回车）推进，左箭头或滚轮上翻回退，按住 Ctrl 快进到下一个选择。H 隐藏界面，单击恢复。
- F5 / F9 打开存档 / 读档。对话中按右键或 Esc 打开设置，菜单中返回，确认框中取消。右键在按钮上也有效，工牌输入框保留编辑菜单。F11 可在剧情和内置小游戏中切换全屏。
- 在「游戏机」里按 Esc 暂停、R 重试原局、Q 退出。随包卡带还可按 N 换一局。剧情挑战页可以换卡，也可直接跳过。跳过有独立反应。
- 共有 8 个结局。推荐在分线选择前留一个手动档。完成 5 个个人结局后，可读回之前的分线存档选择新增入口。

### Android ARM64

在 Android 7.0 及以上的 ARM64 设备上[下载安装 APK](https://github.com/nilesthump/galgame/releases/download/v2026.12.3/AfterHours-v2026.12.3-android-arm64.apk)（约 91 MiB）即可离线游玩，运行库、剧情、图片、视频、配乐和基础卡带都在包内。首次启动会解包到应用私有目录。新装和更新均只需安装游戏 APK。若浏览器或系统安装器提供「安装后删除安装包」，可按需开启。游戏不会扫描下载目录、申请共享存储权限或删除 APK。游戏横屏全屏运行，轻触推进，点「上一句」回退，对话中用系统返回打开设置。手机构建、模拟器测试和真机验收范围见 [Android 指南](docs/next-mobile.md)。

## 游戏机 · 自由闯关

从标题页进入「游戏机」，三张随包卡带各有 6 关，按顺序解锁。每次选关都生成新布局。想复盘就重新开始，想在同一难度换题就点「换一局」。过关可直接进入下一关，进度和每关最高分自动保存。

| 卡带 | 自由玩法 |
| --- | --- |
| 接线深夜档 | 旋转线缆，接通左上入口和右下出口。后面的线路更长，还要绕开损坏格。 |
| 流星快递 | 在五条航道间切换，收集信号星并避开障碍。后面的波次更密，耐久也更少。 |
| 海底交换机 | 点击信标，翻转自身和相邻灯的亮灭状态。第 3 关起会出现沿对角线联动的信标，全部点亮即可过关。 |

剧情挑战保留固定布局，《海底交换机》在剧情中仍是接线关。闯关不会推进剧情，剧情成绩也不会替你解锁自由关卡。

## 给工牌签名

新游戏在序章门口停下，玩家在空白工牌上写下姓名或昵称，最多 12 个字符，按回车或点击「别上工牌」。输入或粘贴时会自动去掉表情、空格和不可见字符，保留文字、数字和常用标点。签名前不替换自动进度。签名保存在各自的存档里，旧档保留已签的名字，缺少名字时才需要补签。返回标题重新开始，可另取名字。

## 剧情与回忆相册

- 五条个人线各有一段主角的往事、一段由玩家选择的同伴往事和两段专属长篇。每条线都有自己的选择、挑战和结局。读过其他线的玩家可能再次碰到同一段往事，按住 Ctrl 可以快进。
- 每条个人线有两段不同的视频 CG。高分和通过共用一段，台词不同。未通过播放另一段。直接跳过挑战时只演出对应的对话。自由闯关不会触发剧情演出。
- 点击画面、空格、回车、Esc 或右键均可跳过视频。进入演出即解锁，标题页的「回忆相册 → 视频 CG」可以重播。读档从结算台词开始。视频和紧接着的结算台词共用同一首配乐。相册重播也会响起对应音乐，短片文件本身无音轨。
- [五位角色的原始证件照、人物设定和创作检查项](docs/characters.md)用于剧情和美术协作。

## 配乐与点唱机

从「回忆相册 → 点唱机」可直接试听全部 12 首纯音乐，点击曲名即可循环播放。返回相册时恢复标题曲。设置页的音乐音量同时控制正在淡入和淡出的曲目。

| 场景 | 曲名 | 标识 |
| --- | --- | --- |
| 标题与相册 | 零点续币 | `loop` |
| 雨夜、港边 | 玻璃门上的雨 | `rain` |
| 街机厅的玩笑 | 冰棍算谁的 | `friends` |
| GPT | 白龙的纸飞机 | `gpt` |
| Claude | 最后一排的圆舞曲 | `claude` |
| Gemini | 水盆里的星座 | `gemini` |
| DeepSeek | 第一笼天光 | `deepseek` |
| Grok | 魔王的午夜场 | `grok` |
| 游戏机、内置与扩展小游戏 | 再投一枚 | `arcade` |
| 回忆、坦白 | 票根里的夏天 | `memory` |
| 停电前、失落 | 断电前一分钟 | `midnight` |
| 告别与重逢 | 退潮以后 | `dawn` |

每个 session 的 `bgm` 指定曲目标识。相邻场景使用同一首曲目时连续播放，换曲时交叉淡化 1.25 秒。读档与回退按目标场景选曲，不保存播放秒数。换卡只影响小游戏玩法，结算使用结果场景的配乐，直接跳过挑战不会触发游戏机音乐。

为新场景配乐时，按表选取标识即可。新增曲目时，将循环版 Ogg Vorbis 放入 `assets/music/<id>.ogg`，在各语言包的 `ui.json` 增加 `track.<id>` 作为曲名，并在相应场景写入 `"bgm": "<id>"`。同一视频的各个分支须使用同一首曲目。标题音乐保留原路径 `assets/loop.ogg`。重启后生效，无需重新编译。

## 安装外部小游戏

**Windows 和 Android** 都可以在「游戏机」点与游戏卡片等大的「＋ 导入卡带」，通过系统文件选择器打开 `AfterHours-v2026.12.3-orbit.zip`。无需手动解压或重启。点《星轨弹射》并确认来源。自由游玩时每次从列表启动都会重新生成星图，同色星晶可一发击碎。已安装 v2026.12.2 随附卡带的玩家可继续使用，无需重复导入。

**Windows** 会把通过校验的卡带安装到 `AfterHours.exe` 旁的 `expansions/<id>/`。也可以直接把 ZIP 或已解压的卡带文件夹放进 `expansions/`，再进入「游戏机」或点「重新扫描」。自动导入会保留原 ZIP。损坏的 ZIP 或卡带目录会单独显示为不可用卡片，点击提示「该游戏暂不可用」。修好或移走对应文件后重新扫描即可。

**Android** 将导入的卡带保存在应用私有目录。点「移除」可卸载用户卡带，最高分和剧情进度会保留。

- A · 接线、飞行和信标联动由 C# 实现。纯数据卡带可在清单中用 `freePlay` 选择自由玩法。
- B · 外置小游戏自带 `manifest.json` 和 `.gd` 脚本，独立实现画面、输入、规则与计分。宿主提供暂停、重开、退出和分数结算，无需为新玩法重编本体。
- **只运行可信插件。** 导入和扫描只做格式校验，不执行脚本。脚本启动后与本体共用进程及权限，没有沙箱保护。详见[安装方法、插件接口和验证方式](docs/arcade.md)。

## 修改内容

文案均为 UTF-8 JSON。当前源码与由它导出的 Windows 版共用以下目录结构。所有语言共用一套场景、动作与分支，各语言包提供对应文字。Android 将基础内容装入 APK，修改随包内容后用构建脚本重新打包。两端均可独立安装卡带。

| 路径 | 用途 |
| --- | --- |
| `content/languages/<代码>/language.json` | 语言列表中的显示名称 |
| `content/languages/<代码>/ui.json` | 菜单、控件、说话人名、状态提示、曲名、视频名与关卡名 |
| `content/languages/<代码>/story/*.json` | 按场景 ID 索引的小标题、正文、选项和结局名 |
| `content/languages/<代码>/cabinet.json` | 游戏机的公共按钮、状态与提示 |
| `content/languages/<代码>/games.json` | 随包卡带和配套示例插件的标题、简介、操作说明与脚本文案 |
| `content/story/index.json` | 只指定开局 session 的 ID |
| `content/story/<chapter>/<序号>_<id>.json` | 每个文件一场戏，含逐行说话人和动作、演出、出口与解锁条件 |
| `content/story/memory_<角色>/*.json` | 多条线共用的往事，按文件名排序 |
| `assets/video/<movie>.ogv` | 外置 Ogg Theora 短片 |
| `assets/standing/*.webp` | 五人共 35 张透明对话立绘，见[动作表](docs/characters.md#对话立绘) |
| `assets/faces/*.webp` | 人设参考原图、官网角色选择 |
| `assets/art/*.webp` | 场景、演出定格和结局 CG |
| `content/arcade/*/manifest.json` | 内置卡带 |
| `expansions/*.zip` | Windows 游戏机扫描时尝试导入的单卡压缩包 |
| `expansions/*/manifest.json` | 新增卡带，示例见 [扩展说明](docs/arcade.md) |
| `assets/` | 游戏运行时直接读取的 WebP 与 Ogg 文件 |

### 编写语言包

1. 将 [简体中文模板](content/languages/zh-CN) 整个复制到同级新目录，例如 `content/languages/fr/`。目录名即语言代码，使用英文字母或数字，可用短横线连接多段，不能仅靠大小写区分。保留默认包 `zh-CN`，游戏用它校验其他语言。
2. 在新目录将 `language.json` 改为 `{"name": "Français"}`。名称用目标语言书写，不能为空，最长 48 个 UTF-16 代码单元。翻译其余 JSON 的文字，保留全部键名和 ID。每个包都要提供完整译文。
3. 在 `story/*.json` 中，按场景 ID 翻译 `chapter`、`lines` 和存在时的 `choices`、`ending`。保持台词、选项和卡带说明的数量及顺序。每条译文保留原有占位符及出现次数，例如 `{hero}`、`{0:00}`、`%d`。`ui.json` 的 `speeds` 用半角 `|` 分隔四档文字速度。
4. 在 Windows 的 `AfterHours.exe` 旁放好 `content/languages/fr/`，或直接在源码目录运行。打开「设置 → 语言」，点「重新扫描」，选择新语言。重扫只刷新列表。修改已选中的译文后可重新选择该语言，修改默认包后请重启。Android 需重新打包。

列表只读取各目录的 `language.json`，选中后才校验完整内容。列表里找不到新包时先检查目录层级和显示名。切换失败会保留原语言，可在 Godot 日志中查找出错的文件或键。建议实际检查长句换行、选项宽度、角色称呼、读档与回退。

### 修改剧情

以 [GPT 个人线](content/story/01_gpt) 为例，文件名便于排稿，跳转和存档使用文件内的 `id`。只改文件名不会改变普通场景的顺序。ID 在所有章节中唯一，只使用英文字母、数字和下划线，不能用大小写区分两个 ID。

序章在 `signature: true` 场景末尾等待签名。台词和选项中用 `{hero}` 引用玩家填写的完整称呼，不推断姓氏或规定名字的字形。

若一节对话包含关键转折，可在该文件顶层加上 `"important": true`，让「跳过本节」的确认框显示红字提醒。签名、分支、挑战、结局以及含视频、定格或结局 CG 的场景会自动提醒。

每个场景文件写入 `id`、`bg`（背景文件名，不含扩展名）、`bgm` 和 `lines`。每行写成 `[说话人]`，女主可加第二项指定动作。语言包用同一 `id` 记录 `chapter`（界面上的小标题）和逐行对应的 `lines` 字符串数组。

例如[序章门口](content/story/00_opening/00_door_reply.json)的 `lines` 第六项是 `["deepseek", "base"]`。在[简体中文序章](content/languages/zh-CN/story/00_opening.json)找到 `door_reply`，其 `lines` 第六项就是「欢迎回来，{hero}。哎，小心左边那台——」。只改措辞时编辑对应语言包即可。增删或调换台词时，要同步修改场景和每个语言包。

省略动作时沿用该角色在本场的上一个动作，首次出场默认 `base`。空说话人表示旁白，`hero` 表示玩家。两者都保留场上人物，男主始终在画外。H 隐藏控件并保留演出。动作随行号还原，不新增存档字段。普通场景从以下四类出口中选一类。

| 出口 | 数据 |
| --- | --- |
| `next` | 目标节点 ID |
| `choices` | 1–4 项，每项含 `to`，可附 `requires` 结局 ID 数组。至少留一条无门槛选项。语言包的 `choices` 按相同顺序填写全部选项文字 |
| `arcade` | `id` 为默认卡带。分别填入 `excellent`（90–100）、`win`（60–89）、`lose`（0–59）、`skip`（未开始即跳过）四个不同的目标 ID |
| `ending` | 场景中填写带唯一 `id` 的对象，语言包中用 `ending` 字符串填写结局名 |

带 `next` 的普通场景可附 `memories` 数组。按给出的目录名依次播放各段往事后，自动回到 `next`。共享往事从 `01_` 起按文件名排序，文件本身不写出口。它们只存一份，存档用进入时的场景 ID 区分回到哪条线。

结算场景可写 `movie` 指定短片，`still` 指定短片结束后对话使用的定格。定格持续至本场首条带动作的台词，此时切回场景背景和角色。结局 `cg_*` 原画全程不叠立绘。两者都不带扩展名。视频文件名按「角色 ID_编号」命名，并在各语言包的 `ui.json` 配置 `movie.文件名`。游戏内遇到视频缺失时会提示并继续显示台词，构建检查会报错。

保留节点 ID 和原有行序可减少旧存档错位。游戏每次启动读取内容，修改文案无需改动 C#。Windows 新增关卡或独立玩法只需在 `expansions` 添加对应目录。脚本插件的文案可放在清单的 `strings` 字段里。

## 阅读时长怎么算

测试使用简体中文正文，从新游戏出发，遍历不重复进入同一节点的完整路径。按默认 1× 自动播放的计时规则，每句为 1.4 秒加正文 UTF-16 长度除以 21。测时按两个字符的玩家名字计算。签名和选项等待、小游戏、视频和反复切换分线菜单均不计入。按结局等权统计，首周目排除尚未解锁的真结局。其他语言的正文长度不同，实际自动播放时长也会变化。手动阅读、倍速、跳过本节、快进、回退和旧档续玩时长会有差异。

运行 `dotnet run --project tests/Checks.csproj -- .` 可以复算各结局的最短、平均和最长时长。测试也检查每个结局的最短路径是否达到一小时。

## 存档

Windows 默认位置为 `%APPDATA%/Godot/app_userdata/AfterHours/saves/`，Android 使用应用私有的 `user://saves/`。自动档 `slot-0.json`，手动档 `slot-1.json` 到 `slot-6.json`，跨周目解锁、设置、卡带高分与自由闯关进度记录在 `profile.json`。写入采用同目录临时文件替换，保留上一版 `.bak`。回退和读取早期存档不清除已经解锁的结局。读档不还原操作到一半的小游戏。中途退出程序后，未结算的挑战回到开局前。

## 开发和验证

安装 .NET 10 SDK 与 **Godot 4.8 .NET**。首次克隆后在根目录执行以下命令。

```sh
git config core.hooksPath .githooks
dotnet build AfterHours.csproj
dotnet run --project tests/Checks.csproj -- .
godot --headless --import
godot --headless -- --smoke
godot
```

Windows 上使用 PowerShell 7.2 以上构建，自动下载并验证编辑器及导出模板，运行检查和成品启动测试。

```powershell
pwsh -File tools/export.ps1 -InstallGodot
pwsh -File tools/installer.ps1
```

已安装相同版本编辑器和 .NET 导出模板的机器可自行指定 `-GodotExe`。导出生成 `dist/AfterHours-win-x64.zip` 和 `dist/AfterHours-orbit.zip`。第二条命令从前者制作当前版本的安装器。检查命令和保护规则见 [GitHub 协作](docs/github.md)。Android 通过 [tools/android/build.py](tools/android/build.py) 生成 APK，参阅 [Android Studio 环境和签名步骤](docs/next-mobile.md)。

## 署名

本作是非官方、非商业的同人创作，与各 AI 产品厂商无隶属关系。角色拟人形象参考上善无形（溟月）与 ZipZipPipe（鲸鱼娘二次设计及 AI 拟人系列）的社区创作。游戏使用本次创作的证件照、插图和原创器乐音频。鲸鱼娘的二创形象遵循 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) 署名、非商业、相同方式共享。商标归相应权利人所有。

- [社区角色设计资料](https://www.uied.cn/posts/922989)
- [角色与创作来源索引](https://github.com/Tests4gptplay/ai-gijinka-art-world/tree/main/characters)
- [Godot 引擎与第三方声明](https://godotengine.org/license/) · [.NET 运行库声明](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT)
