<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/brand/cover-dark.svg">
  <img src="docs/brand/cover-light.svg" alt="NotYourPC" width="100%">
</picture>

<p align="center">
  <strong>离席时隐藏桌面，让后台任务继续运行。</strong><br>
  v0.5.0-beta.2 · Windows 10 / 11 x64 · 免安装 · 默认离线 · MIT
</p>

<p align="center">
  <strong><a href="https://github.com/gareth-su/NotYourPC/releases/download/v0.5.0-beta.2/NotYourPC-0.5.0-beta.2-win-x64.zip">下载 Windows x64 便携包</a></strong>　·　<a href="https://github.com/gareth-su/NotYourPC/releases/tag/v0.5.0-beta.2">单文件版与校验值</a>
</p>

<p align="center">
  <a href="#快速开始">快速开始</a>　·　<a href="docs/GUIDE.md">使用手册</a>　·　<a href="SECURITY.md">隐私与安全</a>　·　<a href="README.en.md">English</a>
</p>

在宿舍或办公室，用自选快捷键遮住工作窗口，回来后接着用。适合编译、下载和 Codex 后台任务。NotYourPC 可独立运行，无需管理员权限。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/dark-overview.png">
  <img src="docs/overview.png" alt="概览页可切换保护方式、画面、空闲时间和 F10 快捷键" width="100%">
</picture>

## 快速开始

需要 **.NET Framework 4.8**。当前测试版没有 Windows 代码签名。如果你拿到的是源码，先[在本机生成便携包](docs/BUILD.md)。

1. **打开程序**　如果旧版还在运行，先从托盘退出。将便携包解压到固定目录，打开 `NotYourPC.exe`。
2. **预览 15 秒**　在「离席保护 → 保护画面」点「全屏预览」。检查每块屏幕。按返回快捷键可以提前结束，不操作也会自动返回。
3. **正式离席**　默认双击 <kbd>F10</kbd> 进入，再双击返回。可在「离席保护 → 进入与返回」更换快捷键。正式保护没有倒计时，确认画面已遮住再离开。免密时也可长按 <kbd>Esc</kbd> 5 秒返回。

## 该选哪种保护方式？

| 想让电脑做什么 | 选择 | 离席期间 |
| --- | --- | --- |
| 编译、下载或运行后台任务 | **独立桌面**（默认） | 切到另一张桌面。后台任务通常会继续，依赖前台窗口的操作可能暂停。 |
| 让 Computer Use 截图、点击原窗口 | **桌面遮罩**（实验性） | 停留在原桌面，在「保护方式」按需开启截图和鼠标操作。 |

> **使用遮罩时，按 Alt + Tab 可能看到窗口标题和缩略图。** 键盘仍能操作原窗口。允许鼠标穿透后，本机点击也会生效。允许截图后，录屏和共享可能显示原桌面。处理敏感资料时，请锁定 Windows 并要求登录验证。[查看实测范围](docs/COMPATIBILITY.md)

## 按自己的习惯设置

两种模式共用保护画面。可以让主屏显示时钟和留言，副屏保持纯黑。也可以换成纯色或本地图片，按场景保存为预设。

| 时钟与留言 | 进入快捷键 | 电源设置 |
| :---: | :---: | :---: |
| <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-clock.png"><img src="docs/clock.png" alt="时钟与留言" width="100%"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-section1-4.png"><img src="docs/section1-4.png" alt="进入快捷键" width="100%"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-page3.png"><img src="docs/page3.png" alt="电源设置" width="100%"></picture> |

在概览里直接调整自动离席、登录启动和防睡眠。按 <kbd>Ctrl</kbd> + <kbd>K</kbd> 搜索设置。更多画面可在解压后打开 `docs/demo.html` 离线查看。

## 常见问题

**怎么更新？** 打开「偏好设置 → 关于 → 软件更新」，点「检查更新」。默认仅检查稳定版，想试用下一版测试版，请选「包含测试版」并保存。自动检查默认关闭。[了解更新与重启](docs/GUIDE.md#软件更新)

**电脑还会睡眠吗？** 默认会请求 Windows 暂缓空闲睡眠。手动睡眠、合盖或低电量仍可能中断任务。息屏与睡眠是两回事。

**F10 没反应怎么办？** 两次按键之间先松开，间隔不超过 0.6 秒。部分笔记本需要按住 <kbd>Fn</kbd>。调试程序时 F10 也可能传给前台应用，可在「离席保护 → 进入与返回」改用组合键。

**怎样彻底退出？** 关掉设置窗口后，快捷键仍然有效。返回桌面后，右键单击托盘里的月牙图标，选择「退出」。

[使用手册与命令行](docs/GUIDE.md) · [构建与测试](docs/BUILD.md) · [路线图](docs/ROADMAP.md) · [参与贡献](CONTRIBUTING.md) · [更新记录](CHANGELOG.md) · [MIT 许可证](LICENSE) · © 2026 gareth-su
