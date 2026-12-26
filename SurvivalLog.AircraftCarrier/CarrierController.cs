using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>挂在每台航空母舰实例上的总控组件：5 级升阶、五大科技、供电门控、自动维修、8 架无人机与 VLS 垂发导弹。</summary>
internal sealed class CarrierController : MonoBehaviour
{
    internal static readonly List<CarrierController> AllCarriers = new();

    internal long LogicInstanceId { get; private set; }
    internal string SaveKey { get; private set; } = $"{CarrierConfig.Id}#pending";
    internal CarrierSaveData SaveData => AircraftCarrierPlugin.SaveStore.GetOrNew(WorldGeneration.Key, SaveKey);
    internal bool IsPowered { get; private set; } = true;

    private readonly Transform[] _padAnchors = new Transform[CarrierRules.MaxDronePads];
    private readonly List<Transform> _vlsMuzzles = new();
    private readonly DroneUnit[] _drones = new DroneUnit[CarrierRules.MaxDronePads];
    private readonly CarrierDeckLights _deckLights = new();
    private int _vlsMuzzleIdx, _lastGameSec = -1, _lastFireGameSec = -999999, _lastPushedPowerCost = -1;
    private float _fallbackGameSec, _scanCd = 1.0f, _durCheckCd = 0.25f, _lightCheckCd, _powerCheckCd, _powerRefreshCd, _vlsRealCd, _saveFlushCd;
    private float _armorDamageCarry, _repairHpAcc;
    private bool _init, _fleetSpawned, _saveDirty, _powerRegistered, _isAutoRepairing;

    public CarrierController(IntPtr p) : base(p) { }
    public CarrierController() { }

    internal int VlsTubeReady => SaveData.VlsTubeReady;
    internal int VlsArmoryStock => SaveData.GetArmory(ArmorySlot.Missile);
    internal bool IsUnlimitedAmmo => AircraftCarrierPlugin.AmmoConsumeEnabled != null && !AircraftCarrierPlugin.AmmoConsumeEnabled.Value;
    internal int FirepowerTechLv => SaveData.GetTech(CarrierTechType.Firepower);
    internal int EffectiveMaxHp => CarrierRules.ComputeMaxHp(SaveData.Level, SaveData.GetTech(CarrierTechType.Armor));
    internal int ArmorReductionPct => (int)Math.Round(CarrierRules.GetArmorDamageReduction(SaveData.GetTech(CarrierTechType.Armor)) * 100f);
    internal int CombatDroneCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < _drones.Length; i++)
            {
                var d = _drones[i];
                if (d != null && (d.State == DroneState.Takeoff || d.State == DroneState.Combat || d.State == DroneState.RTB || d.State == DroneState.Landing)) n++;
            }
            return n;
        }
    }

    internal int ReloadingDroneCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < _drones.Length; i++)
            {
                var d = _drones[i];
                if (d != null && d.State == DroneState.Reloading) n++;
            }
            return n;
        }
    }

    internal bool IsVlsLoading => IsPowered && EffectiveVlsMaxStock > 0 && VlsTubeReady < EffectiveVlsMaxStock && VlsArmoryStock > 0 && EffectiveVlsRechargeGameSec > 0;
    internal bool IsAutoRepairing => IsPowered && _isAutoRepairing;
    internal CarrierPowerMode PowerMode => CarrierRules.ResolvePowerMode(CombatDroneCount, ReloadingDroneCount, IsVlsLoading, IsAutoRepairing);
    internal int RawPowerCost => CarrierRules.ComputeDynamicRawPowerCost(SaveData.Level, CombatDroneCount, ReloadingDroneCount, IsVlsLoading, IsAutoRepairing);
    internal int CurrentPowerCost => CarrierRules.ComputeDynamicPowerCost(SaveData.Level, SaveData.GetTech(CarrierTechType.Energy), CombatDroneCount, ReloadingDroneCount, IsVlsLoading, IsAutoRepairing);
    internal int StandbyPowerCost => CarrierRules.ComputeStandbyPowerCost(SaveData.Level, SaveData.GetTech(CarrierTechType.Energy));
    internal int PeakCombatPowerCost => CarrierRules.ComputePowerCost(SaveData.Level, SaveData.GetTech(CarrierTechType.Energy));
    internal float EffectiveDetectionRange => CarrierRules.ComputeDetectionRange(
        AircraftCarrierPlugin.DetectionRange != null ? AircraftCarrierPlugin.DetectionRange.Value : CarrierRules.BaseDetectionRange, FirepowerTechLv);
    internal float EffectiveDroneEngageRange => CarrierRules.ComputeDroneEngageRange(FirepowerTechLv);
    internal int EffectiveVlsMaxStock => CarrierRules.ComputeVlsMaxStock(SaveData.Level, FirepowerTechLv);
    internal int EffectiveVlsDamage => CarrierRules.ComputeVlsDamage(SaveData.Level, FirepowerTechLv);
    internal float EffectiveVlsRange => CarrierRules.ComputeVlsRange(SaveData.Level, FirepowerTechLv);
    internal int EffectiveVlsRechargeGameSec => CarrierRules.ComputeVlsRechargeGameSec(SaveData.Level, FirepowerTechLv);

    internal int VlsNextLoadMinutes
    {
        get
        {
            var maxTubes = EffectiveVlsMaxStock;
            var rechargeSec = EffectiveVlsRechargeGameSec;
            if (maxTubes <= 0 || rechargeSec <= 0) return 0;
            if (VlsTubeReady >= maxTubes || VlsArmoryStock <= 0) return 0;
            var remSec = Math.Max(0, rechargeSec - SaveData.VlsLoadAccSec);
            return Math.Max(1, (int)Math.Ceiling(remSec / 60.0));
        }
    }

    internal int ApplyArmorMitigation(int incomingDamage, float reduceRatio) =>
        CarrierRules.ApplyArmorMitigation(incomingDamage, reduceRatio, ref _armorDamageCarry);

    internal void ResetRepairHpAccumulator() => _repairHpAcc = 0f;

    internal int ConsumeRepairHpAccumulator(float deltaHp, int maxNeed)
    {
        _repairHpAcc += deltaHp;
        var whole = Math.Min((int)Math.Floor(_repairHpAcc), maxNeed);
        if (whole > 0) _repairHpAcc -= whole;
        return whole;
    }

    internal void Initialize()
    {
        CacheAnchors();
        _deckLights.Setup(IsPowered);
        if (!AllCarriers.Contains(this)) AllCarriers.Add(this);
        _init = true;
        TryActivateAtWorldPosition();
    }

    internal void BindLogicId(long logicId)
    {
        if (logicId == 0) return;
        LogicInstanceId = logicId;
        TryActivateAtWorldPosition();
        EnsurePowerRegistered();
        SyncDurability();
    }

    internal DroneUnit GetDrone(int padIndex) => padIndex >= 0 && padIndex < _drones.Length ? _drones[padIndex] : null;

    private void EnsurePowerRegistered()
    {
        if (_powerRegistered) return;
        var f = ResolveLogicFurniture();
        if (f == null) return;
        _powerRegistered = true;
        CarrierPowerArmorHooks.RegisterAndRefreshPower(this, f);
    }

    private void TryActivateAtWorldPosition()
    {
        var p = transform.position;
        if (p.sqrMagnitude < 0.01f) return;
        var newKey = $"{CarrierConfig.Id}#{Mathf.RoundToInt(p.x)},{Mathf.RoundToInt(p.z)}";

        if (!_fleetSpawned)
        {
            SaveKey = newKey;
            _fleetSpawned = true;
            SaveData.Normalize();
            SyncFleet();
            EnsurePowerRegistered();
            SyncDurability();
            AircraftCarrierPlugin.Trace($"[AC] carrier activated key={SaveKey} logicId={LogicInstanceId} Lv{SaveData.Level} pwr={CurrentPowerCost}");
            return;
        }

        if (newKey != SaveKey)
        {
            var slot = WorldGeneration.Key;
            var store = AircraftCarrierPlugin.SaveStore;
            if (store.TryGet(slot, SaveKey, out var oldData) && !store.TryGet(slot, newKey, out _))
            {
                var target = store.GetOrNew(slot, newKey);
                target.Level = oldData.Level;
                target.VlsTubeReady = oldData.VlsTubeReady;
                target.VlsLoadAccSec = oldData.VlsLoadAccSec;
                target.RepairParts = oldData.RepairParts;
                target.AutoRepairEnabled = oldData.AutoRepairEnabled;
                target.RepairPartFrac = oldData.RepairPartFrac;
                for (var t = 0; t < CarrierRules.TechTypeCount; t++) target.Techs[t] = oldData.Techs[t];
                for (var a = 0; a < CarrierRules.ArmorySlotCount; a++) target.Armory[a] = oldData.Armory[a];
                for (var i = 0; i < CarrierRules.MaxDronePads; i++) target.Drones[i] = oldData.Drones[i].Clone();
                store.Remove(slot, SaveKey);
                AircraftCarrierPlugin.SaveProgress();
                AircraftCarrierPlugin.Trace($"[AC] carrier relocated {SaveKey} -> {newKey}");
            }
            SaveKey = newKey;
        }
    }

    internal bool TryUpgradeCarrier(out string message)
    {
        var data = SaveData;
        var next = CarrierRules.GetNextTier(data.Level);
        if (next == null) { message = $"航母已达最高等级（Lv{CarrierRules.MaxCarrierLevel}）"; return false; }
        if (!CarrierInventory.TryConsume(next.UpgradeCost))
        {
            message = "材料不足，无法升阶";
            CarrierInventory.Pop(message);
            return false;
        }
        data.Level = next.Level;
        _lastFireGameSec = -999999;
        AircraftCarrierPlugin.SaveProgress();
        SyncFleet();
        SyncDurability();
        CarrierPowerArmorHooks.NotifyPowerGridChanged();
        message = $"航母升至 Lv{next.Level}！耐久上限 {EffectiveMaxHp} · 机位 {next.ActivePads} 架 · 功耗 {CurrentPowerCost}";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] carrier {SaveKey} upgraded -> Lv{next.Level} hp={EffectiveMaxHp} pwr={CurrentPowerCost}");
        return true;
    }

    internal bool TryUpgradeTech(CarrierTechType tech, out string message)
    {
        var data = SaveData;
        var curLv = data.GetTech(tech);
        if (curLv >= CarrierRules.MaxTechLevel) { message = $"{CarrierRules.TechName(tech)} 已达满级"; return false; }
        var nextLv = curLv + 1;
        var cost = CarrierMaterialsCatalog.GetTechUpgradeCost(tech, nextLv);
        if (!CarrierInventory.TryConsume(cost))
        {
            message = $"材料不足，无法研发 {CarrierRules.TechName(tech)} Lv{nextLv}";
            CarrierInventory.Pop(message);
            return false;
        }
        data.SetTech(tech, nextLv);
        AircraftCarrierPlugin.SaveProgress();
        if (tech == CarrierTechType.Armor) SyncDurability();
        else if (tech == CarrierTechType.Firepower)
        {
            for (var i = 0; i < _drones.Length; i++) _drones[i]?.RefreshAmmoStats(refill: false);
        }
        else if (tech == CarrierTechType.Energy) CarrierPowerArmorHooks.NotifyPowerGridChanged();

        message = $"{CarrierRules.TechName(tech)} 研发至 Lv{nextLv}！{CarrierRules.TechSummary(tech, nextLv)}";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] tech {tech} -> Lv{nextLv} key={SaveKey}");
        return true;
    }

    internal void ToggleAutoRepair(out string message)
    {
        var data = SaveData;
        data.AutoRepairEnabled = !data.AutoRepairEnabled;
        AircraftCarrierPlugin.SaveProgress();
        message = data.AutoRepairEnabled ? "自动维修已开启" : "自动维修已暂停";
        CarrierInventory.Pop(message);
    }

    internal bool TryUpgradeDroneAmmo(int padIndex, out string message)
    {
        var data = SaveData;
        var tier = CarrierRules.GetTier(data.Level);
        if (padIndex < 0 || padIndex >= tier.ActivePads) { message = "该机位尚未解锁"; return false; }
        var dData = data.GetDrone(padIndex);
        var ammo = dData.CurrentAmmo;
        var next = CarrierRules.GetNextAmmoSpec(ammo, dData.GetLevel(ammo));
        if (next == null) { message = $"{CarrierRules.AmmoName(ammo)} 已达满级（Lv5）"; return false; }
        if (!CarrierInventory.TryConsume(next.UpgradeCost))
        {
            message = "材料不足，无法升级该弹种";
            CarrierInventory.Pop(message);
            return false;
        }
        dData.SetLevel(ammo, next.Level);
        AircraftCarrierPlugin.SaveProgress();
        _drones[padIndex]?.RefreshAmmoStats(refill: false);
        message = $"#{padIndex + 1} 号机 {CarrierRules.AmmoName(ammo)} 升至 Lv{next.Level}";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] drone {padIndex + 1} {ammo} -> Lv{next.Level}");
        return true;
    }

    internal void SwitchDroneAmmo(int padIndex, AmmoType ammo)
    {
        var dData = SaveData.GetDrone(padIndex);
        if (dData.CurrentAmmo == ammo) return;
        var oldAmmo = dData.CurrentAmmo;
        var drone = _drones[padIndex];
        var leftover = drone != null ? drone.UnloadAllAmmo() : dData.AmmoLeft;
        if (leftover > 0) CarrierArmory.ReturnFromDrone(this, oldAmmo, leftover);
        dData.Ammo = (int)ammo;
        dData.AmmoLeft = 0;
        AircraftCarrierPlugin.SaveProgress();
        drone?.RefreshAmmoStats(refill: false);
        CarrierInventory.Pop($"#{padIndex + 1} 号机切换为 {CarrierRules.AmmoName(ammo)}");
    }

    internal void SyncFleet()
    {
        if (!_fleetSpawned) return;
        var tier = CarrierRules.GetTier(SaveData.Level);
        var droneTpl = CarrierModelSupply.DroneTemplate;
        if (droneTpl == null) return;

        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var pad = _padAnchors[i];
            var homePos = pad != null ? pad.position : transform.position + new Vector3(-2.03f + (i % 4) * 0.98f, 0.50f, i < 4 ? -0.36f : 0.36f);
            var homeRot = transform.rotation * Quaternion.Euler(0f, -90f, 0f);
            if (i < tier.ActivePads)
            {
                if (_drones[i] == null)
                {
                    var dgo = Object.Instantiate(droneTpl)?.TryCast<GameObject>();
                    if (dgo == null) continue;
                    dgo.name = $"AC_Drone_{i + 1:00}";
                    var unit = dgo.AddComponent<DroneUnit>();
                    unit.Init(this, i, homePos, homeRot);
                    _drones[i] = unit;
                }
                else _drones[i].SyncHome(homePos, homeRot);
            }
            else if (_drones[i] != null)
            {
                Object.Destroy(_drones[i].gameObject);
                _drones[i] = null;
            }
        }
    }

    public void Update()
    {
        if (!_init) return;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;

        TryActivateAtWorldPosition();
        if (!_fleetSpawned) return;

        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var d = _drones[i];
            if (d == null) continue;
            var pad = _padAnchors[i];
            if (pad != null) d.SyncHome(pad.position, transform.rotation * Quaternion.Euler(0f, -90f, 0f));
        }

        _powerCheckCd -= Time.unscaledDeltaTime;
        if (_powerCheckCd <= 0f)
        {
            _powerCheckCd = 0.4f;
            EnsurePowerRegistered();
            var nextPowered = CarrierPowerArmorHooks.IsCarrierPowered(this);
            if (nextPowered != IsPowered)
            {
                IsPowered = nextPowered;
                AircraftCarrierPlugin.Trace($"[AC] power state -> powered={IsPowered} ({CarrierPowerArmorHooks.DescribePowerState(this)})");
            }
        }

        _durCheckCd -= Time.unscaledDeltaTime;
        if (_durCheckCd <= 0f) { _durCheckCd = 1.5f; SyncDurability(); }

        _lightCheckCd -= Time.unscaledDeltaTime;
        if (_lightCheckCd <= 0f) { _lightCheckCd = 0.6f; _deckLights.UpdateLights(IsPowered); }

        if (_saveDirty) { _saveFlushCd -= Time.unscaledDeltaTime; if (_saveFlushCd <= 0f) { _saveDirty = false; AircraftCarrierPlugin.SaveProgress(); } }

        if (IsPowered)
        {
            TickVls(Time.deltaTime);
            _isAutoRepairing = CarrierRepairBay.TickAutoRepair(this, Time.deltaTime, isPowered: true);
        }
        else _isAutoRepairing = false;

        _powerRefreshCd = Mathf.Max(0f, _powerRefreshCd - Time.unscaledDeltaTime);
        var livePwr = CurrentPowerCost;
        if (livePwr != _lastPushedPowerCost && _powerRefreshCd <= 0f)
        {
            _lastPushedPowerCost = livePwr;
            _powerRefreshCd = 0.8f;
            CarrierPowerArmorHooks.NotifyPowerGridChanged();
        }
    }

    internal void GetLiveDurability(out int cur, out int max) => CarrierRepairBay.GetLiveDurability(this, out cur, out max);
    internal void SyncDurability() => CarrierRepairBay.SyncDurability(this);

    internal Furniture ResolveLogicFurniture()
    {
        if (!BaseSingleton<BattleLogicWorld>.IsInstanceCreated) return null;
        var all = BaseSingleton<BattleLogicWorld>.Instance?._AgentManager?.GetAllAgent();
        if (all == null) return null;

        Furniture nearest = null;
        var bestD2 = 6.25f;
        var myPos = transform.position;
        var tcType = Il2CppType.From(typeof(TransformComponent));

        for (var i = 0; i < all.Count; i++)
        {
            var a = all[i];
            if (a == null || a.IsDead) continue;
            var f = a.TryCast<Furniture>();
            if (f == null || f.AgentConfigId != CarrierConfig.Id) continue;
            if (LogicInstanceId != 0 && f.InstanceId == LogicInstanceId) return f;

            var dict = f.agentComponentDictionary;
            if (dict == null || !dict.TryGetValue(tcType, out var raw)) continue;
            var tc = raw?.TryCast<TransformComponent>();
            if (tc == null) continue;
            var dx = tc.Position.x - myPos.x;
            var dz = tc.Position.z - myPos.z;
            var d2 = dx * dx + dz * dz;
            if (d2 < bestD2) { bestD2 = d2; nearest = f; }
        }

        if (nearest != null && LogicInstanceId == 0) LogicInstanceId = nearest.InstanceId;
        return nearest;
    }

    internal static FurnitureDurabilityComponent GetDurabilityComponent(Furniture f)
    {
        if (f == null) return null;
        var dict = f.agentComponentDictionary;
        if (dict == null) return null;
        return dict.TryGetValue(Il2CppType.From(typeof(FurnitureDurabilityComponent)), out var raw)
            ? raw?.TryCast<FurnitureDurabilityComponent>() : null;
    }

    private int ReadGameTotalSeconds(float dt)
    {
        try
        {
            if (BaseSingleton<BattleLogicWorld>.IsInstanceCreated)
            {
                var tm = BaseSingleton<BattleLogicWorld>.Instance?._GameTimeManager;
                if (tm != null) return tm.GetTotalSeconds();
            }
        }
        catch { }
        _fallbackGameSec += dt * 36f;
        return (int)_fallbackGameSec;
    }

    private void TickVls(float dt)
    {
        if (AircraftCarrierPlugin.VlsEnabled != null && !AircraftCarrierPlugin.VlsEnabled.Value) return;
        var tier = CarrierRules.GetTier(SaveData.Level);
        var maxTubes = EffectiveVlsMaxStock;
        if (tier.VlsSalvoCount <= 0 || maxTubes <= 0) return;

        var rechargeSec = EffectiveVlsRechargeGameSec;
        var nowSec = ReadGameTotalSeconds(dt);
        if (_lastGameSec < 0) { _lastGameSec = nowSec; return; }
        var deltaGameSec = nowSec - _lastGameSec;
        if (deltaGameSec > 0)
        {
            _lastGameSec = nowSec;
            if (SaveData.VlsTubeReady < maxTubes && VlsArmoryStock > 0 && rechargeSec > 0)
            {
                SaveData.VlsLoadAccSec += deltaGameSec;
                while (SaveData.VlsLoadAccSec >= rechargeSec && SaveData.VlsTubeReady < maxTubes && VlsArmoryStock > 0)
                {
                    if (!CarrierArmory.TryLoadMissileToTube(this)) break;
                    SaveData.VlsLoadAccSec -= rechargeSec;
                }
                if (SaveData.VlsTubeReady >= maxTubes || VlsArmoryStock <= 0) SaveData.VlsLoadAccSec = 0;
                MarkSaveDirty();
            }
            else if (SaveData.VlsLoadAccSec != 0) SaveData.VlsLoadAccSec = 0;
        }
        else if (deltaGameSec < 0) _lastGameSec = nowSec;

        if (_vlsRealCd > 0f) _vlsRealCd = Mathf.Max(0f, _vlsRealCd - Time.unscaledDeltaTime);
        if (VlsTubeReady <= 0 || _vlsRealCd > 0f) return;
        if (nowSec - _lastFireGameSec < tier.VlsFireIntervalGameSec) return;

        _scanCd -= dt;
        if (_scanCd > 0f) return;
        _scanCd = 0.6f;

        var target = CarrierWorldCache.FindNearest(transform.position, EffectiveVlsRange, out var targetPos);
        if (target == null) return;
        if (!CarrierArmory.TryConsumeMissile(this)) return;
        _lastFireGameSec = nowSec;
        _vlsRealCd = 12f;

        var muzzlePos = _vlsMuzzles.Count > 0
            ? _vlsMuzzles[_vlsMuzzleIdx++ % _vlsMuzzles.Count].position
            : transform.position + new Vector3(0.46f, 0.55f, 0.58f);
        VlsMissileFx.Launch(muzzlePos, target, targetPos, EffectiveVlsDamage, tier.VlsRadius);
    }

    private void CacheAnchors()
    {
        _vlsMuzzles.Clear();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_") && int.TryParse(t.name.Substring(4), out var idx)
                && idx >= 1 && idx <= CarrierRules.MaxDronePads)
                _padAnchors[idx - 1] = t;
            else if (t.name.StartsWith("VlsMuzzle_")) _vlsMuzzles.Add(t);
            else _deckLights.BindAnchor(t);
        }
    }

    internal void MarkSaveDirty() { if (!_saveDirty) { _saveDirty = true; _saveFlushCd = 8f; } }

    public void OnDestroy()
    {
        if (_saveDirty) { _saveDirty = false; AircraftCarrierPlugin.SaveProgress(); }
        AllCarriers.Remove(this);
        for (var i = 0; i < _drones.Length; i++)
        {
            if (_drones[i] != null) Object.Destroy(_drones[i].gameObject);
            _drones[i] = null;
        }
    }
}
