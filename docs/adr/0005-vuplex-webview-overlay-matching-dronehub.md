# 使用游戏原生 Vuplex WebView 浮层面板（复刻 DroneHub 视觉规范）

Status: accepted

早期 [ADR-0004](0004-native-ugui-command-panel-over-webview-injection.md) 采用原生 uGUI 手算坐标绘制指挥台，实机反馈外观与游戏整体 WebView UI 割裂且按钮布局重叠错位。我们改为通过 `Vuplex.WebView` 向游戏活动 `CoreUI0`/`CoreUI1` iframe 注入 `carrier_panel.js`，100% 复刻 `DroneHub.html` 夜蓝渐变 + 琥珀金 `#f0b354` 配色与卡片网格，并用 `vuplex.postMessage('__ACUI__:' + json)` 由 `BaseWebView.HandleMessageEmitted` 接收命令后在主帧队列串行执行。

## Consequences

- 面板视觉、字体、阴影与点击穿透（`data-interactive` + `<button>`）与官方界面完全一致，且不再受 uGUI 手算坐标错位影响。
- 回调线程绝不直接读写游戏对象，所有写操作统一经 `ConcurrentQueue` 回到主帧 `CarrierWebUi.Tick()` 执行。
