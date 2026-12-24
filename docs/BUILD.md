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
