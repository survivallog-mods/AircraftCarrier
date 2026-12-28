using System;
using System.Collections.Generic;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母制造、升阶、五大科技研发与无人机三弹种升级的正式材料清单。</summary>
internal static class CarrierMaterialsCatalog
{
    // 1. 航母包裹（99020）正式制造配方（11 件 / 共占 28 格，适配原版 6×6=36 格工作台且全部可制作、任意顺序 100% 装入）
    private static readonly int[] FormalCarrierCraftIds =
    {
        9009, 9009,                   // 核心芯片(2×2) ×2 = 8 格
        20378,                        // 碳纤维板(2×2) ×1 = 4 格
        20373, 20373,                 // 不锈钢板(2×2) ×2 = 8 格
        20371, 20371, 20371, 20371,   // 集成电路(1×1) ×4 = 4 格
        20372, 20372,                 // 电线(2×1)     ×2 = 4 格
    };

    // 2. 专用弹药正式制造配方（全 T1/T2 易量产耗材，工作台仅占 4~7 格，单次多盒/多枚产出，避免航母长期停火）
    private static readonly int[] FormalExplosiveCraftIds = { 20004, 20004, 26134, 20003 };  // 铁皮×2 + 土制炸药×1 + 废塑料×1 -> 2 盒（60 发，占 4 格）
    private static readonly int[] FormalIncendiaryCraftIds = { 20004, 20004, 15504, 20003 }; // 铁皮×2 + 普通酒精×1 + 废塑料×1 -> 2 盒（50 发，占 5 格）
    private static readonly int[] FormalMissileCraftIds = { 20004, 20004, 20210, 26134 };    // 铁皮×2 + 电器元件×1 + 土制炸药×1 -> 3 枚（占 7 格）

    // 3. 航母本体升阶正式材料（索引对应目标等级 2..5 -> 0..3；全部高级件均可工作台制作）
    private static readonly CostItem[][] FormalCarrierUpgradeCosts =
    {
        new[] { new CostItem(20373, 4), new CostItem(20371, 3), new CostItem(20372, 4), new CostItem(20362, 1) },
        new[] { new CostItem(20373, 6), new CostItem(20378, 4), new CostItem(20371, 5), new CostItem(20362, 2), new CostItem(26140, 4) },
        new[] { new CostItem(20373, 8), new CostItem(20378, 6), new CostItem(20371, 6), new CostItem(20362, 3), new CostItem(9009, 1), new CostItem(26140, 6) },
        new[] { new CostItem(20373, 10), new CostItem(20378, 8), new CostItem(20371, 8), new CostItem(20362, 4), new CostItem(9009, 2), new CostItem(26140, 8) },
    };

    // 4. 五大科技研发正式材料（[techIdx][targetLv - 1]；全部高级件均可工作台制作）
    private static readonly CostItem[][][] FormalTechUpgradeCosts =
    {
        // Armor：护甲增强
        new[]
        {
            new[] { new CostItem(20311, 4), new CostItem(20360, 6) },
            new[] { new CostItem(20311, 6), new CostItem(20373, 4) },
            new[] { new CostItem(20373, 6), new CostItem(20378, 4), new CostItem(20311, 6) },
            new[] { new CostItem(20373, 8), new CostItem(20378, 6), new CostItem(20312, 4) },
            new[] { new CostItem(20373, 12), new CostItem(20378, 10), new CostItem(9009, 1) },
        },
        // Firepower：火力研发
        new[]
        {
            new[] { new CostItem(20362, 1), new CostItem(20371, 2), new CostItem(20360, 4) },
            new[] { new CostItem(20362, 2), new CostItem(20371, 3), new CostItem(26140, 3) },
            new[] { new CostItem(20362, 2), new CostItem(20371, 5), new CostItem(26140, 5), new CostItem(9009, 1) },
            new[] { new CostItem(20362, 3), new CostItem(20371, 6), new CostItem(26140, 6), new CostItem(9009, 1) },
            new[] { new CostItem(20362, 4), new CostItem(20371, 8), new CostItem(26140, 8), new CostItem(9009, 2) },
        },
        // Storage：库存改造
        new[]
        {
            new[] { new CostItem(20004, 8), new CostItem(20360, 3) },
            new[] { new CostItem(20360, 5), new CostItem(20373, 3) },
            new[] { new CostItem(20373, 5), new CostItem(20311, 4) },
            new[] { new CostItem(20373, 7), new CostItem(20378, 4), new CostItem(20362, 1) },
            new[] { new CostItem(20373, 10), new CostItem(20378, 6), new CostItem(20362, 2) },
        },
        // AutoRepair：自动维修
        new[]
        {
            new[] { new CostItem(20302, 2), new CostItem(20371, 2), new CostItem(20372, 4) },
            new[] { new CostItem(20302, 3), new CostItem(20371, 3), new CostItem(20362, 1) },
            new[] { new CostItem(20302, 4), new CostItem(20371, 4), new CostItem(20362, 2), new CostItem(20373, 4) },
            new[] { new CostItem(20302, 6), new CostItem(20371, 5), new CostItem(20362, 2), new CostItem(9009, 1) },
            new[] { new CostItem(20302, 8), new CostItem(20371, 6), new CostItem(20362, 3), new CostItem(9009, 1) },
        },
        // Energy：能耗优化
        new[]
        {
            new[] { new CostItem(20372, 6), new CostItem(20371, 2) },
            new[] { new CostItem(20372, 8), new CostItem(20371, 3), new CostItem(20210, 2) },
            new[] { new CostItem(20372, 10), new CostItem(20371, 4), new CostItem(20210, 3), new CostItem(20378, 3) },
            new[] { new CostItem(20371, 6), new CostItem(20210, 4), new CostItem(20378, 4), new CostItem(9009, 1) },
            new[] { new CostItem(20371, 8), new CostItem(20210, 5), new CostItem(20378, 6), new CostItem(9009, 2) },
        },
    };

    // 5. 单架无人机三弹种升级正式材料（[ammoType][targetLv - 2]；全部高级件均可工作台制作）
    private static readonly CostItem[][][] FormalAmmoUpgradeCosts =
    {
        // Normal：普通子弹（26133 按整盒计，1 盒 = 100 发）
        new[]
        {
            new[] { new CostItem(20360, 2), new CostItem(26133, 1) },
            new[] { new CostItem(20360, 3), new CostItem(20361, 1), new CostItem(26133, 1) },
            new[] { new CostItem(20373, 2), new CostItem(20361, 1), new CostItem(26133, 2) },
            new[] { new CostItem(20373, 3), new CostItem(20361, 2), new CostItem(20371, 2) },
        },
        // Explosive：爆炸弹
        new[]
        {
            new[] { new CostItem(26134, 2), new CostItem(20360, 2) },
            new[] { new CostItem(26134, 3), new CostItem(20373, 2) },
            new[] { new CostItem(26140, 2), new CostItem(20373, 3), new CostItem(20371, 1) },
            new[] { new CostItem(26140, 4), new CostItem(20373, 4), new CostItem(20371, 2) },
        },
        // Incendiary：燃烧弹
        new[]
        {
            new[] { new CostItem(20372, 2), new CostItem(20210, 1) },
            new[] { new CostItem(20372, 3), new CostItem(20210, 1), new CostItem(20360, 2) },
            new[] { new CostItem(20372, 4), new CostItem(20210, 2), new CostItem(20371, 1) },
            new[] { new CostItem(20372, 5), new CostItem(20210, 2), new CostItem(20371, 2), new CostItem(20378, 2) },
        },
    };

    private static readonly Dictionary<int, string> FallbackItemNames = new()
    {
        [9009] = "核心芯片",
        [15504] = "普通酒精",
        [20003] = "废塑料",
        [20004] = "铁皮",
        [20210] = "电器元件",
        [20302] = "维修零件",
        [20311] = "强化加固件",
        [20312] = "钢化玻璃",
        [20360] = "精致铁皮",
        [20361] = "铁棍",
        [20362] = "铁制零件",
        [20371] = "集成电路",
        [20372] = "电线",
        [20373] = "不锈钢板",
        [20378] = "碳纤维板",
        [26133] = "子弹",
        [26134] = "土制炸药",
        [26140] = "强效土制炸药",
        [99022] = "爆炸弹",
        [99023] = "燃烧弹",
        [99024] = "巡航导弹",
    };

    internal static int[] GetCarrierCraftMaterials() => FormalCarrierCraftIds;

    internal static int[] GetAmmoCraftMaterials(int ammoItemId) => ammoItemId switch
    {
        99022 => FormalExplosiveCraftIds,
        99023 => FormalIncendiaryCraftIds,
        99024 => FormalMissileCraftIds,
        _ => FormalExplosiveCraftIds
    };

    internal static int GetAmmoCraftProductCount(int ammoItemId) => ammoItemId switch
    {
        99022 => 2,
        99023 => 2,
        99024 => 3,
        _ => 1
    };

    internal static CostItem[] GetCarrierUpgradeCost(int targetLevel)
    {
        if (targetLevel < 2 || targetLevel > CarrierRules.MaxCarrierLevel) return Array.Empty<CostItem>();
        return FormalCarrierUpgradeCosts[targetLevel - 2];
    }

    internal static CostItem[] GetTechUpgradeCost(CarrierTechType tech, int targetLevel)
    {
        if (targetLevel < 1 || targetLevel > CarrierRules.MaxTechLevel) return Array.Empty<CostItem>();
        var idx = Math.Clamp((int)tech, 0, CarrierRules.TechTypeCount - 1);
        return FormalTechUpgradeCosts[idx][targetLevel - 1];
    }

    internal static CostItem[] GetAmmoUpgradeCost(AmmoType type, int targetLevel)
    {
        if (targetLevel < 2 || targetLevel > CarrierRules.MaxAmmoLevel) return Array.Empty<CostItem>();
        var idx = Math.Clamp((int)type, 0, CarrierRules.AmmoBranchCount - 1);
        return FormalAmmoUpgradeCosts[idx][targetLevel - 2];
    }

    internal static string FallbackItemName(int itemId) =>
        FallbackItemNames.TryGetValue(itemId, out var name) ? name : $"物品{itemId}";
}
