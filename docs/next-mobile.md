# 《零点续币》Android 构建与验收

[返回首页](../README.md) · [总体架构](architecture.md) · [卡带协议](arcade.md) · [Android 工作流](../.github/workflows/android.yml) · [移动端跟踪](https://github.com/nilesthump/galgame/issues/1)

Windows 与 Android 共用 Godot 4.8 .NET 工程、.NET 10、分章 JSON、存档格式和小游戏结算接口。手机使用横屏全屏，默认构建 ARM64 单 APK，含运行库、基础内容和三张卡带《接线深夜档》《流星快递》《海底交换机》。每张卡在「游戏机」有 6 关，剧情中保留固定布局。独立脚本卡带《星轨弹射》单独导入，方便验证已安装的本体能加载新玩法。

## 新装和更新

新装或更新后首次启动会直接请求系统存储授权，已有权限时自动清理。Android 11 及以上显示「所有文件访问权限」。授权后，游戏只在系统下载目录的顶层查找 APK，逐字节比对已安装包，每次最多删除一份完全相同的文件。拒绝可以正常游玩，同一构建不会反复请求。稍后可从标题页「设置」点「自动清理安装包」重试。外部脚本也能使用授予游戏的权限，请只运行可信卡带。

[InstallerCleanup.cs](../src/InstallerCleanup.cs) 将版本和构建号写入本地档案，在请求权限前记录本次启动。Android 11 起由 Godot 请求 `MANAGE_EXTERNAL_STORAGE`，更早版本使用运行时存储权限。返回游戏时重新检查实际授权状态。系统的 `getPackageCodePath()` 提供已安装 APK。清理逻辑跳过子目录和符号链接，优先查找官方文件名和带下载编号的副本。只读、无法访问或校验失败时保留文件。可随时在 Android 设置撤销权限。

## 安装卡带

1. 打开「游戏机」，点和游戏卡片等大的「＋ 导入卡带」。每页最多五款游戏，始终留一个导入位。
2. 在 Android 系统文件选择器中选中卡带 ZIP，无需解压。导入后自动跳到新卡所在页。取消选择不改动已有卡带。
3. 点卡片启动。脚本卡带要先确认来源。**脚本与宿主共享进程权限，只运行可信插件。** APK 已声明 `INTERNET` 权限，外部脚本也能联网。游戏本体仅在玩家点「设置」里的「检查更新」时读取[官网的版本信息](https://nilesthump.github.io/galgame/version.json)，离线游玩不受影响。
4. 已导入的卡带有「移除」按钮，确认后保留最高分和剧情进度。更新同一 ID 时先移除旧卡，再导入新版。随包卡带不能移除。

一个 ZIP 只装一款游戏。清单可位于根目录、`<文件夹>/manifest.json` 或 `expansions/<文件夹>/manifest.json`，入口及配套文件放在清单所在目录下。ZIP 最大 16 MiB，展开总量最多 32 MiB，最多 512 项。含越界路径、链接、重复文件或重复卡带 ID 的包不会覆盖已安装内容。导入校验清单和入口文件，脚本语法在确认启动后检查。

## 开发环境

在仓库根目录执行命令。安装 **Godot 4.8 .NET 及匹配的 .NET 导出模板**、.NET 10 SDK、Python 3 和 JDK 21。Android Studio 负责管理 SDK、虚拟设备及 Logcat。项目使用 Godot 预编译 Android 模板，直接在 Godot 打开 `project.godot`。系统文件选择器通过 Godot 调用 Android Storage Access Framework，无需另建 Activity。

- 用 Android Studio 的 SDK Manager 安装 Android SDK Platform 36、Build-Tools 36.1.0、Platform-Tools 和 Command-line Tools。模拟器另装 Android Emulator 与 API 34 的 x86_64 系统镜像。
- 将 `ANDROID_HOME` 指向 SDK 根目录，`JAVA_HOME` 指向 JDK，`GODOT` 指向 Godot .NET 可执行文件的绝对路径。把 JDK 的 `bin` 和 SDK 的 `platform-tools` 加入 PATH。在 Godot 编辑器设置的 Export → Android 中填入相同的 Java SDK 和 Android SDK 路径。
- 导出使用 [build.py](../tools/android/build.py)。它会在临时工程生成离线资源，直接从原工程点导出会缺少这一步。

### 桌面预览和 ARM64 测试包

以下为 Bash 示例。桌面预览使用源码中的卡带和本地用户目录，适合检查宽屏布局。系统选择器、输入法和后台行为仍需在 Android 验证。

```bash
dotnet build AfterHours.csproj
dotnet run --project tests/Checks.csproj -- .
"$GODOT" --headless --import
"$GODOT" --resolution 1600x720 -- --mobile-preview
```

关闭预览，连接已启用 USB 调试的 ARM64 手机并确认授权。以下命令假定仅连接一台测试设备。

```bash
adb devices
python3 tools/android/build.py --test --code 1
adb install "dist/AfterHours-$(cat VERSION)-android-arm64-test.apk"
```

Windows PowerShell 使用 `python tools/android/build.py --test --code 1`，再执行 `adb install "dist/AfterHours-$((Get-Content VERSION -Raw).Trim())-android-arm64-test.apk"`。

测试包名为 `io.github.nilesthump.afterhours.test`，每次构建生成临时签名。重建后无法用新签名覆盖旧测试包，建议使用干净的测试设备或虚拟设备。请勿用临时签名验证覆盖升级。

### Android Studio 模拟器

在 Device Manager 启动一台全新的 Pixel 6、API 34、x86_64 虚拟设备，使用英文系统、解锁并等待启动完成。仅连接这一台设备。测试会改变这台虚拟设备的旋转设置，读取系统文件选择器并操作游戏。

```bash
python3 tools/android/build.py --test --x64 --code 1
adb install "dist/AfterHours-$(cat VERSION)-android-x86_64-test.apk"
adb shell settings put system accelerometer_rotation 0
adb shell settings put system user_rotation 1
mkdir -p out
python3 -m zipfile -c out/orbit.zip expansions/orbit/manifest.json expansions/orbit/main.gd
adb push out/orbit.zip /sdcard/Download/orbit.zip
python3 tools/android/smoke.py
```

[smoke.py](../tools/android/smoke.py) 验证首次启动请求权限、拒绝后可游玩且重启不重复请求，随后在设置重新申请权限并验证只删除内容一致的 APK。重启后手动检查更新并截图，然后进入游戏机，检查三张卡的选关和换局，通过系统选择器导入 ZIP，确认启动插件，再切后台并返回。检查 `AFTERHOURS_PLUGIN_STARTED orbit` 和 `ANDROID_ARCADE_OK`，对照 `out/android/` 中的截图。CI 将测试记录上传为 `android-checks`。可在 Android Studio 的 Logcat 按测试包名过滤日志。

### 正式签名与同版本重打包

正式包名固定为 `io.github.nilesthump.afterhours`。使用仓库外妥善备份的发行密钥库，设置正确的别名和密钥库路径。脚本从环境变量读取口令，示例适用于密钥与密钥库同口令的情况。避免将密钥库、口令加入 Git 或测试作业。

```bash
read -rsp 'Keystore password: ' AFTERHOURS_STORE_PASS
export AFTERHOURS_STORE_PASS
python3 tools/android/build.py --key "$HOME/keys/afterhours.p12" --alias afterhours --code 5
unset AFTERHOURS_STORE_PASS
```

v2026.12.2 使用 `versionCode` 5。后续分发时使用高于上一包的构建号，展示版本 `versionName` 取自 [VERSION](../VERSION)，同版本重构保持该文件不变。脚本检查 APK 内的 Godot、Mono、主程序集和资源摘要，执行 16 KiB 对齐、签名与复验，输出 `dist/AfterHours-<版本>-android-arm64.apk` 和 SHA-256。发布时按[构建标签约定](github.md#检查更新)标注与 `--code` 相同的构建号。用相同签名的前一包建立存档并安装卡带，再执行以下命令验证覆盖更新。

```bash
adb install -r "dist/AfterHours-$(cat VERSION)-android-arm64.apk"
```

## 真机待验收

构建、签名和桌面预览只能覆盖部分行为。按机型记录 Android 版本、屏幕比例、构建号与复现步骤。

- [ ] 飞行模式下首次启动和再次启动，记录耗时、储存占用、峰值内存及视频解码表现。
- [ ] 断网时点「检查更新」，确认失败后能返回游戏。恢复联网后重试，核对同版本下仅 `builds.android` 高于本机 `versionCode` 时才提示更新。检查前往发布页及取消跳转两种操作。
- [ ] 在剧情中按顺序切换 1×、2×、4×、8×、16×，再点回到 1×。确认手动阅读不会自动翻页，自动播放在选择处停下，配乐、CG 演出和小游戏不受影响。重启后核对倍速。
- [ ] 分别确认和取消「跳过本节」，检查重要剧情红字提醒，并确认不会越过签名、分支、挑战或结局最后一句。
- [ ] 在不同宽高比和挖孔屏上横向翻转，检查触控位置、正文换行、中文输入法、系统返回和全屏恢复。
- [ ] 验证接线、飞行、信标及外部插件的触控、暂停、重开、切后台和结算。检查取消授权、损坏包、重复导入和移除。
- [ ] 「游戏机」每张随包卡带验证重试同局、换一局、下一关和重启后分关记录。剧情中切换《海底交换机》，确认仍显示固定接线板。移除旧版《星轨弹射》并导入新 ZIP，验证新星图与原局重试。
- [ ] 在挑战前、游戏中和结果视频中分别切后台并模拟进程回收，确认恢复位置正确且无重复结算。
- [ ] 验证写入中断后的备份恢复、同版本覆盖升级保留存档和卡带、重启读档及八个结局。继续运行 Windows 回归检查。
