# 从源码构建

[中文首页](../README.md) · [English](#build-on-windows)

在 Windows 10 或 11 x64 上使用 .NET Framework 4.8 的 Framework64 编译器和 WPF。以下命令已用 PowerShell 7 验证。在解压后的**源码根目录**运行，目录里应有 `Package.ps1` 和 `src`。

~~~powershell
pwsh -NoProfile -File .\Package.ps1
~~~

脚本会编译、运行测试并打包。完成后在 `bin` 中找到 `dontouchmypc.exe`、以 `-win-x64.zip` 结尾的便携包和 `SHA256SUMS.txt`。在发布或转发前，用以下命令核对文件哈希。

~~~powershell
Get-FileHash .\bin\dontouchmypc.exe, .\bin\*-win-x64.zip -Algorithm SHA256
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

推送 main、提出拉取请求和手动运行只构建。推送匹配的版本标签才会尝试创建草稿。发布前检查版本、校验清单、四个附件、已知限制、私密报告渠道和预发布标记。由维护者决定是否公开。

## Build on Windows

[English home](../README.en.md) · [User guide](GUIDE.en.md)

Use Windows 10 or 11 x64 with the .NET Framework 4.8 Framework64 compiler and WPF. The commands below were tested with PowerShell 7. Open the **source folder** containing `Package.ps1` and `src`.

~~~powershell
pwsh -NoProfile -File .\Package.ps1
~~~

The script compiles, runs tests and creates the portable ZIP. Check the hashes of the EXE and the ZIP against `bin\SHA256SUMS.txt`.

~~~powershell
Get-FileHash .\bin\dontouchmypc.exe, .\bin\*-win-x64.zip -Algorithm SHA256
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
