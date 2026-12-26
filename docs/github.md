# GitHub 协作与 main 保护

## 提交与检查

首次克隆后，在仓库根目录启用本地钩子。Git 将在提交前运行 `.githooks/pre-commit`。

```sh
git config core.hooksPath .githooks
git config --get core.hooksPath
```

可以单独运行以下检查。需要 .NET 8 SDK。

```sh
dotnet build AfterHours.csproj
dotnet run --project tests/Checks.csproj -- .
```

每个 PR、推送到 `main` 的提交和手动触发的工作流都会运行 [verify-windows](../.github/workflows/ci.yml)。Windows 作业还会导出游戏、复制外部数据，用 150 秒超时启动发行包，逐段播放十段视频至结束并检查日志中的 `AFTERHOURS_OK`。再对同一份 Windows 程序运行插件集成测试，验证运行中安装、启动、正常按键通关、分数写入、剧情切换卡带、视频触发、结算存档、跳过和卸载，并检查本体文件未变化。通过后可在 Actions 对应运行的 Artifacts 分别下载 `AfterHours-win-x64.zip` 和 `AfterHours-orbit.zip`。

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
