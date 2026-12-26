using System;
using System.IO;
using Xunit;

namespace SurvivalLog.AircraftCarrier.Tests;

public sealed class CarrierSaveStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _path;

    public CarrierSaveStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ac_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _path = Path.Combine(_tempDir, "save.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { }
    }

    [Fact]
    public void SwitchingAmmo_PreservesEachBranchLevelAcrossReload()
    {
        var store = new CarrierSaveStore(_path);
        var carrier = store.GetOrNew("slotA", "99020#10,4");
        carrier.Level = 5;
        var d0 = carrier.GetDrone(0);
        d0.SetLevel(AmmoType.Normal, 4);
        d0.Ammo = (int)AmmoType.Explosive;
        d0.SetLevel(AmmoType.Explosive, 3);
        d0.Ammo = (int)AmmoType.Incendiary;
        d0.SetLevel(AmmoType.Incendiary, 2);
        d0.Ammo = (int)AmmoType.Normal;
        carrier.GetDrone(7).SetLevel(AmmoType.Normal, 5);
        store.Save();

        var reloaded = new CarrierSaveStore(_path);
        reloaded.Load();
        Assert.True(reloaded.TryGet("slotA", "99020#10,4", out var loaded));
        Assert.Equal(5, loaded.Level);
        var ld0 = loaded.GetDrone(0);
        Assert.Equal(AmmoType.Normal, ld0.CurrentAmmo);
        Assert.Equal(4, ld0.GetLevel(AmmoType.Normal));
        Assert.Equal(3, ld0.GetLevel(AmmoType.Explosive));
        Assert.Equal(2, ld0.GetLevel(AmmoType.Incendiary));
        Assert.Equal(5, loaded.GetDrone(7).GetLevel(AmmoType.Normal));
    }

    [Fact]
    public void LegacySixDroneSave_MigratesToEightAndZeroTechsCleanly()
    {
        var legacy = "{\"slots\":{\"s\":{\"c\":{\"level\":2,\"drones\":[{\"ammo\":1,\"levels\":[2,3,1]},{\"ammo\":0,\"levels\":[1,1,1]},{\"ammo\":0,\"levels\":[1,1,1]},{\"ammo\":0,\"levels\":[1,1,1]},{\"ammo\":0,\"levels\":[1,1,1]},{\"ammo\":2,\"levels\":[1,1,4]}]}}}}";
        File.WriteAllText(_path, legacy);
        var store = new CarrierSaveStore(_path);
        store.Load();
        Assert.True(store.TryGet("s", "c", out var loaded));
        Assert.Equal(8, loaded.Drones.Length);
        Assert.Equal(CarrierRules.TechTypeCount, loaded.Techs.Length);
        Assert.Equal(0, loaded.GetTech(CarrierTechType.Armor));
        Assert.Equal(0, loaded.RepairParts);
        Assert.True(loaded.AutoRepairEnabled);
        Assert.Equal(AmmoType.Explosive, loaded.GetDrone(0).CurrentAmmo);
        Assert.Equal(3, loaded.GetDrone(0).GetLevel(AmmoType.Explosive));
        Assert.Equal(4, loaded.GetDrone(5).GetLevel(AmmoType.Incendiary));
        Assert.Equal(1, loaded.GetDrone(7).GetLevel(AmmoType.Normal));
    }

    [Fact]
    public void CorruptFile_ResetsCleanlyWithoutThrowing()
    {
        File.WriteAllText(_path, "{broken json!!!");
        string logged = null;
        var store = new CarrierSaveStore(_path, msg => logged = msg);
        store.Load();
        Assert.NotNull(logged);
        Assert.Equal(1, store.GetOrNew("s", "k").Level);
    }

    [Fact]
    public void MergeMaxInto_CombinesHighestCarrierTechsRepairAndBranchLevels()
    {
        var store = new CarrierSaveStore(_path);
        var s1 = store.GetOrNew("old", "c1");
        s1.Level = 5;
        s1.SetTech(CarrierTechType.Armor, 4);
        s1.SetTech(CarrierTechType.Energy, 3);
        s1.RepairParts = 180;
        s1.GetDrone(6).SetLevel(AmmoType.Explosive, 5);

        var s2 = store.GetOrNew("new", "c1");
        s2.Level = 2;
        s2.SetTech(CarrierTechType.Armor, 2);
        s2.SetTech(CarrierTechType.Firepower, 4);
        s2.RepairParts = 60;
        s2.GetDrone(6).SetLevel(AmmoType.Normal, 4);
        s2.GetDrone(6).SetLevel(AmmoType.Explosive, 2);

        var merged = store.MergeMaxInto("new");
        Assert.True(merged > 0);
        var res = store.GetOrNew("new", "c1");
        Assert.Equal(5, res.Level);
        Assert.Equal(4, res.GetTech(CarrierTechType.Armor));
        Assert.Equal(4, res.GetTech(CarrierTechType.Firepower));
        Assert.Equal(3, res.GetTech(CarrierTechType.Energy));
        Assert.Equal(180, res.RepairParts);
        Assert.Equal(4, res.GetDrone(6).GetLevel(AmmoType.Normal));
        Assert.Equal(5, res.GetDrone(6).GetLevel(AmmoType.Explosive));
    }
}
