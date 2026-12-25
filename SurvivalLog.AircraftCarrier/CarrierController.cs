using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.Battle.Show;
using Il2CppInterop.Runtime;
using SurvivalLog.ModShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>挂在每台航空母舰实例上的总控组件：管理存档进度、8 架无人机编队与按游戏时钟恢复的 VLS 战略垂发导弹。</summary>
internal sealed class CarrierController : MonoBehaviour
{
    internal static readonly List<CarrierController> AllCarriers = new();

    internal long LogicInstanceId { get; private set; }
    internal string SaveKey { get; private set; } = $"{CarrierConfig.Id}#pending";
    internal CarrierSaveData SaveData => AircraftCarrierPlugin.SaveStore.GetOrNew(WorldGeneration.Key, SaveKey);

    private readonly Transform[] _padAnchors = new Transform[CarrierRules.MaxDronePads];
    private readonly List<Transform> _vlsMuzzles = new();
    private readonly DroneUnit[] _drones = new DroneUnit[CarrierRules.MaxDronePads];
    private Transform _spotFwdTr, _spotFwdTgt, _spotAftTr, _spotAftTgt;
    private Light _spotFwdLight, _spotAftLight;
    private int _vlsMuzzleIdx, _lastGameSec = -1, _lastFireGameSec = -999999;
    private float _fallbackGameSec, _scanCd = 1.0f, _durCheckCd = 0.25f, _lightCheckCd, _vlsRealCd, _saveFlushCd;
    private bool _init, _fleetSpawned, _lightsBuilt, _saveDirty;

    public CarrierController(IntPtr p) : base(p) { }
    public CarrierController() { }

    internal int VlsTubeReady => SaveData.VlsTubeReady;
    internal int VlsArmoryStock => SaveData.GetArmory(ArmorySlot.Missile);
    internal int VlsStock => VlsArmoryStock;
    internal bool IsUnlimitedAmmo => AircraftCarrierPlugin.AmmoConsumeEnabled != null && !AircraftCarrierPlugin.AmmoConsumeEnabled.Value;

    internal int VlsNextLoadMinutes
    {
        get
        {
            var tier = CarrierRules.GetTier(SaveData.Level);
            if (tier.VlsMaxStock <= 0 || tier.VlsRechargeGameSec <= 0) return 0;
            if (VlsTubeReady >= tier.VlsMaxStock || VlsArmoryStock <= 0) return 0;
            var remSec = Math.Max(0, tier.VlsRechargeGameSec - SaveData.VlsLoadAccSec);
            return Math.Max(1, (int)Math.Ceiling(remSec / 60.0));
        }
    }

    internal void Initialize()
    {
        CacheAnchors();
        SetupNightLights();
        if (!AllCarriers.Contains(this)) AllCarriers.Add(this);
        _init = true;
        TryActivateAtWorldPosition();
    }

    internal void BindLogicId(long logicId)
    {
        if (logicId == 0) return;
        LogicInstanceId = logicId;
        TryActivateAtWorldPosition();
        SyncDurability();
    }

    internal DroneUnit GetDrone(int padIndex) => padIndex >= 0 && padIndex < _drones.Length ? _drones[padIndex] : null;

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
            SyncDurability();
            AircraftCarrierPlugin.Trace($"[AC] carrier activated key={SaveKey} logicId={LogicInstanceId} pos={p} vls={VlsStock}");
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
                for (var a = 0; a < CarrierRules.ArmorySlotCount; a++)
                    target.Armory[a] = oldData.Armory[a];
                for (var i = 0; i < CarrierRules.MaxDronePads; i++)
                    target.Drones[i] = oldData.Drones[i].Clone();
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
        if (next == null) { message = "航母已达最高等级（Lv3）"; return false; }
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
        message = $"航母升至 Lv{next.Level}！耐久上限 {next.MaxHp} · 已启用 {next.ActivePads} 架无人机";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] carrier {SaveKey} upgraded -> Lv{next.Level} hp={next.MaxHp}");
        return true;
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

        // 每 1.5s 校验一次真实耐久，防止游戏「工事加固对账」延迟把 Lv2/Lv3 上限钳回 6000
        _durCheckCd -= Time.unscaledDeltaTime;
        if (_durCheckCd <= 0f) { _durCheckCd = 1.5f; SyncDurability(); }

        // 自动感应昼夜环境光：夜晚开启甲板探照光影，白天自动柔和收暗不发白
        _lightCheckCd -= Time.unscaledDeltaTime;
        if (_lightCheckCd <= 0f) { _lightCheckCd = 0.6f; UpdateDeckFloodLights(); }

        if (_saveDirty) { _saveFlushCd -= Time.unscaledDeltaTime; if (_saveFlushCd <= 0f) { _saveDirty = false; AircraftCarrierPlugin.SaveProgress(); } }

        TickVls(Time.deltaTime);
    }

    internal void GetLiveDurability(out int cur, out int max)
    {
        var tierMax = CarrierRules.GetTier(SaveData.Level).MaxHp;
        cur = tierMax; max = tierMax;
        try
        {
            var dur = GetDurabilityComponent(ResolveLogicFurniture());
            if (dur != null && dur.MaxDurability > 0) { cur = dur.CurrentDurability; max = dur.MaxDurability; }
        }
        catch { }
    }

    internal void SyncDurability()
    {
        try
        {
            var f = ResolveLogicFurniture();
            var dur = GetDurabilityComponent(f);
            if (f == null || dur == null) return;

            var wantMax = CarrierRules.GetTier(SaveData.Level).MaxHp;
            // 同步对齐官方配置表的 FurnitureHPMax，使官方「工事加固对账」认可高阶上限不再钳回 6000
            SyncConfigHpCeiling(wantMax);

            var oldMax = dur.MaxDurability;
            var oldCur = dur.CurrentDurability;
            if (oldMax == wantMax) return;

            var delta = Math.Max(0, wantMax - oldMax);
            var newCur = oldMax <= 0 ? wantMax : Math.Clamp(oldCur + delta, 1, wantMax);
            dur.SetMaxDurability(wantMax);
            dur.SetCurrentDurability(newCur);

            try { dur.CheckAndNotifyHeadBarVisibility(); } catch { }
            try
            {
                if (BaseSingleton<BattleShowWorld>.IsInstanceCreated)
                {
                    var amm = BaseSingleton<BattleShowWorld>.Instance?._AgentModelManager;
                    var model = amm?.GetAgentModel(f.ShowInstanceId) ?? amm?.GetAgentModelByLogicInstanceId(f.InstanceId);
                    model?.Furniture_ShowHeadBar(newCur, wantMax, dur.HeadBarShieldValue);
                }
            }
            catch { }

            AircraftCarrierPlugin.Trace($"[AC] durability synced {oldCur}/{oldMax} -> {newCur}/{wantMax} (Lv{SaveData.Level} id={f.InstanceId})");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] SyncDurability: " + e.Message); }
    }

    private static void SyncConfigHpCeiling(int wantMax)
    {
        try
        {
            var dict = BagTable.Cm()?._Config_Furniture_Dict;
            if (dict == null || !dict.TryGetValue(CarrierConfig.Id, out var cfg) || cfg == null) return;
            var top = wantMax;
            for (var i = 0; i < AllCarriers.Count; i++)
            {
                var c = AllCarriers[i];
                if (c == null) continue;
                var hp = CarrierRules.GetTier(c.SaveData.Level).MaxHp;
                if (hp > top) top = hp;
            }
            if (cfg.FurnitureHPMax < top) { cfg.FurnitureHPMax = top; cfg.FurnitureHP = top; }
        }
        catch { }
    }

    private void SetupNightLights()
    {
        if (_lightsBuilt) return;
        _lightsBuilt = true;
        static Light AddSpot(Transform anchor, Transform target, Color color, float angle, float inner, float range, float intensity)
        {
            if (anchor == null || target == null) return null;
            anchor.LookAt(target.position);
            var l = anchor.GetComponent<Light>();
            if (l == null) l = anchor.gameObject.AddComponent<Light>();
            l.type = UnityEngine.LightType.Spot;
            l.color = color;
            l.spotAngle = angle;
            l.innerSpotAngle = inner;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }
        // 纯真实 Unity 聚光灯打在干净舰体与甲板上，自然出光影层次，绝不贴假灯泡/灯带
        _spotFwdLight = AddSpot(_spotFwdTr, _spotFwdTgt, new Color(1.0f, 0.96f, 0.90f), 92f, 46f, 6.8f, 3.8f);
        _spotAftLight = AddSpot(_spotAftTr, _spotAftTgt, new Color(1.0f, 0.92f, 0.80f), 86f, 42f, 5.6f, 3.0f);
        UpdateDeckFloodLights();
    }

    private void UpdateDeckFloodLights()
    {
        if (_spotFwdLight == null && _spotAftLight == null) return;
        var amb = Mathf.Max(RenderSettings.ambientLight.grayscale, RenderSettings.ambientSkyColor.grayscale);
        var sunInt = RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f;
        var daylight = Mathf.Clamp01(Mathf.Max(amb * 1.25f, sunInt * 0.55f));
        var mul = Mathf.Lerp(1.05f, 0.12f, daylight);
        if (_spotFwdLight != null)
        {
            if (_spotFwdTr != null && _spotFwdTgt != null) _spotFwdTr.LookAt(_spotFwdTgt.position);
            _spotFwdLight.intensity = 3.8f * mul;
        }
        if (_spotAftLight != null)
        {
            if (_spotAftTr != null && _spotAftTgt != null) _spotAftTr.LookAt(_spotAftTgt.position);
            _spotAftLight.intensity = 3.0f * mul;
        }
    }

    private Furniture ResolveLogicFurniture()
    {
        if (!BaseSingleton<BattleLogicWorld>.IsInstanceCreated) return null;
        var all = BaseSingleton<BattleLogicWorld>.Instance?._AgentManager?.GetAllAgent();
        if (all == null) return null;

        Furniture nearest = null;
        var bestD2 = 6.25f; // 2.5m 半径内最近匹配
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

    private static FurnitureDurabilityComponent GetDurabilityComponent(Furniture f)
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
        if (tier.VlsSalvoCount <= 0 || tier.VlsMaxStock <= 0) return;

        var nowSec = ReadGameTotalSeconds(dt);
        if (_lastGameSec < 0) { _lastGameSec = nowSec; return; }
        var deltaGameSec = nowSec - _lastGameSec;
        if (deltaGameSec > 0)
        {
            _lastGameSec = nowSec;
            if (SaveData.VlsTubeReady < tier.VlsMaxStock && VlsArmoryStock > 0 && tier.VlsRechargeGameSec > 0)
            {
                SaveData.VlsLoadAccSec += deltaGameSec;
                while (SaveData.VlsLoadAccSec >= tier.VlsRechargeGameSec
                       && SaveData.VlsTubeReady < tier.VlsMaxStock
                       && VlsArmoryStock > 0)
                {
                    if (!CarrierArmory.TryLoadMissileToTube(this)) break;
                    SaveData.VlsLoadAccSec -= tier.VlsRechargeGameSec;
                }
                if (SaveData.VlsTubeReady >= tier.VlsMaxStock || VlsArmoryStock <= 0)
                    SaveData.VlsLoadAccSec = 0;
                MarkSaveDirty();
            }
            else if (SaveData.VlsLoadAccSec != 0)
            {
                SaveData.VlsLoadAccSec = 0;
            }
        }
        else if (deltaGameSec < 0) _lastGameSec = nowSec;

        if (_vlsRealCd > 0f) _vlsRealCd = Mathf.Max(0f, _vlsRealCd - Time.unscaledDeltaTime);
        if (VlsTubeReady <= 0 || _vlsRealCd > 0f) return;
        if (nowSec - _lastFireGameSec < tier.VlsFireIntervalGameSec) return;

        _scanCd -= dt;
        if (_scanCd > 0f) return;
        _scanCd = 0.6f;

        var target = CarrierWorldCache.FindNearest(transform.position, tier.VlsRange, out var targetPos);
        if (target == null) return;

        if (!CarrierArmory.TryConsumeMissile(this)) return;
        _lastFireGameSec = nowSec;
        _vlsRealCd = 12f;

        var muzzlePos = _vlsMuzzles.Count > 0
            ? _vlsMuzzles[_vlsMuzzleIdx++ % _vlsMuzzles.Count].position
            : transform.position + new Vector3(0.46f, 0.55f, 0.58f);
        VlsMissileFx.Launch(muzzlePos, target, targetPos, tier.VlsDamage, tier.VlsRadius);
    }

    private void CacheAnchors()
    {
        _vlsMuzzles.Clear();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Pad_") && int.TryParse(t.name.Substring(4), out var idx)
                && idx >= 1 && idx <= CarrierRules.MaxDronePads)
                _padAnchors[idx - 1] = t;
            else if (t.name.StartsWith("VlsMuzzle_"))
                _vlsMuzzles.Add(t);
            else if (t.name == "Light_DeckSpotFwd")        _spotFwdTr = t;
            else if (t.name == "Light_DeckSpotFwd_Target") _spotFwdTgt = t;
            else if (t.name == "Light_DeckSpotAft")        _spotAftTr = t;
            else if (t.name == "Light_DeckSpotAft_Target") _spotAftTgt = t;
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
