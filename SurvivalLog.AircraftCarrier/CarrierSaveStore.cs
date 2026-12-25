using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SurvivalLog.AircraftCarrier;

internal sealed class DroneSaveData
{
    [JsonPropertyName("ammo")] public int Ammo;
    [JsonPropertyName("ammoLeft")] public int AmmoLeft;
    [JsonPropertyName("levels")] public int[] Levels = { 1, 1, 1 };

    internal void Normalize()
    {
        Ammo = Math.Clamp(Ammo, 0, CarrierRules.AmmoBranchCount - 1);
        if (AmmoLeft < 0) AmmoLeft = 0;
        if (Levels == null || Levels.Length != CarrierRules.AmmoBranchCount)
        {
            var next = new[] { 1, 1, 1 };
            if (Levels != null)
                for (var i = 0; i < Math.Min(Levels.Length, next.Length); i++)
                    next[i] = Levels[i];
            Levels = next;
        }
        for (var i = 0; i < Levels.Length; i++)
            Levels[i] = CarrierRules.ClampAmmoLevel(Levels[i]);
    }

    internal AmmoType CurrentAmmo => (AmmoType)Math.Clamp(Ammo, 0, CarrierRules.AmmoBranchCount - 1);

    internal int GetLevel(AmmoType type)
    {
        Normalize();
        return Levels[(int)type];
    }

    internal void SetLevel(AmmoType type, int lv)
    {
        Normalize();
        Levels[(int)type] = CarrierRules.ClampAmmoLevel(lv);
    }

    internal int PowerScore()
    {
        Normalize();
        return Levels[0] + Levels[1] + Levels[2];
    }

    internal DroneSaveData Clone()
    {
        Normalize();
        return new DroneSaveData
        {
            Ammo = Ammo,
            AmmoLeft = AmmoLeft,
            Levels = new[] { Levels[0], Levels[1], Levels[2] }
        };
    }
}

internal sealed class CarrierSaveData
{
    [JsonPropertyName("level")] public int Level = 1;
    [JsonPropertyName("vlsStock")] public int VlsStock;
    [JsonPropertyName("vlsAccSec")] public int VlsRechargeAccSec;
    [JsonPropertyName("vlsTube")] public int VlsTubeReady;
    [JsonPropertyName("vlsLoadAccSec")] public int VlsLoadAccSec;
    [JsonPropertyName("armory")] public int[] Armory = new int[CarrierRules.ArmorySlotCount];
    [JsonPropertyName("drones")] public DroneSaveData[] Drones = CreateDefaultDrones();

    internal static DroneSaveData[] CreateDefaultDrones()
    {
        var arr = new DroneSaveData[CarrierRules.MaxDronePads];
        for (var i = 0; i < arr.Length; i++) arr[i] = new DroneSaveData();
        return arr;
    }

    internal void Normalize()
    {
        Level = CarrierRules.ClampCarrierLevel(Level);
        if (Armory == null || Armory.Length != CarrierRules.ArmorySlotCount)
        {
            var next = new int[CarrierRules.ArmorySlotCount];
            if (Armory != null)
                for (var i = 0; i < Math.Min(Armory.Length, next.Length); i++)
                    next[i] = Armory[i];
            Armory = next;
        }
        // 老档平滑迁移：保留玩家已有 VlsStock，不再凭空回弹或送满弹
        if (VlsStock > 0 && Armory[(int)ArmorySlot.Missile] == 0)
            Armory[(int)ArmorySlot.Missile] = VlsStock;
        VlsStock = 0;
        VlsRechargeAccSec = 0;
        for (var i = 0; i < Armory.Length; i++)
        {
            var cap = CarrierRules.GetArmorySpec((ArmorySlot)i).Capacity;
            Armory[i] = Math.Clamp(Armory[i], 0, cap);
        }
        var tubeCap = Math.Max(0, CarrierRules.GetTier(Level).VlsMaxStock);
        VlsTubeReady = Math.Clamp(VlsTubeReady, 0, tubeCap);
        if (VlsLoadAccSec < 0) VlsLoadAccSec = 0;
        if (Drones == null || Drones.Length != CarrierRules.MaxDronePads)
        {
            var next = CreateDefaultDrones();
            if (Drones != null)
                for (var i = 0; i < Math.Min(Drones.Length, next.Length); i++)
                    if (Drones[i] != null) next[i] = Drones[i];
            Drones = next;
        }
        for (var i = 0; i < Drones.Length; i++)
        {
            Drones[i] ??= new DroneSaveData();
            Drones[i].Normalize();
        }
    }

    internal int GetArmory(ArmorySlot slot)
    {
        Normalize();
        return Armory[(int)slot];
    }

    internal void SetArmory(ArmorySlot slot, int value)
    {
        Normalize();
        var cap = CarrierRules.GetArmorySpec(slot).Capacity;
        Armory[(int)slot] = Math.Clamp(value, 0, cap);
    }

    internal DroneSaveData GetDrone(int padIndex)
    {
        Normalize();
        var idx = Math.Clamp(padIndex, 0, CarrierRules.MaxDronePads - 1);
        return Drones[idx];
    }

    internal int TotalScore()
    {
        Normalize();
        var s = Level * 100;
        for (var i = 0; i < Drones.Length; i++) s += Drones[i].PowerScore();
        return s;
    }

    internal CarrierSaveData Clone()
    {
        Normalize();
        var copy = new CarrierSaveData
        {
            Level = Level,
            VlsStock = 0,
            VlsRechargeAccSec = 0,
            VlsTubeReady = VlsTubeReady,
            VlsLoadAccSec = VlsLoadAccSec,
            Armory = (int[])Armory.Clone(),
            Drones = new DroneSaveData[Drones.Length]
        };
        for (var i = 0; i < Drones.Length; i++) copy.Drones[i] = Drones[i].Clone();
        return copy;
    }
}

/// <summary>航母与 8 架无人机三弹种进度的伴生 JSON 账本（零 Unity/BepInEx 依赖，支持原子写与跨槽融合）。</summary>
internal sealed class CarrierSaveStore
{
    private readonly string _jsonPath;
    private readonly Action<string> _log;
    private Dictionary<string, Dictionary<string, CarrierSaveData>> _slots = new();

    private static readonly JsonSerializerOptions JsonOpts = new() { IncludeFields = true, WriteIndented = true };

    internal CarrierSaveStore(string jsonPath, Action<string> log = null)
    {
        _jsonPath = jsonPath;
        _log = log;
    }

    internal void Load()
    {
        _slots = new Dictionary<string, Dictionary<string, CarrierSaveData>>();
        try
        {
            if (!File.Exists(_jsonPath))
            {
                _log?.Invoke($"[Carrier] 伴生存档不存在，从空表开始：{_jsonPath}");
                return;
            }
            var data = JsonSerializer.Deserialize<PersistData>(File.ReadAllText(_jsonPath), JsonOpts);
            if (data?.Slots != null)
            {
                foreach (var slotPair in data.Slots)
                {
                    if (slotPair.Value == null) continue;
                    foreach (var carrierPair in slotPair.Value)
                        carrierPair.Value?.Normalize();
                }
                _slots = data.Slots;
            }
        }
        catch (Exception ex)
        {
            _slots = new Dictionary<string, Dictionary<string, CarrierSaveData>>();
            _log?.Invoke($"[Carrier] 伴生存档损坏已重置为空：{_jsonPath}（{ex.Message}）");
        }
    }

    internal void Save()
    {
        var dir = Path.GetDirectoryName(_jsonPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var tmp = _jsonPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(new PersistData { Slots = _slots }, JsonOpts));
        File.Move(tmp, _jsonPath, true);
    }

    internal CarrierSaveData GetOrNew(string slot, string carrierKey)
    {
        slot ??= "default";
        carrierKey ??= "0";
        if (!_slots.TryGetValue(slot, out var carriers))
        {
            carriers = new Dictionary<string, CarrierSaveData>();
            _slots[slot] = carriers;
        }
        if (!carriers.TryGetValue(carrierKey, out var entry) || entry == null)
        {
            entry = new CarrierSaveData();
            carriers[carrierKey] = entry;
        }
        entry.Normalize();
        return entry;
    }

    internal bool TryGet(string slot, string carrierKey, out CarrierSaveData entry)
    {
        entry = null;
        if (slot == null || carrierKey == null) return false;
        if (_slots.TryGetValue(slot, out var carriers) && carriers.TryGetValue(carrierKey, out entry) && entry != null)
        {
            entry.Normalize();
            return true;
        }
        return false;
    }

    internal bool Remove(string slot, string carrierKey)
    {
        if (slot == null || carrierKey == null) return false;
        return _slots.TryGetValue(slot, out var carriers) && carriers.Remove(carrierKey);
    }

    internal int MergeMaxInto(string targetSlot)
    {
        if (string.IsNullOrEmpty(targetSlot)) return 0;
        if (!_slots.TryGetValue(targetSlot, out var target))
        {
            target = new Dictionary<string, CarrierSaveData>();
            _slots[targetSlot] = target;
        }
        var merged = 0;
        foreach (var slotPair in _slots)
        {
            if (slotPair.Key == targetSlot || slotPair.Value == null) continue;
            foreach (var entryPair in slotPair.Value)
            {
                if (entryPair.Value == null) continue;
                entryPair.Value.Normalize();
                if (!target.TryGetValue(entryPair.Key, out var cur) || cur == null)
                {
                    target[entryPair.Key] = entryPair.Value.Clone();
                    merged++;
                    continue;
                }
                cur.Normalize();
                var changed = false;
                if (entryPair.Value.Level > cur.Level)
                {
                    cur.Level = entryPair.Value.Level;
                    changed = true;
                }
                if (entryPair.Value.VlsTubeReady > cur.VlsTubeReady)
                {
                    cur.VlsTubeReady = entryPair.Value.VlsTubeReady;
                    changed = true;
                }
                for (var a = 0; a < CarrierRules.ArmorySlotCount; a++)
                {
                    if (entryPair.Value.Armory[a] > cur.Armory[a])
                    {
                        cur.Armory[a] = entryPair.Value.Armory[a];
                        changed = true;
                    }
                }
                for (var i = 0; i < CarrierRules.MaxDronePads; i++)
                {
                    var srcD = entryPair.Value.Drones[i];
                    var dstD = cur.Drones[i];
                    if (srcD.AmmoLeft > dstD.AmmoLeft)
                    {
                        dstD.AmmoLeft = srcD.AmmoLeft;
                        changed = true;
                    }
                    for (var b = 0; b < CarrierRules.AmmoBranchCount; b++)
                    {
                        if (srcD.Levels[b] > dstD.Levels[b])
                        {
                            dstD.Levels[b] = srcD.Levels[b];
                            changed = true;
                        }
                    }
                }
                if (changed) merged++;
            }
        }
        return merged;
    }

    private sealed class PersistData
    {
        [JsonPropertyName("slots")] public Dictionary<string, Dictionary<string, CarrierSaveData>> Slots;
    }
}
