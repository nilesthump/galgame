# GitHub 协作与 main 保护

## 提交与检查

首次克隆后，在仓库根目录启用本地钩子。Git 将在提交前运行 `.githooks/pre-commit`。

```sh
git config core.hooksPath .githooks
git config --get core.hooksPath
```

可以单独运行以下检查。需要 .NET 10 SDK。

```sh
dotnet build AfterHours.csproj
dotnet run --project tests/Checks.csproj -- .
```

每个 PR、推送到 `main` 的提交和手动触发的工作流都会运行 [verify-windows](../.github/workflows/ci.yml)。Windows 作业还会导出游戏、复制外部数据，用 150 秒超时启动发行包，逐段播放十段视频至结束并检查日志中的 `AFTERHOURS_OK`。再对同一份 Windows 程序运行插件集成测试，验证运行中安装、启动、正常按键通关、分数写入、剧情切换卡带、视频触发、结算存档、跳过和卸载，并检查本体文件未变化。安装测试使用独立副本，检查新装和覆盖更新成功后只清理本次安装包，失败时保留副本。通过后可在 Actions 对应运行的 Artifacts 分别下载 `AfterHours-win-x64.zip` 和 `AfterHours-orbit.zip`。

提交问题时可选用问题反馈或改进建议表单。PR 请说明验证步骤，以及是否影响旧存档和扩展卡带。

## 保护范围

两条规则只匹配 `refs/heads/main`。它们分别控制历史完整性和日常合入，避免让直接推送权限连带放开强推。

| 规则集 | 约束 | 允许绕过的人 |
| --- | --- | --- |
| AfterHours main history | 禁止删除和非快进推送 | 无，包括所有者在内都受限制 |
| AfterHours main PR | 必须通过 PR，且 GitHub Actions 的 `verify-windows` 成功，所需审批数为 0 | 个人仓库的所有者 |

个人仓库只有所有者和协作者两级权限。第二条规则为仓库管理员角色（`RepositoryRole` 5）设置例外，因此所有者可直接进行普通快进推送。直接推送后 CI 仍会运行，失败不会自动撤销提交。其他分支不受这两条规则约束。

## 应用与复核

脚本只面向 GitHub.com 的公开个人仓库 `nilesthump/galgame`。先确保 `main` 已存在、工作流文件已推送、GitHub Actions 已启用。建议先确认一次成功的 `verify-windows`。用仓库所有者登录 GitHub CLI，授权需包含该仓库的 Administration 写权限，才能写入和完整读取例外名单。命令使用 PowerShell 7.2 或更高版本。

```powershell
gh auth status --hostname github.com
pwsh -File tools/protect-main.ps1 -Apply
pwsh -File tools/protect-main.ps1
```

- 加 `-Apply` 会按表格顺序创建缺失规则集，并回读规则详情及实际生效的分支规则。重复运行不修改匹配的规则。
- 不加参数只读取。输出 `Verified` 且退出码为 0 表示通过。未应用、权限不足或配置不一致均返回非零。
- 已有传统分支保护、其他生效规则、同名规则冲突，或单页达到 100 条时，脚本会停止。请到 Settings → Branches 和 Settings → Rules → Rulesets 核对。若只创建了第一条，确认状态后可再次运行 `-Apply` 补齐第二条。
- 在规则集页面查看两条例外名单，再用普通协作者的 PR 确认 `verify-windows` 被列为必需检查。核验时无需尝试强推或删除主分支。

参考 [GitHub 个人仓库权限](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/permission-levels-for-a-personal-account-repository)、[规则叠加方式](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets) 和 [规则集 REST API](https://docs.github.com/en/rest/repos/rules)。

## 版本和发布

版本号为 `vYYYY.MM.PATCH`。月份补齐两位，每月首版从 `.0` 起，同月修订依次递增。以 [VERSION](../VERSION) 为准。常规发布创建新标签，历史版本保留。只有明确要求同版本重打包时才使用下方的替换步骤。

1. 更新 `VERSION`、[project.godot](../project.godot) 的 `config/version` 和[导出配置](../export_presets.cfg) 中的 Windows 四段式文件及产品版本、Android 版本名与构建号。同步修改[首页](../README.md)和[展示页](../site/index.html)的版本及下载地址，撰写 `docs/releases/<版本>.md`。示例见 [v2026.12.1](releases/v2026.12.1.md)。
2. 按[总体架构的验证清单](architecture.md)核对变化。用 [Game footage](../.github/workflows/footage.yml) 录制并检查预告，更新 `site/captures/` 的四张实机截图。保留角色标志性饰品，检查镜头内没有男主。
3. 由所有者推送到 `main`，或通过 PR 合入。**发布提交的完整提交信息必须只有一行**，例如 `Release v2026.12.1`。普通提交、PR 验证或手动运行 Windows 工作流不会创建版本。
4. [Windows 工作流](../.github/workflows/ci.yml)并行执行导出安装测试和实机录制，两项都通过，且双平台发布时同一提交的 Android 验证通过，才给当前提交打标签。发布作业下载同一次运行的产物，为两个 ZIP 加版本名，连同安装程序、实机 MP4、`SHA256SUMS.txt` 上传至 Release。随后调用 [Pages](../.github/workflows/pages.yml) 核对发布附件和校验清单，根据发行标签和各平台安装包的构建标签自动生成 `version.json`，与预告和网页一起部署到[项目站点](https://nilesthump.github.io/galgame/)。
5. 发布失败先检查是否已存在同名标签或草稿。仅网页失败时单独重跑 Game showcase。发布后打开下载区、预告及各角色主题曲，核对下载文件名和校验值。只改站点可直接更新 `site/`，独立部署不会重建安装包。

### 已签名的 Android 安装包

Android 发行包使用[正式签名步骤](next-mobile.md#正式签名与同版本重打包)，保管好密钥库与口令。测试工作流使用临时密钥和独立包名，生成的测试 APK 只用于验收。

向现有 Release 添加 `AfterHours-<版本>-android-arm64.apk` 时，先核对包名、版本、签名和 SHA-256，再把 APK 的校验值补入原有 `SHA256SUMS.txt`，保留其余文件的记录。同步更新发行说明、README 与网页。若展示页包含 APK 链接，部署前会等待签名包的构建号与 `export_presets.cfg` 中的 `version/code` 一致，并核对校验清单后下载验证。更新安卓包时请同步修改该值。之后同版本重建 Windows 时会保留该 APK 和校验值。

### 检查更新

游戏仅在玩家点击「检查更新」后读取 [version.json](https://nilesthump.github.io/galgame/version.json)，不调用 GitHub API。文件由 Pages 工作流生成，无需手动维护。下方示例采用 `v2026.12.1` 初次发布时的构建号。

```json
{
  "version": "v2026.12.1",
  "builds": { "windows": 23, "android": 3 }
}
```

版本号采用 `vYYYY.MM.PATCH`，游戏依次比较年、月和修订号的数值。版本相同时，只比较当前平台的构建号。缺少当前平台时不提示下载。玩家确认后，游戏用校验过的版本号打开 `https://github.com/nilesthump/galgame/releases/tag/<版本>`，JSON 不提供跳转地址。

构建号取自发布附件的标签 `<完整文件名> · build <正整数>`。发布后打开线上 `version.json`，核对版本号和两个平台的构建号。若在站点部署完成后另行替换了安装包，更新标签及校验清单后重新运行 Game showcase，同步站点的版本信息。

- Windows 发布工作流自动把本次运行编号写入临时工程的 `application/config/build_number` 及安装包、免安装 ZIP 的标签。同版本再发布请发起新的构建。
- Android 构建脚本在临时工程写入 `--code`。上传时以实际签名 APK 的 `versionCode` 标注附件，例如设好 `version`、`apk`（文件名）和 `code` 后，在发行目录运行 `gh release upload "$version" "$apk#$apk · build $code" SHA256SUMS.txt --clobber`。先更新并核对校验清单，发布后检查 APK 标签与应用内显示一致。

### 明确要求保留版本号时

先确认原版已发布、标签是可快进的轻量标签且版本允许修改。将发布提交信息改为 `Rebuild v2026.12.1 at <当前标签的完整提交 SHA>`，并在发行说明注明替换内容。工作流检查版本、原标签和提交关系，重新验证本体及录像，替换同名附件和校验值，将标签快进到重建提交并更新网页。已下载的旧安装包不会自动改变。只有在确实需要替换线上文件时才使用这条命令。

安装程序的文件来自已测的免安装 ZIP。先在 Windows 运行 `pwsh -File tools/export.ps1 -InstallGodot`，再用 `pwsh -File tools/installer.ps1` 生成。可用 `-MakeNsis` 指定本地 NSIS 3.13。加 `-Verify` 会在当前账户静默安装、逐文件比对、启动游戏及卸载，使用干净测试账户运行。CI 还会检查第三方插件标记和快捷方式是否按预期保留或删除。

## 实机拍摄和网页预览

[录制脚本](../tools/promo/record.sh)需要 Linux、.NET 10、Godot 4.8 .NET、Xvfb、Mesa、Noto CJK 和 FFmpeg，依赖安装见工作流。设置 `GODOT` 为引擎程序绝对路径后执行 `bash tools/promo/record.sh`。它在临时用户目录运行 [Main.tscn](../Main.tscn)，用[镜头脚本](../tools/promo/capture.gd)切换测试存档、模拟输入、读取渲染帧。画面包含签名、选项、两款内置玩法、过关演出、相册回放与点唱机。片中使用《玻璃门上的雨》《冰棍算谁的》《再投一枚》《退潮以后》。更改镜头时同步检查帧数、配乐长度和片尾时间。

将 Game footage 的 `game-footage` 工件解到 `out/media/`，或使用本地录制结果。运行 `bash tools/site.sh` 后，在 `out/site/` 启动静态服务器预览。脚本也接受 MP4 路径参数。网页只复制选定的公开素材，游戏导出不包含站点、录制驱动或预告文件。
