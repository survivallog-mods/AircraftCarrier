using System;
using System.Collections.Generic;

namespace SurvivalLog.AircraftCarrier;

internal enum AmmoType
{
    Normal = 0,
    Explosive = 1,
    Incendiary = 2
}

internal enum ArmorySlot
{
    Normal = 0,
    Explosive = 1,
    Incendiary = 2,
    Missile = 3
}

internal enum CarrierTechType
{
    Armor = 0,
    Firepower = 1,
    Storage = 2,
    AutoRepair = 3,
    Energy = 4
}

internal enum CarrierPowerMode
{
    Idle = 0,
    Support = 1,
    Combat = 2
}

internal sealed class ArmorySpec
{
    internal ArmorySlot Slot { get; init; }
    internal int ItemId { get; init; }
    internal string Name { get; init; }
    internal int PerPack { get; init; }
    internal int Capacity { get; init; }
    internal string Unit { get; init; }
    internal string PackUnit { get; init; }
    internal string WebIcon { get; init; }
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
    internal CostItem[] UpgradeCost => CarrierMaterialsCatalog.GetCarrierUpgradeCost(Level);
}

internal sealed class AmmoLevelSpec
{
    internal AmmoType Branch { get; init; }
    internal int Level { get; init; }
    internal int Damage { get; init; }
    internal float BurnDps { get; init; }
    internal float BurnSeconds { get; init; }
    internal float Radius { get; init; }
    internal float FireInterval { get; init; }
    internal int MaxAmmo { get; init; }
    internal float ReloadSeconds { get; init; }
    internal CostItem[] UpgradeCost => CarrierMaterialsCatalog.GetAmmoUpgradeCost(Branch, Level);
}

/// <summary>航母 5 阶主体、五大科技研发、无人机三弹种重平衡与功耗/维修纯托管公式内核。</summary>
internal static class CarrierRules
{
    internal const int MaxCarrierLevel = 5;
    internal const int MaxDronePads = 8;
    internal const int MaxAmmoLevel = 5;
    internal const int AmmoBranchCount = 3;
    internal const int ArmorySlotCount = 4;
    internal const int TechTypeCount = 5;
    internal const int MaxTechLevel = 5;

    internal const int StandbyBasePowerCost = 70;
    internal const int StandbyPowerPerLevel = 10;
    internal const int PowerPerReloadingDrone = 20;
    internal const int PowerPerCombatDrone = 35;
    internal const int PowerVlsLoading = 15;
    internal const int PowerAutoRepairing = 25;
    internal const int BasePowerCost = StandbyBasePowerCost;
    internal const float BaseDetectionRange = 10f;
    internal const float BaseDroneEngageRange = 6.0f;
    internal const float DroneAirborneBonusRange = 6f;
    internal const float DroneAirborneLoiterSeconds = 3.5f;

    internal const int RepairPartItemId = 20302;
    internal const int RepairPartUnitsPerPack = 15;
    internal const int BaseRepairCapacity = 150;
    internal const float ManualRepairHpPerUnit = 100f;
    internal const string RepairPartWebIcon = "../../Res/Material/UI_Item_Icon_Mat_weixiulingjian.png";

    private static readonly int[] ArmorHpBonusTable = { 0, 2000, 4000, 7000, 10000, 15000 };
    private static readonly float[] ArmorDmgReduceTable = { 0f, 0.10f, 0.20f, 0.30f, 0.40f, 0.50f };

    private static readonly float[] FireDamageMulTable = { 1.00f, 1.08f, 1.16f, 1.24f, 1.32f, 1.40f };
    private static readonly float[] FireDroneAmmoMulTable = { 1.00f, 1.20f, 1.40f, 1.60f, 1.80f, 2.00f };
    private static readonly int[] FireVlsExtraTubeTable = { 0, 1, 1, 2, 2, 4 };
    private static readonly float[] FireReloadSpeedBonusTable = { 0f, 0.10f, 0.20f, 0.30f, 0.40f, 0.50f };
    private static readonly float[] FireRangeMulTable = { 1.00f, 1.12f, 1.24f, 1.36f, 1.48f, 1.60f };

    private static readonly float[] StorageCapMulTable = { 1.0f, 1.5f, 2.2f, 3.2f, 4.5f, 6.0f };

    private static readonly float[] AutoRepairHpPerSecTable = { 0f, 15f, 30f, 50f, 80f, 120f };
    private static readonly float[] AutoRepairHpPerUnitTable = { 0f, 80f, 100f, 125f, 154f, 200f };
    private static readonly int[] AutoRepairCostRatioPctTable = { 0, 125, 100, 80, 65, 50 };

    private static readonly float[] EnergySaveRatioTable = { 0f, 0.12f, 0.24f, 0.36f, 0.48f, 0.60f };

    private static readonly ArmorySpec[] ArmorySpecs =
    {
        new() { Slot = ArmorySlot.Normal,     ItemId = 26133, Name = "子弹",     PerPack = 100, Capacity = 2000, Unit = "发", PackUnit = "盒", WebIcon = "../../Res/Material/UI_Item_Icon_Mat_zidan.png" },
        new() { Slot = ArmorySlot.Explosive,  ItemId = 99022, Name = "爆炸弹",   PerPack = 20,  Capacity = 400,  Unit = "发", PackUnit = "盒", WebIcon = "../../Res/Icon/ac_ammo_explosive.png" },
        new() { Slot = ArmorySlot.Incendiary, ItemId = 99023, Name = "燃烧弹",   PerPack = 15,  Capacity = 300,  Unit = "发", PackUnit = "盒", WebIcon = "../../Res/Icon/ac_ammo_incendiary.png" },
        new() { Slot = ArmorySlot.Missile,    ItemId = 99024, Name = "巡航导弹", PerPack = 1,   Capacity = 20,   Unit = "枚", PackUnit = "枚", WebIcon = "../../Res/Icon/ac_ammo_missile.png" },
    };

    private static readonly CarrierTierSpec[] Tiers =
    {
        new() { Level = 1, MaxHp = 1000, ActivePads = 1, VlsCooldown = 999f },
        new() { Level = 2, MaxHp = 2000, ActivePads = 2, VlsCooldown = 999f },
        new() { Level = 3, MaxHp = 3000, ActivePads = 4, VlsSalvoCount = 1, VlsMaxStock = 2, VlsRechargeGameSec = 3600, VlsFireIntervalGameSec = 1800, VlsDamage = 220, VlsRange = 16f, VlsRadius = 3.2f, VlsCooldown = 20f },
        new() { Level = 4, MaxHp = 4000, ActivePads = 6, VlsSalvoCount = 1, VlsMaxStock = 3, VlsRechargeGameSec = 3000, VlsFireIntervalGameSec = 1500, VlsDamage = 300, VlsRange = 20f, VlsRadius = 3.8f, VlsCooldown = 18f },
        new() { Level = 5, MaxHp = 5000, ActivePads = 8, VlsSalvoCount = 1, VlsMaxStock = 4, VlsRechargeGameSec = 2400, VlsFireIntervalGameSec = 1200, VlsDamage = 400, VlsRange = 24f, VlsRadius = 4.5f, VlsCooldown = 15f },
    };

    private static readonly AmmoLevelSpec[] NormalSpecs =
    {
        new() { Branch = AmmoType.Normal, Level = 1, Damage = 12, FireInterval = 0.75f, MaxAmmo = 50,  ReloadSeconds = 8.0f },
        new() { Branch = AmmoType.Normal, Level = 2, Damage = 16, FireInterval = 0.68f, MaxAmmo = 70,  ReloadSeconds = 7.4f },
        new() { Branch = AmmoType.Normal, Level = 3, Damage = 21, FireInterval = 0.61f, MaxAmmo = 90,  ReloadSeconds = 6.8f },
        new() { Branch = AmmoType.Normal, Level = 4, Damage = 27, FireInterval = 0.55f, MaxAmmo = 120, ReloadSeconds = 6.2f },
        new() { Branch = AmmoType.Normal, Level = 5, Damage = 34, FireInterval = 0.48f, MaxAmmo = 150, ReloadSeconds = 5.5f },
    };

    private static readonly AmmoLevelSpec[] ExplosiveSpecs =
    {
        new() { Branch = AmmoType.Explosive, Level = 1, Damage = 26, Radius = 1.6f, FireInterval = 2.20f, MaxAmmo = 6,  ReloadSeconds = 8.5f },
        new() { Branch = AmmoType.Explosive, Level = 2, Damage = 36, Radius = 1.8f, FireInterval = 2.05f, MaxAmmo = 8,  ReloadSeconds = 7.8f },
        new() { Branch = AmmoType.Explosive, Level = 3, Damage = 48, Radius = 2.0f, FireInterval = 1.90f, MaxAmmo = 10, ReloadSeconds = 7.1f },
        new() { Branch = AmmoType.Explosive, Level = 4, Damage = 62, Radius = 2.2f, FireInterval = 1.75f, MaxAmmo = 12, ReloadSeconds = 6.4f },
        new() { Branch = AmmoType.Explosive, Level = 5, Damage = 78, Radius = 2.5f, FireInterval = 1.60f, MaxAmmo = 15, ReloadSeconds = 5.6f },
    };

    private static readonly AmmoLevelSpec[] IncendiarySpecs =
    {
        new() { Branch = AmmoType.Incendiary, Level = 1, Damage = 14, BurnDps = 10f, BurnSeconds = 4.0f, Radius = 1.6f, FireInterval = 2.60f, MaxAmmo = 5,  ReloadSeconds = 8.0f },
        new() { Branch = AmmoType.Incendiary, Level = 2, Damage = 20, BurnDps = 14f, BurnSeconds = 4.0f, Radius = 1.8f, FireInterval = 2.40f, MaxAmmo = 6,  ReloadSeconds = 7.3f },
        new() { Branch = AmmoType.Incendiary, Level = 3, Damage = 27, BurnDps = 19f, BurnSeconds = 4.5f, Radius = 2.0f, FireInterval = 2.20f, MaxAmmo = 8,  ReloadSeconds = 6.6f },
        new() { Branch = AmmoType.Incendiary, Level = 4, Damage = 35, BurnDps = 25f, BurnSeconds = 4.5f, Radius = 2.2f, FireInterval = 2.00f, MaxAmmo = 10, ReloadSeconds = 5.9f },
        new() { Branch = AmmoType.Incendiary, Level = 5, Damage = 45, BurnDps = 32f, BurnSeconds = 5.0f, Radius = 2.5f, FireInterval = 1.80f, MaxAmmo = 12, ReloadSeconds = 5.2f },
    };

    internal static int ClampCarrierLevel(int lv) => Math.Clamp(lv, 1, MaxCarrierLevel);
    internal static int ClampAmmoLevel(int lv) => Math.Clamp(lv, 1, MaxAmmoLevel);
    internal static int ClampTechLevel(int lv) => Math.Clamp(lv, 0, MaxTechLevel);

    internal static ArmorySpec GetArmorySpec(ArmorySlot slot) =>
        ArmorySpecs[Math.Clamp((int)slot, 0, ArmorySlotCount - 1)];

    internal static ArmorySlot ToArmorySlot(AmmoType ammo) => ammo switch
    {
        AmmoType.Explosive => ArmorySlot.Explosive,
        AmmoType.Incendiary => ArmorySlot.Incendiary,
        _ => ArmorySlot.Normal
    };

    internal static CarrierTierSpec GetTier(int level) => Tiers[ClampCarrierLevel(level) - 1];

    internal static CarrierTierSpec GetNextTier(int currentLevel)
    {
        var lv = ClampCarrierLevel(currentLevel);
        return lv >= MaxCarrierLevel ? null : Tiers[lv];
    }

    internal static int RequiredLevelForPad(int padIndex) => padIndex switch
    {
        <= 0 => 1,
        1 => 2,
        2 or 3 => 3,
        4 or 5 => 4,
        _ => 5
    };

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
        return lv >= MaxAmmoLevel ? null : GetAmmoSpec(type, lv + 1);
    }

    // === 护甲增强 ===
    internal static int GetArmorHpBonus(int armorTechLv) => ArmorHpBonusTable[ClampTechLevel(armorTechLv)];
    internal static int ComputeMaxHp(int carrierLv, int armorTechLv) => GetTier(carrierLv).MaxHp + GetArmorHpBonus(armorTechLv);
    internal static float GetArmorDamageReduction(int armorTechLv) => ArmorDmgReduceTable[ClampTechLevel(armorTechLv)];

    /// <summary>确定性小数累加减伤：避免原版 1~4 点低额啃咬被四舍五入抹平减伤收益。</summary>
    internal static int ApplyArmorMitigation(int incomingDamage, float reduceRatio, ref float carry)
    {
        if (incomingDamage <= 0 || reduceRatio <= 0f) return incomingDamage;
        var eff = incomingDamage * (1f - Math.Clamp(reduceRatio, 0f, 0.9f)) + carry;
        var dealt = (int)Math.Floor(eff + 1e-4f);
        carry = Math.Max(0f, eff - dealt);
        return dealt;
    }

    // === 火力研发 ===
    internal static float GetFireDamageMul(int fireLv) => FireDamageMulTable[ClampTechLevel(fireLv)];
    internal static float GetFireDroneAmmoMul(int fireLv) => FireDroneAmmoMulTable[ClampTechLevel(fireLv)];
    internal static float GetFireReloadSpeedBonus(int fireLv) => FireReloadSpeedBonusTable[ClampTechLevel(fireLv)];
    internal static float GetFireRangeMul(int fireLv) => FireRangeMulTable[ClampTechLevel(fireLv)];

    internal static int ComputeDroneDamage(int baseDamage, int fireLv) =>
        Math.Max(1, (int)Math.Round(baseDamage * GetFireDamageMul(fireLv), MidpointRounding.AwayFromZero));

    internal static float ComputeDroneBurnDps(float baseBurnDps, int fireLv) =>
        baseBurnDps <= 0f ? 0f : (float)Math.Round(baseBurnDps * GetFireDamageMul(fireLv), 1, MidpointRounding.AwayFromZero);

    internal static int ComputeDroneMaxAmmo(int baseMaxAmmo, int fireLv) =>
        Math.Max(1, (int)Math.Round(baseMaxAmmo * GetFireDroneAmmoMul(fireLv), MidpointRounding.AwayFromZero));

    internal static float ComputeDroneReloadSeconds(float baseReloadSec, int fireLv) =>
        Math.Max(0.8f, (float)Math.Round(baseReloadSec / (1f + GetFireReloadSpeedBonus(fireLv)), 2, MidpointRounding.AwayFromZero));

    internal static float ComputeDetectionRange(float baseRange, int fireLv) =>
        (float)Math.Round(baseRange * GetFireRangeMul(fireLv), 2, MidpointRounding.AwayFromZero);

    internal static float ComputeDroneEngageRange(int fireLv) =>
        (float)Math.Round(BaseDroneEngageRange * GetFireRangeMul(fireLv), 2, MidpointRounding.AwayFromZero);

    internal static float ComputeAirborneSearchRange(float detRange) =>
        Math.Max(detRange, BaseDetectionRange) + DroneAirborneBonusRange;

    internal static int ComputeDroneScrambleMinAmmo(int maxAmmo) =>
        maxAmmo <= 0 ? 0 : Math.Max(1, (maxAmmo * 33 + 99) / 100);

    internal static int ComputeVlsMaxStock(int carrierLv, int fireLv)
    {
        var tier = GetTier(carrierLv);
        if (tier.VlsSalvoCount <= 0 || tier.VlsMaxStock <= 0) return 0;
        return tier.VlsMaxStock + FireVlsExtraTubeTable[ClampTechLevel(fireLv)];
    }

    internal static int ComputeVlsDamage(int carrierLv, int fireLv)
    {
        var tier = GetTier(carrierLv);
        return tier.VlsDamage <= 0 ? 0 : (int)Math.Round(tier.VlsDamage * GetFireDamageMul(fireLv), MidpointRounding.AwayFromZero);
    }

    internal static float ComputeVlsRange(int carrierLv, int fireLv)
    {
        var tier = GetTier(carrierLv);
        return tier.VlsRange <= 0f ? 0f : (float)Math.Round(tier.VlsRange * GetFireRangeMul(fireLv), 1, MidpointRounding.AwayFromZero);
    }

    internal static int ComputeVlsRechargeGameSec(int carrierLv, int fireLv)
    {
        var tier = GetTier(carrierLv);
        if (tier.VlsRechargeGameSec <= 0) return 0;
        return Math.Max(300, (int)Math.Round(tier.VlsRechargeGameSec / (1f + GetFireReloadSpeedBonus(fireLv)), MidpointRounding.AwayFromZero));
    }

    // === 库存改造 ===
    internal static float GetStorageCapMul(int storageLv) => StorageCapMulTable[ClampTechLevel(storageLv)];

    internal static int ComputeArmoryCapacity(ArmorySlot slot, int storageLv)
    {
        var spec = GetArmorySpec(slot);
        var raw = (int)Math.Round(spec.Capacity * GetStorageCapMul(storageLv), MidpointRounding.AwayFromZero);
        return spec.PerPack > 1 ? Math.Max(spec.PerPack, (raw / spec.PerPack) * spec.PerPack) : Math.Max(1, raw);
    }

    internal static int ComputeRepairCapacity(int storageLv)
    {
        var raw = (int)Math.Round(BaseRepairCapacity * GetStorageCapMul(storageLv), MidpointRounding.AwayFromZero);
        return Math.Max(RepairPartUnitsPerPack, (raw / RepairPartUnitsPerPack) * RepairPartUnitsPerPack);
    }

    // === 自动维修 ===
    internal static float GetAutoRepairHpPerSec(int repairLv) => AutoRepairHpPerSecTable[ClampTechLevel(repairLv)];
    internal static float GetAutoRepairHpPerUnit(int repairLv) => AutoRepairHpPerUnitTable[ClampTechLevel(repairLv)];
    internal static int GetAutoRepairCostRatioPct(int repairLv) => AutoRepairCostRatioPctTable[ClampTechLevel(repairLv)];

    // === 电力与能耗优化（动态分状态：闲时待机 / 后台补给 / 战时运行）===
    internal static float GetEnergySaveRatio(int energyLv) => EnergySaveRatioTable[ClampTechLevel(energyLv)];

    internal static int ComputeStandbyRawPowerCost(int carrierLv) =>
        StandbyBasePowerCost + (ClampCarrierLevel(carrierLv) - 1) * StandbyPowerPerLevel;

    internal static int ComputeDynamicRawPowerCost(int carrierLv, int combatDrones, int reloadingDrones, bool vlsLoading, bool autoRepairing) =>
        ComputeStandbyRawPowerCost(carrierLv)
        + Math.Max(0, combatDrones) * PowerPerCombatDrone
        + Math.Max(0, reloadingDrones) * PowerPerReloadingDrone
        + (vlsLoading ? PowerVlsLoading : 0)
        + (autoRepairing ? PowerAutoRepairing : 0);

    internal static int ComputeDynamicPowerCost(int carrierLv, int energyLv, int combatDrones, int reloadingDrones, bool vlsLoading, bool autoRepairing) =>
        Math.Max(1, (int)Math.Round(
            ComputeDynamicRawPowerCost(carrierLv, combatDrones, reloadingDrones, vlsLoading, autoRepairing)
            * (1f - GetEnergySaveRatio(energyLv)), MidpointRounding.AwayFromZero));

    internal static int ComputeStandbyPowerCost(int carrierLv, int energyLv) =>
        ComputeDynamicPowerCost(carrierLv, energyLv, 0, 0, false, false);

    internal static int ComputeRawPowerCost(int carrierLv)
    {
        var tier = GetTier(carrierLv);
        return ComputeDynamicRawPowerCost(carrierLv, tier.ActivePads, 0, tier.VlsSalvoCount > 0, false);
    }

    internal static int ComputePowerCost(int carrierLv, int energyLv) =>
        Math.Max(1, (int)Math.Round(ComputeRawPowerCost(carrierLv) * (1f - GetEnergySaveRatio(energyLv)), MidpointRounding.AwayFromZero));

    internal static CarrierPowerMode ResolvePowerMode(int combatDrones, int reloadingDrones, bool vlsLoading, bool autoRepairing)
    {
        if (combatDrones > 0) return CarrierPowerMode.Combat;
        if (reloadingDrones > 0 || vlsLoading || autoRepairing) return CarrierPowerMode.Support;
        return CarrierPowerMode.Idle;
    }

    internal static string PowerModeLabel(CarrierPowerMode mode) => mode switch
    {
        CarrierPowerMode.Combat => "战时运行",
        CarrierPowerMode.Support => "后台补给",
        _ => "闲时待机"
    };

    // === 通用存取与文案 ===
    internal static int ComputeDepositPacks(int stock, int cap, int perPack, int bagHave, int reqPacks)
    {
        if (perPack <= 0 || bagHave <= 0 || stock >= cap) return 0;
        var roomPacks = (cap - stock) / perPack;
        if (roomPacks <= 0) return 0;
        var want = reqPacks <= 0 ? roomPacks : Math.Min(reqPacks, roomPacks);
        return Math.Min(want, bagHave);
    }

    internal static int ComputeWithdrawPacks(int stock, int perPack, int reqPacks)
    {
        if (perPack <= 0 || stock < perPack) return 0;
        var availPacks = stock / perPack;
        var want = reqPacks <= 0 ? availPacks : Math.Min(reqPacks, availPacks);
        return Math.Max(0, want);
    }

    internal static string AmmoName(AmmoType type) => type switch
    {
        AmmoType.Explosive => "爆炸弹",
        AmmoType.Incendiary => "燃烧弹",
        _ => "普通子弹"
    };

    internal static string TechName(CarrierTechType tech) => tech switch
    {
        CarrierTechType.Armor => "护甲增强",
        CarrierTechType.Firepower => "火力研发",
        CarrierTechType.Storage => "库存改造",
        CarrierTechType.AutoRepair => "自动维修",
        CarrierTechType.Energy => "能耗优化",
        _ => "未知科技"
    };

    internal static string TechSummary(CarrierTechType tech, int level)
    {
        var lv = ClampTechLevel(level);
        return tech switch
        {
            CarrierTechType.Armor => lv == 0
                ? "未研发（耐久 +0 · 减伤 0%）"
                : $"耐久 +{GetArmorHpBonus(lv)} · 减伤 {Math.Round(GetArmorDamageReduction(lv) * 100)}%",
            CarrierTechType.Firepower => lv == 0
                ? "未研发（攻击/载弹/范围/装填无加成）"
                : $"伤+{Math.Round((GetFireDamageMul(lv) - 1f) * 100)}% · 机弹+{Math.Round((GetFireDroneAmmoMul(lv) - 1f) * 100)}% · 井+{FireVlsExtraTubeTable[lv]} · 装速+{Math.Round(GetFireReloadSpeedBonus(lv) * 100)}% · 程+{Math.Round((GetFireRangeMul(lv) - 1f) * 100)}%",
            CarrierTechType.Storage => lv == 0
                ? "未研发（全仓库容量 ×1.0）"
                : $"弹药库与维修仓容量 ×{GetStorageCapMul(lv):0.0}",
            CarrierTechType.AutoRepair => lv == 0
                ? "未解锁（需研发 Lv1 启用预存维修）"
                : $"{GetAutoRepairHpPerSec(lv):0} HP/s · 耗料 {GetAutoRepairCostRatioPct(lv)}%（{GetAutoRepairHpPerUnit(lv):0} HP/份）",
            CarrierTechType.Energy => lv == 0
                ? "未研发（电力消耗 100%）"
                : $"全舰电力消耗 -{Math.Round(GetEnergySaveRatio(lv) * 100)}%",
            _ => ""
        };
    }

    internal static string FallbackItemName(int itemId) => CarrierMaterialsCatalog.FallbackItemName(itemId);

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
