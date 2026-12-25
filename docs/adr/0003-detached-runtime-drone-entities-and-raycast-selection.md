# 舰载无人机作为独立运行时 GameObject 而非官方 Furniture/Agent

每架无人机需要垂直起飞、离舰盘旋射击、独立返航降落，并允许玩家在甲板或空中单独左键点击配置；若挂在航母节点下或注册为官方 `Agent`，既会受官方 `DeviceModel.Sweep` 剥除子件碰撞体的影响而无法单选，又会干扰官方寻路与门外占地结算。我们让 `CarrierController` 在运行时把无人机生成在独立根 `GameObject` 上，放在非 `Furniture` 层并挂载独立 `SphereCollider`，由 `CarrierSelectionHook` 执行射线点选。

## Consequences

- 航母移动时必须由 `CarrierController` 实时重算 `Pad_01..06` 世界坐标并同步到各无人机；航母销毁或拆除时必须在 `OnDestroy` 中销毁名下全部无人机，防止残留孤儿对象。
- 无人机不参与官方僵尸啃咬目标池，敌军仅攻击航母本体。
