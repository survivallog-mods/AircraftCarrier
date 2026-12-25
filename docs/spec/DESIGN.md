# AircraftCarrier（航空母舰防线）设计规格书

> 状态：v1.1.0（9×3 优雅修长版 + 8 机编队 + 两步原生交互 + 升级光效/特效）
> 关联词汇表：[CONTEXT.md](../../CONTEXT.md)
> 关联决策：[ADR-0001](../adr/0001-hard-surface-v36-fbx-urp-pipeline.md)、[ADR-0002](../adr/0002-single-configid-with-companion-upgrade-store.md)、[ADR-0003](../adr/0003-detached-runtime-drone-entities-and-raycast-selection.md)、[ADR-0005](../adr/0005-vuplex-webview-overlay-matching-dronehub.md)

## 1. 产品定位与核心功能

面向 Survival Log（生存日志）的门外超大型防御设施 Mod，新增可制作、可摆放、可升级、可被啃咬的陆基航空母舰（占地 `9×3` 格，`6.09m × 1.90m`）。

四大核心系统：
1. **门外超大型防御建筑**：ID `99020`，`SlotType = 10`，占 `9×3` 防御格（兼容全部基地地图），干净 4K 无 Crunch 军工钢板甲板，3 点舰岛夜间甲板照明灯，附专属 `256×256` 物品图标。
2. **航母 3 阶升级与垂发导弹**：Lv1（4 机位 / HP 600）→ Lv2（6 机位 / HP 1100 / 双联 VLS）→ Lv3（8 机位 / HP 1800 / 四联 VLS 齐射）。
3. **舰载无人机自动作战、高级特效与返航补弹**：8 架独立武装无人机（`2×4` 排布，间距 `0.98m`），支持枪口闪光、高速飞弹、三层爆炸冲击波、动态跳动火焰区与背部 5 格 LED 余弹指示（零散光）。
4. **原生两步交互与游戏同款 WebView 面板**：航母经 `Reducer_Web_SelectMenu` 注入「航母总控」免跑动直开 `DroneHub` 风格面板；无人机左键先亮 3D 琥珀金光环并出迷你浮窗，点击「武装升级」再开单机页切弹升级。

## 2. 配置表与 ID 分配

避开 `EndlessGuard`（`99005`）与 `RedAlertTowers`（`99006~99008` 及预留段 `99009~99019`），本 Mod 独占 ID **`99020`**。

| 表 | 关键字段 | 取值 | 说明 |
|---|---|---|---|
| `Config_TowerDevice` | `ID` / `FootW` / `FootH` | `99020` / `6` / `3` | 官方 `GetTowerFootprintSize` 无上限，原生支持 `6×3` |
| `Config_TowerDevice` | `AttackPriority` / `MaxAttackers` / `IsWalkThrough` | `1` / `6` / `false` | 阻挡型超大型设施，最多 6 只丧尸同时围咬 |
| `Config_TowerDevice` | `Attack` / `AttackInterval` / `AttackRange` | `0` / `999f` / `0f` | 禁用官方炮塔直伤，战斗全交 VLS 与无人机编队驱动 |
| `Config_TowerDevice` | `DeviceLine` / `Tier` | `"carrier"` / `1` | 独立设备线 |
| `Config_Furniture` | `ResName` / `SlotType` | `"P_AircraftCarrier"` / `10` | 门外防御位，由 `CarrierModelSupply` 补发模型 |
| `Config_Furniture` | `FurnitureHP` / `FurnitureHPMax` / `InstallTime` | `600` / `600` / `3600` | Lv1 基础耐久，升阶后由 `CarrierController` 同步上限 |
| `Config_Furniture` | `FurnitureFunc` / `RemoveFunc` / `MoveFunc` | `[9121, 9122]` / `[299]` / `[1608]` | 复刻防御设备标准修理/加固/拆除/搬动按钮 |
| `Config_Furniture` | `IsElectrical` / `PowerCost` | `false` / `0` | 首版免供电，便于实机直接体验全链路 |
| `Config_Item` | `Category` / `Size` / `weight` / `UseAction` | `14` / `[4, 4]` / `40000` / `100026004` | 「航空母舰包裹」，拆封安装为家具 `99020` |
| `Config_Item` | `Icon` / `WebIcon` | `ac_aircraft_carrier.png` | 经 `ModDevices.EnsureIcon` 落盘 `WebUI/Res/Icon/`，失败退回木板 |
| `Config_ProductionList` | `MaterialList` | `9009×2, 20378×6, 20373×8, 20371×8, 20381×4, 20372×6` | 防线 Lv4「工事技师」解锁；同步接 `LegacySaveRecipeUnlock` 放行老档 |

## 3. 航母升阶数值表（Lv1 → Lv3）

| 等级 | 耐久上限 | 活跃机位 | VLS 垂发导弹 | 升阶材料 |
|---|---|---|---|---|
| Lv1 | `600` | `2`（`Pad_01..02`） | 未解锁 | 初始建造 |
| Lv2 | `1000` | `4`（`Pad_01..04`） | 单发：射程 `18m`、冷却 `6.5s`、伤害 `140`、半径 `2.4m` | 不锈钢板 `20373×6`、集成电路 `20371×6`、重型电机 `20381×2`、强效土制炸药 `26140×4` |
| Lv3 | `1500` | `6`（`Pad_01..06`） | 三联齐射：射程 `24m`、冷却 `5.5s`、单发 `180×3`（间隔 `0.25s`）、半径 `2.8m` | 核心芯片 `9009×2`、碳纤维板 `20378×6`、集成电路 `20371×8`、强效土制炸药 `26140×6` |

## 4. 舰载无人机作战与三弹种独立升级（Lv1 → Lv5）

### 4.1 作战状态机
`Parked → Takeoff → Combat → RTB → Landing → Reloading → Parked`
- 默认侦测半径 `16m`（可通过 `modcenter.json` 调整）；巡航高度 `2.5m + slotIndex * 0.18m`；攻击盘旋半径 `2.6m`。
- 旋翼转速：待命/补弹 `120°/s`（轻转），起飞/战斗/返航 `1800°/s`。
- 背部 5 格微 LED 颜色：余弹 `>60%` 青色、`(20%, 60%]` 琥珀色、`<=20%` 脉冲红、`Reloading` 呼吸青。通过每架独立 `DroneV2Mat` 实例修改 `_EmissionColor` 实现，禁止挂载 `Point Light`。

### 4.2 三弹种分支数值

| 弹种 | 指标 | Lv1 | Lv2 | Lv3 | Lv4 | Lv5 |
|---|---|---:|---:|---:|---:|---:|
| **普通子弹（Normal）** | 单发伤害 | 14 | 20 | 26 | 32 | 38 |
| | 射击间隔（s） | 0.35 | 0.31 | 0.27 | 0.23 | 0.20 |
| | 载弹量 | 24 | 30 | 36 | 42 | 48 |
| | 补弹时长（s） | 2.6 | 2.3 | 2.0 | 1.7 | 1.4 |
| **爆炸弹（Explosive）** | 范围伤害 | 28 | 39 | 51 | 63 | 76 |
| | 爆炸半径（m） | 1.8 | 2.0 | 2.2 | 2.5 | 2.8 |
| | 射击间隔（s） | 1.15 | 1.05 | 0.95 | 0.85 | 0.75 |
| | 载弹量 | 8 | 10 | 12 | 14 | 16 |
| | 补弹时长（s） | 3.4 | 3.0 | 2.7 | 2.3 | 2.0 |
| **燃烧弹（Incendiary）** | 命中伤害 | 16 | 22 | 28 | 34 | 40 |
| | 灼烧 DPS（持续 4.0s，0.5s/跳） | 12 | 18 | 24 | 30 | 36 |
| | 燃烧半径（m） | 1.8 | 2.0 | 2.2 | 2.4 | 2.6 |
| | 射击间隔（s） | 1.05 | 0.95 | 0.85 | 0.75 | 0.65 |
| | 载弹量 | 10 | 12 | 15 | 17 | 20 |
| | 补弹时长（s） | 3.2 | 2.8 | 2.5 | 2.1 | 1.8 |

### 4.3 分支升级材料（`Lv k → Lv k+1`）
- **普通子弹**：`26133 子弹`（`10/16/22/30`）+ `20360 精致铁皮`（`2/3/4/5`）+ `20382 枪机组件`（`0/1/1/2`）
- **爆炸弹**：`26134 土制炸药`（`2/3/0/0`）+ `26140 强效土制炸药`（`0/0/2/4`）+ `20373 不锈钢板`（`2/3/4/5`）
- **燃烧弹**：`20386 自动点火器`（`1/1/2/3`）+ `20372 电线`（`2/3/4/5`）+ `20371 集成电路`（`0/1/2/3`）

## 5. 3D 资产契约与 Bundle 规范

- AssetBundle：`aircraftcarrier_assets`（`StandaloneWindows64`，`ChunkBasedCompression`），作为 `EmbeddedResource` 编入 DLL 并释出至 `BepInEx/plugins/AircraftCarrier/assets/aircraftcarrier_assets`。
- `CarrierPrefab`：干净 Y-up 根节点 `CarrierRoot`（尺寸 `4.12 × 1.94 × 1.89m`，`min.y = 0`，舰岛朝 `+Z` 远侧）。直属锚点：`Pad_01..Pad_06`（`y = 0.8419m`）、`Mast_Tip`、`VlsMuzzle_01..04`。
- `DeviceModel.Shape`：`BoxSize = (4.12, 1.94, 1.89)`、`BoxCenter = (0, 0.97, 0)`、`HeadBarY = 2.30`、`CenterY = 0.95`。
- `DronePrefab`：干净 Y-up 根节点 `DroneRoot`（尺寸 `~0.49 × 0.19 × 0.49m`，`min.y = 0`，机头朝 `+Z`），含 4 个独立旋翼子节点 `Rotor_FL/FR/RL/RR`。
- `MissilePrefab`：轻量战术垂发导弹（长 `0.55m`，弹头朝 `+Z`，带 `Exhaust` 尾焰挂点）。

## 6. 交互与 UI 协议

- **航母面板入口**：Harmony Postfix `OnSelectFurnitureShow` 记录当前选中航母实例，在屏幕下方居中弹出轻量「航母总控台」快捷按钮；点击打开 `CarrierCommandUi`。
- **单机直接点选**：`CarrierSelectionHook` 在左键按下且指针不在 UI 面板上时执行 `Physics.RaycastAll`，命中 `DroneUnit` 的 `SphereCollider(radius = 0.38f)` 即直接打开该架无人机的武装配置页。
- **面板内容**：原生 uGUI `ScreenSpaceOverlay`，借用游戏原生中文字体。支持查看/升级航母、查看 6 个机位状态（锁定/待命/起飞/作战/返航/补弹 + 余弹条）、一键跳转单机、切换弹种并升级当前分支（实时显示背包现有/所需材料数量）。

## 7. 伴生持久化契约

- 路径：`BepInEx/config/AircraftCarrier_save.json`（或同目录伴生文件），零修改游戏原生 `.bytes` 存档。
- JSON 结构：`{"slots": {"<slotKey>": {"<carrierKey>": {"level": 1, "drones": [{"ammo": 0, "levels": [1, 1, 1]}, ...]}}}}`。
- 原子写（`.tmp` → `File.Move(overwrite: true)`）+ 损坏自动重置为空不抛异常 + 跨槽 `MergeMaxInto` 应对自动保存换档名。

## 8. 验收标准

1. `dotnet test` 纯逻辑单测全部通过（`CarrierRulesTests`、`CarrierSaveStoreTests`）。
2. `dotnet build -c Release` 0 错误，DLL 内嵌 `modcenter.json`（UTF-8 无 BOM）、`ac_aircraft_carrier.png`、`aircraftcarrier_assets`。
3. 实机「设备六件事」通过：制作图标正确、门外 `6×3` 摆放、点选、悬停耐久、修理/加固/搬动/拆除、僵尸啃咬。
4. 航母升阶 Lv2/Lv3 后活跃机位变为 4/6 且 VLS 发射追踪导弹轰炸丧尸；无人机自动起飞作战、余弹 LED 变色无散光、空弹/清场自动返航补弹；单架无人机点击切换三弹种与升级保留分支进度。
