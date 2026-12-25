using System;
using System.Collections.Generic;

namespace SurvivalLog.AircraftCarrier;

internal enum AmmoType
{
    Normal = 0,
    Explosive = 1,
    Incendiary = 2
}

internal readonly struct CostItem
{
    internal CostItem(int itemId, int count)
    {
        ItemId = itemId;
        Count = count;
    }

    internal readonly int ItemId;
    internal readonly int Count;
}

internal sealed class CarrierTierSpec
{
    internal int Level { get; init; }
    internal int MaxHp { get; init; }
    internal int ActivePads { get; init; }
    internal int VlsSalvoCount { get; init; }
    internal int VlsDamage { get; init; }
    internal float VlsRange { get; init; }
    internal float VlsRadius { get; init; }
    internal float VlsCooldown { get; init; }
    internal CostItem[] UpgradeCost { get; init; } = Array.Empty<CostItem>();
}

internal sealed class AmmoLevelSpec
{
    internal int Level { get; init; }
    internal int Damage { get; init; }
    internal float BurnDps { get; init; }
    internal float BurnSeconds { get; init; }
    internal float Radius { get; init; }
    internal float FireInterval { get; init; }
    internal int MaxAmmo { get; init; }
    internal float ReloadSeconds { get; init; }
    internal CostItem[] UpgradeCost { get; init; } = Array.Empty<CostItem>();
}

/// <summary>航母升阶（Lv1~3，9×3 八机位）与无人机三弹种分支（Lv1~5）的纯托管数值与升级材料定义。</summary>
internal static class CarrierRules
{
    internal const int MaxCarrierLevel = 3;
    internal const int MaxDronePads = 8;
    internal const int MaxAmmoLevel = 5;
    internal const int AmmoBranchCount = 3;

    private static readonly CarrierTierSpec[] Tiers =
    {
        new()
        {
            Level = 1,
            MaxHp = 600,
            ActivePads = 4,
            VlsSalvoCount = 0,
            VlsDamage = 0,
            VlsRange = 0f,
            VlsRadius = 0f,
            VlsCooldown = 999f,
            UpgradeCost = Array.Empty<CostItem>()
        },
        new()
        {
            Level = 2,
            MaxHp = 1100,
            ActivePads = 6,
            VlsSalvoCount = 2,
            VlsDamage = 145,
            VlsRange = 19f,
            VlsRadius = 2.5f,
            VlsCooldown = 6.2f,
            UpgradeCost = new[]
            {
                new CostItem(20373, 6), // 不锈钢板
                new CostItem(20371, 6), // 集成电路
                new CostItem(20381, 2), // 重型电机
                new CostItem(26140, 4), // 强效土制炸药
            }
        },
        new()
        {
            Level = 3,
            MaxHp = 1800,
            ActivePads = 8,
            VlsSalvoCount = 4,
            VlsDamage = 185,
            VlsRange = 25f,
            VlsRadius = 2.9f,
            VlsCooldown = 5.2f,
            UpgradeCost = new[]
            {
                new CostItem(9009, 2),  // 核心芯片
                new CostItem(20378, 6), // 碳纤维板
                new CostItem(20371, 8), // 集成电路
                new CostItem(26140, 6), // 强效土制炸药
            }
        }
    };

    private static readonly AmmoLevelSpec[] NormalSpecs =
    {
        new() { Level = 1, Damage = 14, FireInterval = 0.35f, MaxAmmo = 24, ReloadSeconds = 2.6f },
        new() { Level = 2, Damage = 20, FireInterval = 0.31f, MaxAmmo = 30, ReloadSeconds = 2.3f, UpgradeCost = new[] { new CostItem(26133, 10), new CostItem(20360, 2) } },
        new() { Level = 3, Damage = 26, FireInterval = 0.27f, MaxAmmo = 36, ReloadSeconds = 2.0f, UpgradeCost = new[] { new CostItem(26133, 16), new CostItem(20360, 3), new CostItem(20382, 1) } },
        new() { Level = 4, Damage = 32, FireInterval = 0.23f, MaxAmmo = 42, ReloadSeconds = 1.7f, UpgradeCost = new[] { new CostItem(26133, 22), new CostItem(20360, 4), new CostItem(20382, 1) } },
        new() { Level = 5, Damage = 38, FireInterval = 0.20f, MaxAmmo = 48, ReloadSeconds = 1.4f, UpgradeCost = new[] { new CostItem(26133, 30), new CostItem(20360, 5), new CostItem(20382, 2) } },
    };

    private static readonly AmmoLevelSpec[] ExplosiveSpecs =
    {
        new() { Level = 1, Damage = 28, Radius = 1.8f, FireInterval = 1.15f, MaxAmmo = 8, ReloadSeconds = 3.4f },
        new() { Level = 2, Damage = 39, Radius = 2.0f, FireInterval = 1.05f, MaxAmmo = 10, ReloadSeconds = 3.0f, UpgradeCost = new[] { new CostItem(26134, 2), new CostItem(20373, 2) } },
        new() { Level = 3, Damage = 51, Radius = 2.2f, FireInterval = 0.95f, MaxAmmo = 12, ReloadSeconds = 2.7f, UpgradeCost = new[] { new CostItem(26134, 3), new CostItem(20373, 3) } },
        new() { Level = 4, Damage = 63, Radius = 2.5f, FireInterval = 0.85f, MaxAmmo = 14, ReloadSeconds = 2.3f, UpgradeCost = new[] { new CostItem(26140, 2), new CostItem(20373, 4) } },
        new() { Level = 5, Damage = 76, Radius = 2.8f, FireInterval = 0.75f, MaxAmmo = 16, ReloadSeconds = 2.0f, UpgradeCost = new[] { new CostItem(26140, 4), new CostItem(20373, 5) } },
    };

    private static readonly AmmoLevelSpec[] IncendiarySpecs =
    {
        new() { Level = 1, Damage = 16, BurnDps = 12f, BurnSeconds = 4.0f, Radius = 1.8f, FireInterval = 1.05f, MaxAmmo = 10, ReloadSeconds = 3.2f },
        new() { Level = 2, Damage = 22, BurnDps = 18f, BurnSeconds = 4.0f, Radius = 2.0f, FireInterval = 0.95f, MaxAmmo = 12, ReloadSeconds = 2.8f, UpgradeCost = new[] { new CostItem(20386, 1), new CostItem(20372, 2) } },
        new() { Level = 3, Damage = 28, BurnDps = 24f, BurnSeconds = 4.0f, Radius = 2.2f, FireInterval = 0.85f, MaxAmmo = 15, ReloadSeconds = 2.5f, UpgradeCost = new[] { new CostItem(20386, 1), new CostItem(20372, 3), new CostItem(20371, 1) } },
        new() { Level = 4, Damage = 34, BurnDps = 30f, BurnSeconds = 4.0f, Radius = 2.4f, FireInterval = 0.75f, MaxAmmo = 17, ReloadSeconds = 2.1f, UpgradeCost = new[] { new CostItem(20386, 2), new CostItem(20372, 4), new CostItem(20371, 2) } },
        new() { Level = 5, Damage = 40, BurnDps = 36f, BurnSeconds = 4.0f, Radius = 2.6f, FireInterval = 0.65f, MaxAmmo = 20, ReloadSeconds = 1.8f, UpgradeCost = new[] { new CostItem(20386, 3), new CostItem(20372, 5), new CostItem(20371, 3) } },
    };

    private static readonly Dictionary<int, string> FallbackItemNames = new()
    {
        [9009] = "核心芯片",
        [20312] = "钢化玻璃",
        [20360] = "精致铁皮",
        [20371] = "集成电路",
        [20372] = "电线",
        [20373] = "不锈钢板",
        [20378] = "碳纤维板",
        [20381] = "重型电机",
        [20382] = "枪机组件",
        [20386] = "自动点火器",
        [26133] = "子弹",
        [26134] = "土制炸药",
        [26140] = "强效土制炸药",
    };

    internal static int ClampCarrierLevel(int lv) => Math.Clamp(lv, 1, MaxCarrierLevel);
    internal static int ClampAmmoLevel(int lv) => Math.Clamp(lv, 1, MaxAmmoLevel);

    internal static CarrierTierSpec GetTier(int level) => Tiers[ClampCarrierLevel(level) - 1];

    internal static CarrierTierSpec GetNextTier(int currentLevel)
    {
        var lv = ClampCarrierLevel(currentLevel);
        return lv >= MaxCarrierLevel ? null : Tiers[lv];
    }

    internal static AmmoLevelSpec GetAmmoSpec(AmmoType type, int level)
    {
        var idx = ClampAmmoLevel(level) - 1;
        return type switch
        {
            AmmoType.Explosive => ExplosiveSpecs[idx],
            AmmoType.Incendiary => IncendiarySpecs[idx],
            _ => NormalSpecs[idx]
        };
    }

    internal static AmmoLevelSpec GetNextAmmoSpec(AmmoType type, int currentLevel)
    {
        var lv = ClampAmmoLevel(currentLevel);
        if (lv >= MaxAmmoLevel) return null;
        return GetAmmoSpec(type, lv + 1);
    }

    internal static string AmmoName(AmmoType type) => type switch
    {
        AmmoType.Explosive => "爆炸弹",
        AmmoType.Incendiary => "燃烧弹",
        _ => "普通子弹"
    };

    internal static string FallbackItemName(int itemId) =>
        FallbackItemNames.TryGetValue(itemId, out var name) ? name : $"物品{itemId}";

    internal static Dictionary<int, int> ToCostDict(CostItem[] items)
    {
        var d = new Dictionary<int, int>();
        if (items == null) return d;
        foreach (var it in items)
        {
            if (it.Count <= 0) continue;
            d.TryGetValue(it.ItemId, out var cur);
            d[it.ItemId] = cur + it.Count;
        }
        return d;
    }
}
