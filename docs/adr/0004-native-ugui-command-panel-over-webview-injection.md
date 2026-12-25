# 使用原生 uGUI 覆盖面板而非 Vuplex WebView 注入

Status: superseded by [ADR-0005](0005-vuplex-webview-overlay-matching-dronehub.md)

游戏虽带有 WebView2 界面（ModCenter 与柜子扩展使用 JS 注入），但航母与无人机面板需要在战斗中高频点击单机、即时切换弹种、查看 6 架无人机实时弹药状态与冷却进度；走 WebView 需要跨线程 JS 探活、重建补推与复杂 CSS 适配，开发与排障成本极高。我们选用原生 uGUI `ScreenSpaceOverlay` 构建 `CarrierCommandUi`，自动借用游戏场景已有中文字体，并做指针悬停拦截防止点击穿透。

## Consequences

- 面板不依赖 WebView 生命周期，进档即用、零探活闪烁；后续若需统一美术皮肤再迁往 WebUI 或替换背景贴图。
- 必须显式处理 `EventSystem`/指针区域判断与 `ESC` 关闭，避免玩家操作面板时误触地面移动或选中背后建筑。
