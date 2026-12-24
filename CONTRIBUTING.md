# 参与 dontouchmypc

[English](#contributing) · [路线图](docs/ROADMAP.md) · [构建与测试](docs/BUILD.md)

## 反馈与建议

- 普通问题请用 Bug 模板，写明完整版本号、Windows 版本、保护方式和最短复现步骤。遮挡问题请分别描述肉眼和截图看到的效果。
- 功能建议请先描述实际任务和预期结果。平台适配请附系统和架构，以及能否参与实机测试。
- 安全漏洞、隐私泄露和可绕过保护的细节请走[私密报告流程](SECURITY.md#私密报告)。不要公开真实桌面、配置、日志、PIN 或恢复码。

## 提交改动

1. 从 main 新建分支。每次提交聚焦一个问题，界面改动同步中英文。
2. 在 Windows x64 源码根目录运行 `pwsh -NoProfile -File .\Build.ps1 -Test`。涉及发布文件时另跑 `pwsh -NoProfile -File .\Package.ps1`。
3. 修改截图时可用 `Verify.ps1` 重建，提交前检查差异，避免时钟变化和个人信息混入。涉及保护与返回时，先在无敏感资料的测试环境验证。不能完成的场景注明未测。
4. 在拉取请求里说明改动目的、验证结果和局限。请勿提交 bin、原始日志、本地配置或访问凭据。贡献沿用项目的 [MIT 许可](LICENSE)。

## Contributing

Use the bug template for reproducible issues. Include the full app version, Windows build, method and steps. Describe physical visibility separately from screenshots. Feature requests should explain the task and desired outcome. For new platforms, include the architecture and whether you can test on real hardware.

Follow the [private reporting process](SECURITY.md#private-reports) for sensitive issues. Keep desktop contents, credentials, settings, PINs, recovery codes and raw logs out of public reports.

1. Branch from main. Keep the change focused and update both languages for UI changes.
2. Run `pwsh -NoProfile -File .\Build.ps1 -Test` on Windows x64. Run `Package.ps1` for packaging changes.
3. Use `Verify.ps1` to refresh screenshots when needed. Check for incidental clock changes and personal data. Test entry and recovery on a non-sensitive setup.
4. Explain what changed, the checks you ran and any gaps in the pull request. Leave build outputs and local data out of commits. Contributions use the project's [MIT license](LICENSE).
