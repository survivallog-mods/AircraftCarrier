using System;
using System.IO;
using SurvivalLog.AircraftCarrier;
using Xunit;

namespace SurvivalLog.AircraftCarrier.Tests;

public sealed class CarrierArmoryTests
{
    [Fact]
    public void ArmorySpecs_MatchBaseCapacitiesAndStorageScaling()
    {
        var normal = CarrierRules.GetArmorySpec(ArmorySlot.Normal);
        var exp = CarrierRules.GetArmorySpec(ArmorySlot.Explosive);
        var inc = CarrierRules.GetArmorySpec(ArmorySlot.Incendiary);
        var mis = CarrierRules.GetArmorySpec(ArmorySlot.Missile);

        Assert.Equal(26133, normal.ItemId);
        Assert.Equal(100, normal.PerPack);
        Assert.Equal(2000, normal.Capacity);

        Assert.Equal(99022, exp.ItemId);
        Assert.Equal(20, exp.PerPack);
        Assert.Equal(400, exp.Capacity);
        Assert.Equal(99023, inc.ItemId);
        Assert.Equal(15, inc.PerPack);
        Assert.Equal(300, inc.Capacity);
        Assert.Equal(99024, mis.ItemId);
        Assert.Equal(1, mis.PerPack);
        Assert.Equal(20, mis.Capacity);
    }

    [Fact]
    public void ComputeDepositPacks_EnforcesWholePacksAndCap()
    {
        Assert.Equal(0, CarrierRules.ComputeDepositPacks(950, 1000, 100, bagHave: 5, reqPacks: 1));
        Assert.Equal(2, CarrierRules.ComputeDepositPacks(800, 1000, 100, bagHave: 5, reqPacks: 0));
        Assert.Equal(0, CarrierRules.ComputeDepositPacks(0, 200, 20, bagHave: 0, reqPacks: 1));
        Assert.Equal(1, CarrierRules.ComputeDepositPacks(0, 200, 20, bagHave: 3, reqPacks: 1));
        // 老档超上限存弹时不触发存入，也不崩溃
        Assert.Equal(0, CarrierRules.ComputeDepositPacks(3500, 2000, 100, bagHave: 5, reqPacks: 1));
    }

    [Fact]
    public void ComputeWithdrawPacks_NeverOverdraws()
    {
        Assert.Equal(0, CarrierRules.ComputeWithdrawPacks(99, 100, 1));
        Assert.Equal(1, CarrierRules.ComputeWithdrawPacks(100, 100, 1));
        Assert.Equal(3, CarrierRules.ComputeWithdrawPacks(350, 100, 0));
        Assert.Equal(2, CarrierRules.ComputeWithdrawPacks(350, 100, 2));
    }

    [Fact]
    public void SaveStore_PersistsArmoryTechsRepairAndPreservesLegacyExcessStock()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ac_armory_test_{Guid.NewGuid():N}.json");
        try
        {
            var store = new CarrierSaveStore(path);
            var data = store.GetOrNew("s1", "99020#1,2");
            data.Level = 5;
            data.SetTech(CarrierTechType.Armor, 5);
            data.SetTech(CarrierTechType.Firepower, 5);
            data.SetTech(CarrierTechType.AutoRepair, 3);
            data.RepairParts = 320;
            data.AutoRepairEnabled = false;
            data.SetArmory(ArmorySlot.Normal, 3500);
            data.SetArmory(ArmorySlot.Explosive, 600);
            data.SetArmory(ArmorySlot.Incendiary, 450);
            data.SetArmory(ArmorySlot.Missile, 75);
            data.VlsTubeReady = 8;
            data.VlsLoadAccSec = 1800;
            data.GetDrone(0).AmmoLeft = 42;
            store.Save();

            var reloaded = new CarrierSaveStore(path);
            reloaded.Load();
            Assert.True(reloaded.TryGet("s1", "99020#1,2", out var loaded));
            Assert.Equal(5, loaded.Level);
            Assert.Equal(5, loaded.GetTech(CarrierTechType.Armor));
            Assert.Equal(5, loaded.GetTech(CarrierTechType.Firepower));
            Assert.Equal(3, loaded.GetTech(CarrierTechType.AutoRepair));
            Assert.Equal(320, loaded.RepairParts);
            Assert.False(loaded.AutoRepairEnabled);
            Assert.Equal(3500, loaded.GetArmory(ArmorySlot.Normal));
            Assert.Equal(600, loaded.GetArmory(ArmorySlot.Explosive));
            Assert.Equal(450, loaded.GetArmory(ArmorySlot.Incendiary));
            Assert.Equal(75, loaded.GetArmory(ArmorySlot.Missile));
            Assert.Equal(8, loaded.VlsTubeReady);
            Assert.Equal(1800, loaded.VlsLoadAccSec);
            Assert.Equal(42, loaded.GetDrone(0).AmmoLeft);

            // 验证 Lv3 发射井钳制（基础 2 井）与 Lv2 未解锁钳制（0 井）
            var clampLv3 = new CarrierSaveData { Level = 3, VlsTubeReady = 9, VlsLoadAccSec = -50 };
            clampLv3.Normalize();
            Assert.Equal(2, clampLv3.VlsTubeReady);
            Assert.Equal(0, clampLv3.VlsLoadAccSec);

            var clampLv2 = new CarrierSaveData { Level = 2, VlsTubeReady = 3 };
            clampLv2.Normalize();
            Assert.Equal(0, clampLv2.VlsTubeReady);

            // 验证老档 VlsStock 平滑迁移
            var legacy = new CarrierSaveData { Level = 3, VlsStock = 4 };
            legacy.Normalize();
            Assert.Equal(4, legacy.GetArmory(ArmorySlot.Missile));
            Assert.Equal(0, legacy.VlsStock);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
