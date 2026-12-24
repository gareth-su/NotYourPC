# 产品路线图 / Roadmap

[首页](../README.md) · [English home](../README.en.md) · [实测范围](COMPATIBILITY.md) · [参与贡献](../CONTRIBUTING.md)

近期优先验证 Windows 离席与返回的可靠性，尤其是多屏、混合缩放、睡眠唤醒和意外退出。桌面遮罩下 Alt + Tab 仍可能显示窗口信息。后续会评估如何减少暴露，同时保留 Computer Use 操作能力。

Near-term testing focuses on entry and recovery across monitors, mixed DPI, wake and unexpected exits. Alt + Tab can still expose window information over the overlay. We plan to investigate ways to limit exposure while preserving desktop automation.

| 平台 / Platform | 状态 / Status | 下一步 / Next step |
| --- | --- | --- |
| Windows 10 / 11 x64 | 当前目标 / Current target | 验证首次运行和升级。Test first run and upgrades. |
| Windows on ARM64 | 待验证 / Unverified | 先测试现有 x64 包。Test the x64 build on hardware first. |
| macOS | 技术预研 / Research | 验证物理遮挡、截图和输入能否同时满足需求。Explore cover, capture and input compatibility. |
| Windows x86 (32-bit), Linux | 暂不支持 / Unsupported | 暂无发布计划。No release planned. |

以上为评估方向，暂无发布日期。Research items have no scheduled release.
