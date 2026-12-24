# 隐私与安全 / Privacy and security

## 离席前

**桌面遮罩下按 Alt + Tab，可能看到原窗口的标题和缩略图。** 0.4.10 单屏测试复现了这一现象。关闭截图或鼠标穿透开关不能保证隐藏系统切换器。当前测试版保留相同的遮挡机制。

- 只运行后台任务时，优先选择独立桌面。桌面切换可能影响依赖前台的应用和自动化。
- 使用桌面遮罩时，键盘仍可操作原窗口。开启鼠标穿透后，本机点击同样会生效。其他窗口或系统通知可能显示在遮罩上方。
- 允许截图后，兼容的捕获工具、录屏和共享屏幕可能显示原桌面。离席前请停止录屏和共享，并检查每块显示器。半透明或未覆盖的屏幕仍会显示内容。
- 两种方式均用于防止随手偷看。返回密码仅用于本应用。程序异常退出或具有足够权限的用户可能解除遮挡。处理敏感资料时，请锁定 Windows 并要求登录验证。恢复码请单独保管。

## 本机数据和权限

首次安装使用 `%LOCALAPPDATA%\NotYourPC`。仅存在旧版 `%LOCALAPPDATA%\dontouchmypc` 时，应用在旧目录继续读写。两者同时存在时使用新目录。

- 设置、场景、留言、图片路径、备份、可选历史与诊断只保存在上述本机目录。图片从本地读取。请勿公开原始文件。应用无遥测。
- 手动检查、启用自动检查或下载更新时，应用会通过 HTTPS 访问 GitHub 的 `gareth-su/NotYourPC` 发布页接口和附件服务。GitHub 可以看到 IP 地址、应用名称和请求的资源。应用不发送设置、活动记录或设备标识。检查时间、跳过的版本和提醒信息保存在同目录的 `updates.txt`。自动检查默认关闭。
- 更新清单签名绑定版本、说明、大小和 EXE 的 SHA-256。应用内置公钥。首次下载仍需自行确认来源，程序没有 Windows 代码签名。请勿在其他人可以修改的目录中运行或更新程序。
- 启用活动统计后，报告会包含输入活动的时间和次数。应用检查快捷键与返回手势，不记录具体按键内容。离席历史与诊断默认关闭，已有记录可在应用中清理。PIN 与恢复码保存为加盐校验值。
- 媒体选项可能控制系统播放器或静音当前输出设备。为判断是否跳过自动离席或暂停抖音，应用可检查播放器进程、窗口焦点和音频输出强弱，不录音。用快捷键进入桌面遮罩时，暂停或续播可能向抖音发送空格。请避开输入框。无声片段和手动切换视频会影响判断。
- 登录启动使用当前用户的 Run 项。托盘命令限本机会话，没有解锁或执行任意命令的接口。
- 反馈问题前请检查脱敏导出内容。不要提交私密截图、真实路径、密码、恢复码或原始日志。敏感问题请用私密渠道报告。

## 私密报告

如果发现新的隐私泄露或安全漏洞，请到项目的 GitHub 仓库，选择 **Security → Advisories → Report a vulnerability**（若已启用）。请写明完整版本号、Windows 版本、影响范围和使用虚构数据的最短复现步骤。

如果没有该按钮，请仅在 Issues 中请求维护者提供私密联系方式。收到可用渠道前，请保留具体细节，不要公开复现步骤、桌面截图、配置、凭据或原始日志。[GitHub 私密报告说明](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately)

## Before you leave

**Alt + Tab can expose window titles and thumbnails over the overlay.** Turning off capture or click-through does not guarantee that the switcher is hidden. The overlay still lets keystrokes reach your apps. Click-through also permits local clicks. Other windows, notifications, dimming or uncovered displays can reveal content. When capture is allowed, recordings and screen shares may show the underlying desktop. Stop sharing and recording, then check every monitor.

Use the isolated desktop for background jobs. Switching desktops can interrupt foreground automation. Both modes provide casual privacy. An app PIN only controls return through this tool. For sensitive work, lock Windows and require sign-in. Store recovery codes separately.

## Local data and controls

Fresh installs use `%LOCALAPPDATA%\NotYourPC`. If only the former `%LOCALAPPDATA%\dontouchmypc` folder exists, the app keeps using it. If both exist, it uses the new folder.

Settings, presets, notes, image paths, backups and optional records stay in the active local folder. There is no telemetry. Activity counting records times and counts without logging typed content. History and diagnostics are off by default. PINs and recovery codes are stored as salted verifiers.

Manual checks, opt-in automatic checks and downloads use the GitHub API and release asset hosts for `gareth-su/NotYourPC` over HTTPS. GitHub sees your IP address, app name and requested resources. No settings, usage records or device identifiers are sent. The app stores the last check time, skipped version and reminder data in `updates.txt`. Automatic checks are off by default.

The embedded public key verifies a signed manifest covering the version, notes, length and SHA-256 of the EXE. The EXE has no Windows code signature. Verify the initial download source and keep the app in a folder that other users cannot modify.

Media options can mute the current output or control a player. Automatic entry checks and Douyin controls can inspect player processes, window focus and audio levels without recording sound. Using the overlay shortcut may send Space to Douyin to pause or resume. Avoid text fields. Silence and manual playback changes can affect detection.

Startup uses the current user's Run key. Commands are local to the session and cannot unlock the desktop. Report sensitive issues privately. Review sanitized exports before sharing and omit personal screenshots, paths, credentials and raw logs.

## Private reports

If enabled, use **Security → Advisories → Report a vulnerability** in the GitHub repository. Include the full version, Windows build, impact and minimal steps using dummy data.

If the button is missing, open an issue asking only for a private contact method. Wait for a private channel before disclosing details. Keep reproduction steps, desktop images, configurations, credentials and logs out of public issues. [GitHub reporting guide](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately)
