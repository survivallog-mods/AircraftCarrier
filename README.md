# SurvivalLog.AircraftCarrier（航空母舰防线）

为 *Survival Log（生存日志）* 新增门外 `9×3` 超大型陆基航空母舰防御建筑、8 架独立舰载武装无人机与 VLS 垂发追踪导弹系统的独立 BepInEx 6 IL2CPP Mod。

## 功能概览

- **门外 `9×3` 超大型防御设施**（ID `99020`）：无损加长至 `6.09m × 1.90m` 干净 4K 军工钢板甲板（无 Crunch 压缩），防线 Lv4「工事技师」解锁制作「航空母舰包裹」，支持点选、查看耐久、修理、加固、搬动、拆除与被全部丧尸啃咬，附专属 `256×256` 图标。
- **航母 3 阶升级（Lv1 → Lv3）**：
  - Lv1：耐久 `600`，启用 `4` 架无人机。
  - Lv2：耐久 `1100`，启用 `6` 架无人机，解锁双联装 VLS 垂发追踪导弹。
  - Lv3：耐久 `1800`，启用 `8` 架无人机，解锁四联装 VLS 垂发导弹齐射。
- **舰载无人机自动作战与补弹**：丧尸靠近自动垂直起飞攻击，机身背部 5 格微 LED 指示余弹（无夜间散光），空弹或清场自动返航降落补弹；含枪口闪光、高速飞弹、三层爆炸冲击波、动态跳动火焰区与导弹烟柱尾焰特效。
- **原生两步交互与游戏同款 WebView 面板**：
  - 点击航母弹出官方 `SelectMenu` 菜单，选「**航母总控**」免跑动直开 `DroneHub` 风格总控台（4×2 八机位网格）。
  - 点击任意一架无人机先亮起 **3D 琥珀金光环** 并弹出迷你菜单，点击「**武装升级**」再开单机页自由切换 **普通子弹 / 爆炸弹 / 燃烧弹** 并独立升至 Lv5。

## 文档

- 领域词汇表：[CONTEXT.md](CONTEXT.md)
- 设计规格书：[docs/spec/DESIGN.md](docs/spec/DESIGN.md)
- 架构决策记录：[docs/adr/](docs/adr/)

## 构建与安装

- 将 `SurvivalLog.AircraftCarrier.dll` 放入 `<游戏根目录>\BepInEx\plugins\` 即可（AssetBundle、图标、WebView 面板与 ModCenter 清单均已内嵌于 DLL，首次启动自动释出）。
- 本地构建：`dotnet build SurvivalLog.AircraftCarrier/SurvivalLog.AircraftCarrier.csproj -c Release`
- 单元测试：`dotnet test SurvivalLog.AircraftCarrier.Tests/SurvivalLog.AircraftCarrier.Tests.csproj`
