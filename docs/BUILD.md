# 从源码构建

[中文首页](../README.md) · [English](#build-on-windows)

在 Windows 10 或 11 x64 上使用 .NET Framework 4.8 的 Framework64 编译器和 WPF。以下命令已用 PowerShell 7 验证。在解压后的**源码根目录**运行，目录里应有 `Package.ps1` 和 `src`。

~~~powershell
pwsh -NoProfile -File .\Package.ps1
~~~

脚本会编译、运行测试并打包。完成后在 `bin` 中找到 `NotYourPC.exe`、以 `-win-x64.zip` 结尾的便携包和 `SHA256SUMS.txt`。在发布或转发前，用以下命令核对文件哈希。

~~~powershell
Get-FileHash .\bin\NotYourPC.exe, .\bin\*-win-x64.zip -Algorithm SHA256
Get-Content .\bin\SHA256SUMS.txt
~~~

- 只编译并测试可运行 `pwsh -NoProfile -File .\Build.ps1 -Test`。
- 需要刷新文档截图时运行 `pwsh -NoProfile -File .\Verify.ps1`。脚本会覆盖 `docs` 下对应的截图。非活动桌面测试需额外指定 `-HiddenDesktop`，详见[验证范围](COMPATIBILITY.md)。
- 如果系统阻止脚本，请先确认源码来源和本机策略。无需为此全局关闭执行策略。便携包内没有构建脚本，使用已编译的 EXE 无需 PowerShell。

## 本地生成发布候选

在干净的 Git 工作区内使用 PowerShell 7。普通构建和从源码 ZIP 构建仍使用上面的 `Package.ps1`。完整发布演练只读取已提交的文件，不创建标签或上传。

~~~powershell
$tag = 'v' + (Get-Content VERSION -Raw).Trim()
$folder = .\Release.ps1 -Tag $tag
.\tests\ReleaseChecks.ps1 -Folder $folder
$folder
~~~

输出目录中，EXE、便携包、源码包和 SHA256SUMS.txt 是四个附件。RELEASE.md 是草稿正文。源码 ZIP 解压后会再次构建和测试，便携包内的程序与独立 EXE 必须一致。额外的本机文件不能进入源码包。

更新版本时，修改 `VERSION`、清单中的四段数字、中英文 README、界面演示及更新日志首节，再运行 `Verify.ps1` 更新关于页截图。详细版本采用 X.Y.Z、X.Y.Z-beta.N 或 X.Y.Z-rc.N。文件版本与清单使用 X.Y.Z.0。新文件种类需在 `Release.ps1` 中审核归档范围。

推送 main、提出拉取请求和手动运行只构建。推送匹配的版本标签才会尝试创建草稿。公开前还需添加更新签名，并复核版本、校验清单、已知限制、私密报告渠道和预发布标记。

## 发布应用内更新

1. 使用已审阅的相同版本源码和 PowerShell 7。运行 `./tests/UpdateLab.ps1`。它用临时密钥测试本地升级、重启和回滚，不联网，不使用发行密钥。
2. 下载并解压本次构建的 `verified-release`，保留四个附件和 RELEASE.md。核对来源、标签提交和独立 EXE 的 SHA-256 与草稿一致。在持有密钥的账户中运行 `./scripts/SignUpdate.ps1 -Folder <解压目录>`。只签经过审核的构建。不要用另一次编译的程序代替。
3. 将上一级目录生成的 `NotYourPC.update` 作为第五个附件加到同一份草稿。保留文件名和内容。核对附件、预发布标记和仓库路径后再公开。缺少签名时客户端会跳过该版本。当前使用 `gareth-su/NotYourPC` 的最近 100 条公开发布记录。

公钥在 `src/UpdateKey.cs`。维护者私钥用 Windows DPAPI 绑定当前用户，位于 `%LOCALAPPDATA%\NotYourPC-ReleaseSigning\update-key.dpapi`。严禁提交、上传私钥或把它放进构建产物。提前安排受保护的账户和密钥恢复方案。只复制加密文件到其他电脑无法保证可用。密钥遗失后，旧客户端无法信任新密钥，需手动升级。独立发行的分支应先更换仓库路径和信任密钥，只有在没有公钥文件和本地密钥的全新环境中才能运行 `-Initialize`。

## Build on Windows

[English home](../README.en.md) · [User guide](GUIDE.en.md)

Use Windows 10 or 11 x64 with the .NET Framework 4.8 Framework64 compiler and WPF. The commands below were tested with PowerShell 7. Open the **source folder** containing `Package.ps1` and `src`.

~~~powershell
pwsh -NoProfile -File .\Package.ps1
~~~

The script compiles, runs tests and creates the portable ZIP. Check the hashes of the EXE and the ZIP against `bin\SHA256SUMS.txt`.

~~~powershell
Get-FileHash .\bin\NotYourPC.exe, .\bin\*-win-x64.zip -Algorithm SHA256
Get-Content .\bin\SHA256SUMS.txt
~~~

- For a build and tests only, run `pwsh -NoProfile -File .\Build.ps1 -Test`.
- To regenerate the screenshots in `docs`, run `pwsh -NoProfile -File .\Verify.ps1`. This replaces existing screenshots. The optional `-HiddenDesktop` switch adds [non-active desktop checks](COMPATIBILITY.md).
- If scripts are blocked, check the source and your local execution policy. Keep machine-wide protections in place. The portable ZIP ships without build scripts. Running the compiled EXE does not require PowerShell.

## Local release rehearsal

Use PowerShell 7 in a clean Git checkout. Run the commands below to build from the committed source archive, compare portable files, verify the release checksums and simulate the draft command without creating tags or uploading.

~~~powershell
$tag = 'v' + (Get-Content VERSION -Raw).Trim()
$folder = .\Release.ps1 -Tag $tag
.\tests\ReleaseChecks.ps1 -Folder $folder
$folder
~~~

The EXE, portable ZIP, source ZIP and SHA256SUMS.txt are the four assets. RELEASE.md is the draft body. Keep VERSION, the manifest, both READMEs, the demo, the first changelog entry and the About screenshots in sync. Beta and RC tags include the full suffix. Only a matching tag push can create a draft. Review the assets, private reporting channel, known limitations and prerelease flag before publishing manually.

## Signing an app update

Run `./tests/UpdateLab.ps1` for a local upgrade and rollback with an ephemeral key. Download the exact `verified-release` artifact, verify its source commit and compare the EXE hash to the draft. From a trusted checkout of the matching tag, run `./scripts/SignUpdate.ps1 -Folder <extracted-folder>` in PowerShell 7 under the signing account. Attach the resulting `NotYourPC.update` from the parent directory as a fifth asset before publishing. A local rebuild can produce a different hash. The app considers the latest 100 public releases of `gareth-su/NotYourPC` with both required assets.

Keep the DPAPI-protected signing key under `%LOCALAPPDATA%\NotYourPC-ReleaseSigning` private and outside CI. Plan secure recovery for the Windows account and key. Loss of the key requires a manual client upgrade. Forks should replace the update source and public key before distribution. Use `-Initialize` only in a fresh environment without either key.
