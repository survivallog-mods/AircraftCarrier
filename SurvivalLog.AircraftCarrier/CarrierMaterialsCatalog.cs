using System;
using System.Collections.Generic;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母制造、升阶、五大科技研发与无人机三弹种升级的完整正式材料清单 + 一键测试低价开关。</summary>
internal static class CarrierMaterialsCatalog
{
    /// <summary>
    /// 测试低价总开关：
    /// true  = 全部制造、升阶、科技研发、无人机升级临时消耗「铁皮(20004) × 1」，方便快速实机验收；
    /// false = 一键恢复全部正式阶梯材料（见 docs/materials-balance.md）。
    /// </summary>
    internal const bool TestCheapMaterials = true;

    private static readonly CostItem[] TestOneIron = { new(20004, 1) };

    // 工作台按 MaterialList 排序键唯一索引配方，4 条测试制造配方必须互异且与官方全表零冲突
    private static readonly int[] TestCarrierCraftIds = { 20001, 20001, 20004 };               // 纸片×2 + 铁皮×1
    private static readonly int[] TestExplosiveCraftIds = { 20001, 20001, 20001, 20004 };      // 纸片×3 + 铁皮×1
    private static readonly int[] TestIncendiaryCraftIds = { 20001, 20001, 20004, 20004 };     // 纸片×2 + 铁皮×2
    private static readonly int[] TestMissileCraftIds = { 20001, 20004, 20004, 20004 };        // 纸片×1 + 铁皮×3

    // 1. 航母包裹（99020）正式制造配方
    private static readonly int[] FormalCarrierCraftIds =
    {
        9009, 9009,                                                       // 核心芯片 ×2
        20378, 20378, 20378, 20378, 20378, 20378,                         // 碳纤维板 ×6
        20373, 20373, 20373, 20373, 20373, 20373, 20373, 20373,           // 不锈钢板 ×8
        20371, 20371, 20371, 20371, 20371, 20371, 20371, 20371,           // 集成电路 ×8
        20381, 20381, 20381, 20381,                                       // 重型电机 ×4
        20372, 20372, 20372, 20372, 20372, 20372,                         // 电线 ×6
    };

    // 2. 专用弹药正式制造配方
    private static readonly int[] FormalExplosiveCraftIds = { 20004, 20004, 20004, 26134, 26134 };         // 铁皮×3 + 土制炸药×2
    private static readonly int[] FormalIncendiaryCraftIds = { 20004, 20004, 15504, 15504, 26134 };        // 铁皮×2 + 普通酒精×2 + 土制炸药×1
    private static readonly int[] FormalMissileCraftIds = { 20360, 26140, 26140, 20371, 20372 };           // 精致铁皮×1 + 强效土制炸药×2 + 集成电路×1 + 电线×1

    // 3. 航母本体升阶正式材料（索引对应目标等级 2..5 -> 0..3）
    private static readonly CostItem[][] FormalCarrierUpgradeCosts =
    {
        new[] { new CostItem(20373, 4), new CostItem(20371, 3), new CostItem(20372, 4), new CostItem(20381, 1) },
        new[] { new CostItem(20373, 6), new CostItem(20378, 4), new CostItem(20371, 5), new CostItem(20381, 2), new CostItem(26140, 4) },
        new[] { new CostItem(20373, 8), new CostItem(20378, 6), new CostItem(20371, 6), new CostItem(20381, 3), new CostItem(9009, 1), new CostItem(26140, 6) },
        new[] { new CostItem(20373, 10), new CostItem(20378, 8), new CostItem(20371, 8), new CostItem(20381, 4), new CostItem(9009, 2), new CostItem(26140, 8) },
    };

    // 4. 五大科技研发正式材料（[techIdx][targetLv - 1]）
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
            new[] { new CostItem(20382, 1), new CostItem(20371, 2), new CostItem(20360, 4) },
            new[] { new CostItem(20382, 2), new CostItem(20371, 3), new CostItem(26140, 3) },
            new[] { new CostItem(20382, 2), new CostItem(20371, 5), new CostItem(26140, 5), new CostItem(9009, 1) },
            new[] { new CostItem(20382, 3), new CostItem(20371, 6), new CostItem(26140, 6), new CostItem(9009, 1) },
            new[] { new CostItem(20382, 4), new CostItem(20371, 8), new CostItem(26140, 8), new CostItem(9009, 2) },
        },
        // Storage：库存改造
        new[]
        {
            new[] { new CostItem(20004, 8), new CostItem(20360, 3) },
            new[] { new CostItem(20360, 5), new CostItem(20373, 3) },
            new[] { new CostItem(20373, 5), new CostItem(20311, 4) },
            new[] { new CostItem(20373, 7), new CostItem(20378, 4), new CostItem(20381, 1) },
            new[] { new CostItem(20373, 10), new CostItem(20378, 6), new CostItem(20381, 2) },
        },
        // AutoRepair：自动维修
        new[]
        {
            new[] { new CostItem(20302, 2), new CostItem(20371, 2), new CostItem(20372, 4) },
            new[] { new CostItem(20302, 3), new CostItem(20371, 3), new CostItem(20381, 1) },
            new[] { new CostItem(20302, 4), new CostItem(20371, 4), new CostItem(20381, 2), new CostItem(20373, 4) },
            new[] { new CostItem(20302, 6), new CostItem(20371, 5), new CostItem(20381, 2), new CostItem(9009, 1) },
            new[] { new CostItem(20302, 8), new CostItem(20371, 6), new CostItem(20381, 3), new CostItem(9009, 1) },
        },
        // Energy：能耗优化
        new[]
        {
            new[] { new CostItem(20372, 6), new CostItem(20371, 2) },
            new[] { new CostItem(20372, 8), new CostItem(20371, 3), new CostItem(20380, 1) },
            new[] { new CostItem(20372, 10), new CostItem(20371, 4), new CostItem(20380, 1), new CostItem(20378, 3) },
            new[] { new CostItem(20371, 6), new CostItem(20380, 2), new CostItem(20378, 4), new CostItem(9009, 1) },
            new[] { new CostItem(20371, 8), new CostItem(20380, 2), new CostItem(20378, 6), new CostItem(9009, 2) },
        },
    };

    // 5. 单架无人机三弹种升级正式材料（[ammoType][targetLv - 2]）
    private static readonly CostItem[][][] FormalAmmoUpgradeCosts =
    {
        // Normal：普通子弹（26133 按整盒计，1 盒 = 100 发）
        new[]
        {
            new[] { new CostItem(20360, 2), new CostItem(26133, 1) },
            new[] { new CostItem(20360, 3), new CostItem(20382, 1), new CostItem(26133, 1) },
            new[] { new CostItem(20373, 2), new CostItem(20382, 1), new CostItem(26133, 2) },
            new[] { new CostItem(20373, 3), new CostItem(20382, 2), new CostItem(20371, 2) },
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
            new[] { new CostItem(20372, 2), new CostItem(20386, 1) },
            new[] { new CostItem(20372, 3), new CostItem(20386, 1), new CostItem(20360, 2) },
            new[] { new CostItem(20372, 4), new CostItem(20386, 2), new CostItem(20371, 1) },
            new[] { new CostItem(20372, 5), new CostItem(20386, 2), new CostItem(20371, 2), new CostItem(20378, 2) },
        },
    };

    private static readonly Dictionary<int, string> FallbackItemNames = new()
    {
        [9009] = "核心芯片",
        [15504] = "普通酒精",
        [20001] = "纸片",
        [20004] = "铁皮",
        [20302] = "维修零件",
        [20311] = "强化加固件",
        [20312] = "钢化玻璃",
        [20360] = "精致铁皮",
        [20371] = "集成电路",
        [20372] = "电线",
        [20373] = "不锈钢板",
        [20378] = "碳纤维板",
        [20380] = "高压变压器",
        [20381] = "重型电机",
        [20382] = "枪机组件",
        [20386] = "自动点火器",
        [26133] = "子弹",
        [26134] = "土制炸药",
        [26140] = "强效土制炸药",
        [99022] = "爆炸弹",
        [99023] = "燃烧弹",
        [99024] = "巡航导弹",
    };

    private static bool UseFormal(bool? forceFormal) =>
        forceFormal.HasValue ? forceFormal.Value : !TestCheapMaterials;

    internal static int[] GetCarrierCraftMaterials(bool? forceFormal = null) =>
        UseFormal(forceFormal) ? FormalCarrierCraftIds : TestCarrierCraftIds;

    internal static int[] GetAmmoCraftMaterials(int ammoItemId, bool? forceFormal = null)
    {
        if (!UseFormal(forceFormal))
        {
            return ammoItemId switch
            {
                99022 => TestExplosiveCraftIds,
                99023 => TestIncendiaryCraftIds,
                99024 => TestMissileCraftIds,
                _ => TestExplosiveCraftIds
            };
        }
        return ammoItemId switch
        {
            99022 => FormalExplosiveCraftIds,
            99023 => FormalIncendiaryCraftIds,
            99024 => FormalMissileCraftIds,
            _ => FormalExplosiveCraftIds
        };
    }

    internal static CostItem[] GetCarrierUpgradeCost(int targetLevel, bool? forceFormal = null)
    {
        if (targetLevel < 2 || targetLevel > CarrierRules.MaxCarrierLevel) return Array.Empty<CostItem>();
        return UseFormal(forceFormal) ? FormalCarrierUpgradeCosts[targetLevel - 2] : TestOneIron;
    }

    internal static CostItem[] GetTechUpgradeCost(CarrierTechType tech, int targetLevel, bool? forceFormal = null)
    {
        if (targetLevel < 1 || targetLevel > CarrierRules.MaxTechLevel) return Array.Empty<CostItem>();
        var idx = Math.Clamp((int)tech, 0, CarrierRules.TechTypeCount - 1);
        return UseFormal(forceFormal) ? FormalTechUpgradeCosts[idx][targetLevel - 1] : TestOneIron;
    }

    internal static CostItem[] GetAmmoUpgradeCost(AmmoType type, int targetLevel, bool? forceFormal = null)
    {
        if (targetLevel < 2 || targetLevel > CarrierRules.MaxAmmoLevel) return Array.Empty<CostItem>();
        var idx = Math.Clamp((int)type, 0, CarrierRules.AmmoBranchCount - 1);
        return UseFormal(forceFormal) ? FormalAmmoUpgradeCosts[idx][targetLevel - 2] : TestOneIron;
    }

    internal static string FallbackItemName(int itemId) =>
        FallbackItemNames.TryGetValue(itemId, out var name) ? name : $"物品{itemId}";
}
