using System;
using Xunit;

namespace SurvivalLog.AircraftCarrier.Tests;

public sealed class CarrierRulesTests
{
    [Fact]
    public void CarrierTiers_ProgressPadsHpAndVls()
    {
        var lv1 = CarrierRules.GetTier(1);
        var lv2 = CarrierRules.GetTier(2);
        var lv3 = CarrierRules.GetTier(3);

        Assert.Equal(4, lv1.ActivePads);
        Assert.Equal(0, lv1.VlsSalvoCount);
        Assert.Equal(6, lv2.ActivePads);
        Assert.Equal(4, lv2.VlsMaxStock);
        Assert.Equal(3600, lv2.VlsRechargeGameSec);
        Assert.Equal(8, lv3.ActivePads);
        Assert.Equal(4, lv3.VlsMaxStock);
        Assert.Equal(3600, lv3.VlsRechargeGameSec);
        Assert.True(lv2.VlsDamage < lv3.VlsDamage && lv2.VlsRadius < lv3.VlsRadius);
        Assert.Equal(6000, lv1.MaxHp);
        Assert.Equal(11000, lv2.MaxHp);
        Assert.Equal(18000, lv3.MaxHp);
        Assert.True(lv1.MaxHp < lv2.MaxHp && lv2.MaxHp < lv3.MaxHp);
        Assert.NotEmpty(lv2.UpgradeCost);
        Assert.NotEmpty(lv3.UpgradeCost);
        Assert.Null(CarrierRules.GetNextTier(3));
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
    public void ToCostDict_AggregatesDuplicateIds()
    {
        var d = CarrierRules.ToCostDict(new[] { new CostItem(20373, 2), new CostItem(20373, 4), new CostItem(20371, 3) });
        Assert.Equal(6, d[20373]);
        Assert.Equal(3, d[20371]);
    }
}
