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
        Assert.Equal(400, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Explosive, 0));
        Assert.Equal(2400, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Explosive, 5));
        Assert.Equal(300, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Incendiary, 0));
        Assert.Equal(1800, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Incendiary, 5));
        Assert.Equal(20, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Missile, 0));
        Assert.Equal(120, CarrierRules.ComputeArmoryCapacity(ArmorySlot.Missile, 5));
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
    public void MaterialsCatalog_TestModeUsesDistinctWorkbenchKeys_FormalModeIsComplete()
    {
        static string KeyOf(int[] ids)
        {
            var copy = (int[])ids.Clone();
            Array.Sort(copy);
            return string.Join(",", copy);
        }

        Assert.True(CarrierMaterialsCatalog.TestCheapMaterials);
        Assert.True(CarrierMaterialsCatalog.GetCarrierCraftMaterials(forceFormal: true).Length > 10);

        foreach (var formal in new[] { false, true })
        {
            var keys = new System.Collections.Generic.HashSet<string>
            {
                KeyOf(CarrierMaterialsCatalog.GetCarrierCraftMaterials(formal)),
                KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99022, formal)),
                KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99023, formal)),
                KeyOf(CarrierMaterialsCatalog.GetAmmoCraftMaterials(99024, formal)),
            };
            Assert.Equal(4, keys.Count);
        }

        for (var lv = 2; lv <= CarrierRules.MaxCarrierLevel; lv++)
        {
            var testCost = CarrierMaterialsCatalog.GetCarrierUpgradeCost(lv, forceFormal: false);
            Assert.Single(testCost);
            Assert.Equal(20004, testCost[0].ItemId);
            Assert.NotEmpty(CarrierMaterialsCatalog.GetCarrierUpgradeCost(lv, forceFormal: true));
        }

        for (var t = 0; t < CarrierRules.TechTypeCount; t++)
        {
            for (var lv = 1; lv <= CarrierRules.MaxTechLevel; lv++)
            {
                var formal = CarrierMaterialsCatalog.GetTechUpgradeCost((CarrierTechType)t, lv, forceFormal: true);
                Assert.NotEmpty(formal);
            }
        }
    }

    [Fact]
    public void ToCostDict_AggregatesDuplicateIds()
    {
        var d = CarrierRules.ToCostDict(new[] { new CostItem(20373, 2), new CostItem(20373, 4), new CostItem(20371, 3) });
        Assert.Equal(6, d[20373]);
        Assert.Equal(3, d[20371]);
    }
}
