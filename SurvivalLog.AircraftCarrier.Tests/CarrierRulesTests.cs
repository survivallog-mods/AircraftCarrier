using System;
using Xunit;

namespace SurvivalLog.AircraftCarrier.Tests;

public sealed class CarrierRulesTests
{
    [Fact]
    public void CarrierFiveTiers_MatchHpPadsVlsAndPower()
    {
        int[] expectedHp = { 1000, 2000, 3000, 4000, 5000 };
        int[] expectedPads = { 1, 2, 4, 6, 8 };
        int[] expectedStandbyPower = { 70, 80, 90, 100, 110 };
        int[] expectedCombatPower = { 105, 150, 245, 325, 405 };

        for (var lv = 1; lv <= CarrierRules.MaxCarrierLevel; lv++)
        {
            var t = CarrierRules.GetTier(lv);
            Assert.Equal(expectedHp[lv - 1], t.MaxHp);
            Assert.Equal(expectedPads[lv - 1], t.ActivePads);
            Assert.Equal(expectedStandbyPower[lv - 1], CarrierRules.ComputeStandbyRawPowerCost(lv));
            Assert.Equal(expectedCombatPower[lv - 1], CarrierRules.ComputeRawPowerCost(lv));
            if (lv >= 2) Assert.NotEmpty(t.UpgradeCost);
            if (lv < 3) Assert.Equal(0, t.VlsSalvoCount);
            else Assert.True(t.VlsSalvoCount > 0 && t.VlsMaxStock >= 2 && t.VlsDamage >= 220);
        }

        Assert.Null(CarrierRules.GetNextTier(5));
        Assert.Equal(1, CarrierRules.RequiredLevelForPad(0));
        Assert.Equal(2, CarrierRules.RequiredLevelForPad(1));
        Assert.Equal(3, CarrierRules.RequiredLevelForPad(2));
        Assert.Equal(3, CarrierRules.RequiredLevelForPad(3));
        Assert.Equal(4, CarrierRules.RequiredLevelForPad(4));
        Assert.Equal(4, CarrierRules.RequiredLevelForPad(5));
        Assert.Equal(5, CarrierRules.RequiredLevelForPad(6));
        Assert.Equal(5, CarrierRules.RequiredLevelForPad(7));
    }

    [Fact]
    public void ArmorTech_ScalesHpTo20000AndMitigatesLowIntegerDamage()
    {
        int[] expectedBonus = { 0, 2000, 4000, 7000, 10000, 15000 };
        for (var lv = 0; lv <= CarrierRules.MaxTechLevel; lv++)
        {
            Assert.Equal(expectedBonus[lv], CarrierRules.GetArmorHpBonus(lv));
            Assert.Equal(lv * 0.10f, CarrierRules.GetArmorDamageReduction(lv), precision: 3);
        }
        Assert.Equal(20000, CarrierRules.ComputeMaxHp(5, 5));

        // 验证 50% 减伤对 1 点低额啃咬精确减半（10 次啃咬恰好掉 5 点）
        var carry = 0f;
        var total = 0;
        for (var i = 0; i < 10; i++)
            total += CarrierRules.ApplyArmorMitigation(1, 0.50f, ref carry);
        Assert.Equal(5, total);
    }

    [Fact]
    public void FirepowerTech_ScalesDroneAmmoDamageRangeAndVls()
    {
        var normalLv5 = CarrierRules.GetAmmoSpec(AmmoType.Normal, 5);
        var expLv5 = CarrierRules.GetAmmoSpec(AmmoType.Explosive, 5);
        var incLv5 = CarrierRules.GetAmmoSpec(AmmoType.Incendiary, 5);

        Assert.Equal(150, normalLv5.MaxAmmo);
        Assert.Equal(300, CarrierRules.ComputeDroneMaxAmmo(normalLv5.MaxAmmo, 5));
        Assert.Equal(30, CarrierRules.ComputeDroneMaxAmmo(expLv5.MaxAmmo, 5));
        Assert.Equal(24, CarrierRules.ComputeDroneMaxAmmo(incLv5.MaxAmmo, 5));

        Assert.Equal(16f, CarrierRules.ComputeDetectionRange(10f, 5), precision: 2);
        Assert.Equal(9.6f, CarrierRules.ComputeDroneEngageRange(5), precision: 2);
        Assert.Equal(8, CarrierRules.ComputeVlsMaxStock(5, 5));
        Assert.Equal(0, CarrierRules.ComputeVlsMaxStock(2, 5));
        Assert.Equal(560, CarrierRules.ComputeVlsDamage(5, 5));
        Assert.True(CarrierRules.ComputeDroneReloadSeconds(normalLv5.ReloadSeconds, 5) < normalLv5.ReloadSeconds);
        Assert.True(CarrierRules.ComputeVlsRechargeGameSec(5, 5) < CarrierRules.GetTier(5).VlsRechargeGameSec);
    }

    [Fact]
    public void AirborneSearchRange_AndScrambleThreshold_AreConsistent()
    {
        Assert.Equal(16f, CarrierRules.ComputeAirborneSearchRange(10f), precision: 2);
        Assert.Equal(22f, CarrierRules.ComputeAirborneSearchRange(16f), precision: 2);
        Assert.Equal(99, CarrierRules.ComputeDroneScrambleMinAmmo(300));
        Assert.Equal(1, CarrierRules.ComputeDroneScrambleMinAmmo(1));
        Assert.Equal(0, CarrierRules.ComputeDroneScrambleMinAmmo(0));
    }

    [Fact]
    public void StorageAutoRepairAndEnergyTechs_ScaleAsSpecified()
    {
        Assert.Equal(2000, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Normal, 0));
        Assert.Equal(12000, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Normal, 5));
        Assert.Equal(600, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Explosive, 0));
        Assert.Equal(3600, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Explosive, 5));
        Assert.Equal(500, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Incendiary, 0));
        Assert.Equal(3000, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Incendiary, 5));
        Assert.Equal(30, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Missile, 0));
        Assert.Equal(180, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Missile, 5));
        Assert.Equal(150, CarrierRules.ComputeRepairCapacity(0));
        Assert.Equal(900, CarrierRules.ComputeRepairCapacity(5));

        Assert.Equal(15f, CarrierRules.GetAutoRepairHpPerSec(1));
        Assert.Equal(120f, CarrierRules.GetAutoRepairHpPerSec(5));
        Assert.Equal(80f, CarrierRules.GetAutoRepairHpPerUnit(1));
        Assert.Equal(200f, CarrierRules.GetAutoRepairHpPerUnit(5));

        Assert.Equal(70, CarrierRules.ComputeStandbyPowerCost(1, 0));
        Assert.Equal(28, CarrierRules.ComputeStandbyPowerCost(1, 5));
        Assert.Equal(110, CarrierRules.ComputeStandbyPowerCost(5, 0));
        Assert.Equal(44, CarrierRules.ComputeStandbyPowerCost(5, 5));
        Assert.Equal(105, CarrierRules.ComputePowerCost(1, 0));
        Assert.Equal(42, CarrierRules.ComputePowerCost(1, 5));
        Assert.Equal(405, CarrierRules.ComputePowerCost(5, 0));
        Assert.Equal(162, CarrierRules.ComputePowerCost(5, 5));

        // 验证三态严格递进：闲时待机 < 后台补给 < 战时全员运行
        var idle = CarrierRules.ComputeDynamicPowerCost(5, 0, combatDrones: 0, reloadingDrones: 0, vlsLoading: false, autoRepairing: false);
        var reload = CarrierRules.ComputeDynamicPowerCost(5, 0, combatDrones: 0, reloadingDrones: 8, vlsLoading: true, autoRepairing: false);
        var combat = CarrierRules.ComputeDynamicPowerCost(5, 0, combatDrones: 8, reloadingDrones: 0, vlsLoading: true, autoRepairing: false);
        var combatRepair = CarrierRules.ComputeDynamicPowerCost(5, 0, combatDrones: 8, reloadingDrones: 0, vlsLoading: true, autoRepairing: true);
        Assert.Equal(110, idle);
        Assert.Equal(285, reload);
        Assert.Equal(405, combat);
        Assert.Equal(430, combatRepair);
        Assert.True(idle < reload && reload < combat && combat < combatRepair);
        Assert.Equal(CarrierPowerMode.Idle, CarrierRules.ResolvePowerMode(0, 0, false, false));
        Assert.Equal(CarrierPowerMode.Support, CarrierRules.ResolvePowerMode(0, 1, false, false));
        Assert.Equal(CarrierPowerMode.Support, CarrierRules.ResolvePowerMode(0, 0, true, false));
        Assert.Equal(CarrierPowerMode.Combat, CarrierRules.ResolvePowerMode(1, 2, true, true));
    }

    [Fact]
    public void AudioMath_PreventsHighSpeedShrillnessAndKeepsValidVolume()
    {
        var gap1x = CarrierAudioMath.ComputeSpeedAdjustedInterval(0.11f, 1f, isHighFreq: true);
        var gap4x = CarrierAudioMath.ComputeSpeedAdjustedInterval(0.11f, 4f, isHighFreq: true);
        var gap8x = CarrierAudioMath.ComputeSpeedAdjustedInterval(0.11f, 8f, isHighFreq: true);
        Assert.True(gap4x > gap1x && gap8x >= gap4x);

        var pitch1x = CarrierAudioMath.ComputeSpeedAdjustedPitch(0.98f, 1f, 0f, isHighFreq: true);
        var pitch4x = CarrierAudioMath.ComputeSpeedAdjustedPitch(0.98f, 4f, 0f, isHighFreq: true);
        var pitch8x = CarrierAudioMath.ComputeSpeedAdjustedPitch(0.98f, 8f, 1f, isHighFreq: true);
        Assert.True(pitch4x < pitch1x);
        Assert.InRange(pitch8x, 0.84f, 1.06f);

        var vol1x = CarrierAudioMath.ComputeSpeedAdjustedVolume(0.58f, 0.85f, 1f, isHighFreq: true);
        var vol5x = CarrierAudioMath.ComputeSpeedAdjustedVolume(0.58f, 0.85f, 5f, isHighFreq: true);
        var volMax = CarrierAudioMath.ComputeSpeedAdjustedVolume(1.5f, 1.5f, 1f, isHighFreq: false);
        Assert.True(vol5x < vol1x);
        Assert.InRange(vol5x, 0.05f, 1.0f);
        Assert.Equal(1.0f, volMax);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AmmoBranches_ScaleMonotonicallyAndHaveCosts(int ammoIdx)
    {
        var type = (AmmoType)ammoIdx;
        for (var lv = 1; lv < CarrierRules.MaxAmmoLevel; lv++)
        {
            var cur = CarrierRules.GetAmmoSpec(type, lv);
            var next = CarrierRules.GetNextAmmoSpec(type, lv);
            Assert.NotNull(next);
            Assert.True(next.Damage > cur.Damage);
            Assert.True(next.MaxAmmo > cur.MaxAmmo);
            Assert.True(next.FireInterval < cur.FireInterval);
            Assert.True(next.ReloadSeconds < cur.ReloadSeconds);
            Assert.NotEmpty(next.UpgradeCost);
        }
        Assert.Null(CarrierRules.GetNextAmmoSpec(type, CarrierRules.MaxAmmoLevel));
    }

    [Fact]
    public void MaterialsCatalog_UsesDistinctWorkbenchKeys_AndAllCostsAreComplete()
    {
        static string KeyOf(int[] ids)
        {
            var copy = (int[])ids.Clone();
            Array.Sort(copy);
            return string.Join(",", copy);
        }

        Assert.True(CarrierMaterialsCatalog.GetCarrierCraftMaterials().Length > 10);

        var keys = new System.Collections.Generic.HashSet<string>
        {
            KeyOf(CarrierMaterialsCatalog.GetCarrierCraftMaterials()),
            KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99022)),
            KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99023)),
            KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99024)),
        };
        Assert.Equal(4, keys.Count);

        for (var lv = 2; lv <= CarrierRules.MaxCarrierLevel; lv++)
            Assert.NotEmpty(CarrierMaterialsCatalog.GetCarrierUpgradeCost(lv));

        for (var t = 0; t < CarrierRules.TechTypeCount; t++)
            for (var lv = 1; lv <= CarrierRules.MaxTechLevel; lv++)
                Assert.NotEmpty(CarrierMaterialsCatalog.GetTechUpgradeCost((CarrierTechType)t, lv));

        for (var a = 0; a < CarrierRules.AmmoBranchCount; a++)
            for (var lv = 2; lv <= CarrierRules.MaxAmmoLevel; lv++)
                Assert.NotEmpty(CarrierMaterialsCatalog.GetAmmoUpgradeCost((AmmoType)a, lv));
    }

    [Fact]
    public void CraftRecipes_FitInVanilla6x6Workbench_UnderAllDeterministicOrders()
    {
        static (int w, int h) OfficialSize(int id) => id switch
        {
            9009 or 20210 or 20311 or 20360 or 20373 or 20378 or 20380 or 20381 or 20382 or 20386 => (2, 2),
            20372 or 20374 or 26133 => (2, 1),
            15504 or 15505 or 15506 or 20302 => (1, 2),
            _ => (1, 1)
        };

        static bool GreedyPack6x6((int w, int h)[] rects)
        {
            var grid = new bool[6, 6];
            foreach (var (w, h) in rects)
            {
                var placed = false;
                for (var y = 0; y <= 6 - h && !placed; y++)
                {
                    for (var x = 0; x <= 6 - w && !placed; x++)
                    {
                        var ok = true;
                        for (var dy = 0; dy < h && ok; dy++)
                            for (var dx = 0; dx < w && ok; dx++)
                                if (grid[y + dy, x + dx]) ok = false;
                        if (!ok) continue;
                        for (var dy = 0; dy < h; dy++)
                            for (var dx = 0; dx < w; dx++)
                                grid[y + dy, x + dx] = true;
                        placed = true;
                    }
                }
                if (!placed) return false;
            }
            return true;
        }

        var recipes = new[]
        {
            CarrierMaterialsCatalog.GetCarrierCraftMaterials(),
            CarrierMaterialsCatalog.GetAmmoCraftMaterials(99022),
            CarrierMaterialsCatalog.GetAmmoCraftMaterials(99023),
            CarrierMaterialsCatalog.GetAmmoCraftMaterials(99024),
        };
        foreach (var ids in recipes)
        {
            var rects = Array.ConvertAll(ids, OfficialSize);
            var area = 0;
            foreach (var (w, h) in rects) area += w * h;
            Assert.True(area <= 36);

            var bigFirst = ((int w, int h)[])rects.Clone();
            Array.Sort(bigFirst, (a, b) => (b.w * b.h).CompareTo(a.w * a.h));
            Assert.True(GreedyPack6x6(bigFirst));

            var smallFirst = ((int w, int h)[])rects.Clone();
            Array.Sort(smallFirst, (a, b) => (a.w * a.h).CompareTo(b.w * b.h));
            Assert.True(GreedyPack6x6(smallFirst));

            var ascIds = (int[])ids.Clone();
            Array.Sort(ascIds);
            Assert.True(GreedyPack6x6(Array.ConvertAll(ascIds, OfficialSize)));

            Array.Reverse(ascIds);
            Assert.True(GreedyPack6x6(Array.ConvertAll(ascIds, OfficialSize)));
        }

        Assert.Equal(2, CarrierMaterialsCatalog.GetAmmoCraftProductCount(99022));
        Assert.Equal(2, CarrierMaterialsCatalog.GetAmmoCraftProductCount(99023));
        Assert.Equal(3, CarrierMaterialsCatalog.GetAmmoCraftProductCount(99024));
    }

    [Fact]
    public void FormalMaterials_ExcludeAllNonCraftableShopOnlyParts()
    {
        // 实表验证：全部高级件必须可通过工作台递归合成（基础材料除外），禁止引入不可制作的商店限定件（如 20380/20381/20382/20386）
        var allowed = new System.Collections.Generic.HashSet<int>
        {
            20001, 20002, 20003, 20004, 20005, 15504, 15505, 15506, // 基础材料
            20210, 20302, 20311, 20312, 20360, 20361, 20362,         // T2 可制作
            20371, 20372, 20373, 20374, 20377, 20378, 9009,          // T3/T4 可制作
            26133, 26134, 26139, 26140,                              // 弹药/炸药可制作
        };

        foreach (var id in CarrierMaterialsCatalog.GetCarrierCraftMaterials())
            Assert.Contains(id, allowed);
        foreach (var ammoId in new[] { 99022, 99023, 99024 })
            foreach (var id in CarrierMaterialsCatalog.GetAmmoCraftMaterials(ammoId))
                Assert.Contains(id, allowed);
        for (var lv = 2; lv <= CarrierRules.MaxCarrierLevel; lv++)
            foreach (var c in CarrierMaterialsCatalog.GetCarrierUpgradeCost(lv))
                Assert.Contains(c.ItemId, allowed);
        for (var t = 0; t < CarrierRules.TechTypeCount; t++)
            for (var lv = 1; lv <= CarrierRules.MaxTechLevel; lv++)
                foreach (var c in CarrierMaterialsCatalog.GetTechUpgradeCost((CarrierTechType)t, lv))
                    Assert.Contains(c.ItemId, allowed);
        for (var a = 0; a < CarrierRules.AmmoBranchCount; a++)
            for (var lv = 2; lv <= CarrierRules.MaxAmmoLevel; lv++)
                foreach (var c in CarrierMaterialsCatalog.GetAmmoUpgradeCost((AmmoType)a, lv))
                    Assert.Contains(c.ItemId, allowed);
    }

    [Fact]
    public void ToCostDict_AggregatesDuplicateIds()
    {
        var d = CarrierRules.ToCostDict(new[] { new CostItem(20373, 2), new CostItem(20373, 4), new CostItem(20371, 3) });
        Assert.Equal(6, d[20373]);
        Assert.Equal(3, d[20371]);
    }
}
