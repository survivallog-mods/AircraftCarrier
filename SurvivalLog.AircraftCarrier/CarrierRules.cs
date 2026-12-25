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
    internal int VlsMaxStock { get; init; }
    internal int VlsRechargeGameSec { get; init; }
    internal int VlsFireIntervalGameSec { get; init; }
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
            MaxHp = 6000,
            ActivePads = 4,
            VlsSalvoCount = 0,
            VlsMaxStock = 0,
            VlsRechargeGameSec = 0,
            VlsFireIntervalGameSec = 0,
            VlsDamage = 0,
            VlsRange = 0f,
            VlsRadius = 0f,
            VlsCooldown = 999f,
            UpgradeCost = Array.Empty<CostItem>()
        },
        new()
        {
            Level = 2,
            MaxHp = 11000,
            ActivePads = 6,
            VlsSalvoCount = 1,
            VlsMaxStock = 6,
            VlsRechargeGameSec = 7200,     // 游戏时间 2 小时（约 60 真实秒）恢复 1 枚
            VlsFireIntervalGameSec = 1800, // 游戏时间 30 分钟（约 15 真实秒，并受 12 秒真实冷却保底）
            VlsDamage = 480,
            VlsRange = 26f,
            VlsRadius = 4.5f,
            VlsCooldown = 20f,
            UpgradeCost = new[] { new CostItem(20004, 1) } // 临时测试：铁皮 ×1
        },
        new()
        {
            Level = 3,
            MaxHp = 18000,
            ActivePads = 8,
            VlsSalvoCount = 1,
            VlsMaxStock = 10,
            VlsRechargeGameSec = 5400,     // 游戏时间 1.5 小时（约 45 真实秒）恢复 1 枚
            VlsFireIntervalGameSec = 1800, // 游戏时间 30 分钟（约 15 真实秒，并受 12 秒真实冷却保底）
            VlsDamage = 720,
            VlsRange = 34f,
            VlsRadius = 5.4f,
            VlsCooldown = 16f,
            UpgradeCost = new[] { new CostItem(20004, 1) } // 临时测试：铁皮 ×1
        }
    };

    private static readonly AmmoLevelSpec[] NormalSpecs =
    {
        new() { Level = 1, Damage = 24, FireInterval = 0.60f, MaxAmmo = 60,  ReloadSeconds = 7.5f },
        new() { Level = 2, Damage = 34, FireInterval = 0.54f, MaxAmmo = 80,  ReloadSeconds = 6.8f, UpgradeCost = new[] { new CostItem(20004, 1) } }, // 临时测试：铁皮 ×1
        new() { Level = 3, Damage = 45, FireInterval = 0.48f, MaxAmmo = 100, ReloadSeconds = 6.1f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 4, Damage = 58, FireInterval = 0.42f, MaxAmmo = 120, ReloadSeconds = 5.4f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 5, Damage = 72, FireInterval = 0.36f, MaxAmmo = 150, ReloadSeconds = 4.6f, UpgradeCost = new[] { new CostItem(20004, 1) } },
    };

    private static readonly AmmoLevelSpec[] ExplosiveSpecs =
    {
        new() { Level = 1, Damage = 54,  Radius = 2.0f, FireInterval = 1.80f, MaxAmmo = 6,  ReloadSeconds = 7.0f },
        new() { Level = 2, Damage = 74,  Radius = 2.2f, FireInterval = 1.65f, MaxAmmo = 8,  ReloadSeconds = 6.2f, UpgradeCost = new[] { new CostItem(20004, 1) } }, // 临时测试：铁皮 ×1
        new() { Level = 3, Damage = 96,  Radius = 2.4f, FireInterval = 1.50f, MaxAmmo = 10, ReloadSeconds = 5.5f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 4, Damage = 120, Radius = 2.7f, FireInterval = 1.35f, MaxAmmo = 12, ReloadSeconds = 4.8f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 5, Damage = 148, Radius = 3.0f, FireInterval = 1.20f, MaxAmmo = 15, ReloadSeconds = 4.2f, UpgradeCost = new[] { new CostItem(20004, 1) } },
    };

    private static readonly AmmoLevelSpec[] IncendiarySpecs =
    {
        new() { Level = 1, Damage = 32, BurnDps = 22f, BurnSeconds = 4.5f, Radius = 2.0f, FireInterval = 2.20f, MaxAmmo = 4,  ReloadSeconds = 6.5f },
        new() { Level = 2, Damage = 44, BurnDps = 30f, BurnSeconds = 4.5f, Radius = 2.2f, FireInterval = 2.00f, MaxAmmo = 5,  ReloadSeconds = 5.8f, UpgradeCost = new[] { new CostItem(20004, 1) } }, // 临时测试：铁皮 ×1
        new() { Level = 3, Damage = 58, BurnDps = 38f, BurnSeconds = 5.0f, Radius = 2.4f, FireInterval = 1.80f, MaxAmmo = 6,  ReloadSeconds = 5.2f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 4, Damage = 74, BurnDps = 48f, BurnSeconds = 5.0f, Radius = 2.6f, FireInterval = 1.65f, MaxAmmo = 8,  ReloadSeconds = 4.6f, UpgradeCost = new[] { new CostItem(20004, 1) } },
        new() { Level = 5, Damage = 92, BurnDps = 60f, BurnSeconds = 5.5f, Radius = 2.8f, FireInterval = 1.50f, MaxAmmo = 10, ReloadSeconds = 4.0f, UpgradeCost = new[] { new CostItem(20004, 1) } },
    };

    private static readonly Dictionary<int, string> FallbackItemNames = new()
    {
        [9009] = "核心芯片",
        [20004] = "铁皮",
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
