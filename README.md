# SurvivalLog.AircraftCarrier（航空母舰防线）

为 *Survival Log（生存日志）* 新增门外 `6×3` 超大型陆基航空母舰防御建筑、6 架独立舰载武装无人机与 VLS 垂发追踪导弹系统的独立 BepInEx 6 IL2CPP Mod。

## 功能概览

- **门外 `6×3` 超大型防御设施**（ID `99020`）：防线 Lv4「工事技师」解锁制作「航空母舰包裹」，支持点选、查看耐久、修理、加固、搬动、拆除与被全部丧尸啃咬，附专属 `256×256` 图标。
- **航母 3 阶升级（Lv1 → Lv3）**：
  - Lv1：耐久 `600`，启用 `2` 架无人机。
  - Lv2：耐久 `1000`，启用 `4` 架无人机，解锁单发 VLS 垂发追踪导弹。
  - Lv3：耐久 `1500`，启用 `6` 架无人机，解锁三联装 VLS 垂发导弹齐射。
- **舰载无人机自动作战与补弹**：丧尸靠近自动垂直起飞攻击，机身背部 5 格微 LED 指示余弹（无夜间散光），空弹或清场自动返航降落补弹。
- **单机独立选中与三弹种升级**：左键直接点击甲板或空中任意一架无人机，独立切换 **普通子弹 / 爆炸弹 / 燃烧弹** 并各自升至 Lv5（切换保留各分支等级）。

## 文档

- 领域词汇表：[CONTEXT.md](CONTEXT.md)
- 设计规格书：[docs/spec/DESIGN.md](docs/spec/DESIGN.md)
- 架构决策记录：[docs/adr/](docs/adr/)

## 构建与安装

- 将 `SurvivalLog.AircraftCarrier.dll` 放入 `<游戏根目录>\BepInEx\plugins\` 即可（AssetBundle、图标与 ModCenter 清单均已内嵌于 DLL，首次启动自动释出）。
- 本地构建：使用套件自带 .NET 6 SDK 执行 `dotnet build SurvivalLog.AircraftCarrier/SurvivalLog.AircraftCarrier.csproj -c Release`。
- 单元测试：执行 `dotnet test SurvivalLog.AircraftCarrier.Tests/SurvivalLog.AircraftCarrier.Tests.csproj`。
- 说明：大体积原始 3D 模型（`raw/`）、烘焙中间产物（`work/`）与 `4K` 源贴图不纳入 Git 仓库。
