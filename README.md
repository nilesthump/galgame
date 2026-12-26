# 零点续币 · After Hours

Windows x64 离线视觉小说，包含两款内置小游戏，支持从扩展目录载入独立玩法。Godot 4.5.1 .NET、C#、.NET 8。第一人称视角，男主只出现在台词和旁白里。

![主界面原图](assets/art/title.webp)

## 运行

完整解压 `AfterHours-win-x64.zip`，运行 `AfterHours.exe`。程序会从同目录读取 `assets/`、`content/`、`expansions/`，保留同包的 PCK 和运行库文件夹。无需安装编辑器、联网、账号或数据库。

- 单击、空格或回车推进，左箭头或滚轮上翻回退，按住 Ctrl 快进到下一个选择。H 隐藏界面，单击恢复。
- F5 / F9 打开存档 / 读档。右键或 Esc 打开设置，F11 切换全屏。
- 选择“游戏机”可直接玩内置和扩展卡带。Esc 暂停，R 重置，Q 退出本局。主线里的挑战可跳过，按未通过继续。
- 共有 8 个结局。推荐在分线选择前留一个手动档。完成 5 个个人结局后，可读回之前的分线存档选择新增入口。

## 安装外部小游戏

使用新版 Windows 本体，打开「游戏机」。将另一个压缩包 `AfterHours-orbit.zip` 解压到 `AfterHours.exe` 所在目录，点「重新扫描」即可运行《星轨弹射》。游戏运行时可以装卸插件。旧版数据卡带仍可用。原有存档位置不变。

- A · 内置接线与飞行用 C# 实现，`expansions/relay` 是接线玩法的附加关卡。
- B · 外置小游戏自带 `manifest.json` 和 `.gd` 脚本，独立实现画面、输入、规则与计分。宿主提供暂停、重开、退出和分数结算，无需为新玩法重编本体。
- **只运行可信插件。** 外部脚本和本体共用进程及权限。扫描不会执行脚本，启动前会请求确认。详见[插件接口、示例和验证方式](docs/arcade.md)。

## 修改内容

文件均为 UTF-8 JSON。修改 UI 或正文后重新启动程序即可生效，卡带可在游戏机内直接重新扫描。发行包和源码使用相同的目录结构。

| 路径 | 用途 |
| --- | --- |
| `content/ui.json` | 菜单、控件、说话人名、状态提示。保留格式参数和分隔符 |
| `content/story.json` | 以稳定 ID 索引的章节、台词、选择和跳转 |
| `content/arcade/cabinet.json` | 小游戏公共文案 |
| `content/arcade/*/manifest.json` | 内置卡带 |
| `expansions/*/manifest.json` | 新增卡带，示例见 [扩展说明](docs/arcade.md) |
| `assets/` | 游戏运行时直接读取的 WebP 与 Ogg 文件 |

一段对话从 `start` 指向的节点开始。每个节点有 `chapter`、`bg`、`lines`。每行是说话人和正文组成的数组，空说话人表示旁白。`hero` 只显示姓名，不加载任何角色图。每个节点只能有一个出口。

| 出口 | 数据 |
| --- | --- |
| `next` | 目标节点 ID |
| `choices` | 1–4 项，每项含 `text` 和 `to`，可附 `requires` 结局 ID 数组。至少留一条无门槛选项 |
| `arcade` | `id` 对应卡带，`win` 和 `lose` 对应目标节点。分数达到 60 分为通过 |
| `ending` | 唯一 `id` 和 `title` |

保留节点 ID 和原有行序可减少旧存档错位。游戏每次启动读取内容，普通玩家可改文案而不必接触 C#。新增关卡或独立玩法只需在 `expansions` 添加对应目录。脚本插件的文案可放在清单的 `strings` 字段里。

## 存档

默认位置为 `%APPDATA%/Godot/app_userdata/AfterHours/saves/`。自动档 `slot-0.json`，手动档 `slot-1.json` 到 `slot-6.json`，跨周目解锁、设置和高分记录在 `profile.json`。写入采用同目录临时文件替换，保留上一版 `.bak`。回退和读取早期存档不清除已经解锁的结局。小游戏只在进入与退出时存进度，中途退出程序会回到挑战前。

## 开发和验证

安装 .NET 8 SDK 与 **Godot 4.5.1 .NET**。首次克隆后在根目录执行以下命令。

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
```

已安装相同版本编辑器和 .NET 导出模板的机器可自行指定 `-GodotExe`。默认分别生成 `dist/AfterHours-win-x64.zip` 和 `dist/AfterHours-orbit.zip`。检查命令和保护规则见 [GitHub 协作](docs/github.md)。下一迭代见 [移动端移植](docs/next-mobile.md)。

## 署名

本作是非官方、非商业的同人创作，与各 AI 产品厂商无隶属关系。角色拟人形象参考上善无形（溟月）与 ZipZipPipe（鲸鱼娘二次设计及 AI 拟人系列）的社区创作。游戏使用本次创作的证件照、插图和原创器乐音频。鲸鱼娘的二创形象遵循 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) 署名、非商业、相同方式共享。商标归相应权利人所有。

- [社区角色设计资料](https://www.uied.cn/posts/922989)
- [角色与创作来源索引](https://github.com/Tests4gptplay/ai-gijinka-art-world/tree/main/characters)
- [Godot 引擎与第三方声明](https://godotengine.org/license/) · [.NET 运行库声明](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT)
