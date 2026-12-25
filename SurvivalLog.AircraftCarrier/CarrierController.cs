using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>挂在每台航空母舰实例上的总控组件：管理存档进度、6 个机位无人机编队与 VLS 垂发导弹。</summary>
internal sealed class CarrierController : MonoBehaviour
{
    internal static readonly List<CarrierController> AllCarriers = new();

    internal string SaveKey { get; private set; }
    internal CarrierSaveData SaveData => AircraftCarrierPlugin.SaveStore.GetOrNew(WorldGeneration.Key, SaveKey);

    private readonly Transform[] _padAnchors = new Transform[CarrierRules.MaxDronePads];
    private readonly List<Transform> _vlsMuzzles = new();
    private readonly DroneUnit[] _drones = new DroneUnit[CarrierRules.MaxDronePads];

    private float _vlsCd = 2.0f;
    private int _pendingSalvo;
    private float _salvoTimer;
    private int _vlsMuzzleIdx;
    private bool _init;

    public CarrierController(IntPtr p) : base(p) { }
    public CarrierController() { }

    internal void Initialize()
    {
        var p = transform.position;
        SaveKey = $"{CarrierConfig.Id}#{Mathf.RoundToInt(p.x)},{Mathf.RoundToInt(p.z)}";
        CacheAnchors();
        if (!AllCarriers.Contains(this)) AllCarriers.Add(this);
        SyncFleet();
        _init = true;
    }

    internal void BindSaveKey(string key)
    {
        if (string.IsNullOrEmpty(key) || key == SaveKey) return;
        SaveKey = key;
        SyncFleet();
    }

    internal DroneUnit GetDrone(int padIndex)
    {
        if (padIndex < 0 || padIndex >= _drones.Length) return null;
        return _drones[padIndex];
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
        AircraftCarrierPlugin.SaveProgress();
        SyncFleet();
        message = $"航母升至 Lv{next.Level}！已启用 {next.ActivePads} 架无人机";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] carrier {SaveKey} upgraded -> Lv{next.Level}");
        return true;
    }

    internal bool TryUpgradeDroneAmmo(int padIndex, out string message)
    {
        var data = SaveData;
        var tier = CarrierRules.GetTier(data.Level);
        if (padIndex < 0 || padIndex >= tier.ActivePads)
        {
            message = "该机位尚未解锁";
            return false;
        }
        var dData = data.GetDrone(padIndex);
        var ammo = dData.CurrentAmmo;
        var next = CarrierRules.GetNextAmmoSpec(ammo, dData.GetLevel(ammo));
        if (next == null)
        {
            message = $"{CarrierRules.AmmoName(ammo)} 已达满级（Lv5）";
            return false;
        }
        if (!CarrierInventory.TryConsume(next.UpgradeCost))
        {
            message = "材料不足，无法升级该弹种";
            CarrierInventory.Pop(message);
            return false;
        }
        dData.SetLevel(ammo, next.Level);
        AircraftCarrierPlugin.SaveProgress();
        _drones[padIndex]?.RefreshAmmoStats(refill: true);
        message = $"#{padIndex + 1} 号机 {CarrierRules.AmmoName(ammo)} 升至 Lv{next.Level}";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] drone {padIndex + 1} {ammo} -> Lv{next.Level}");
        return true;
    }

    internal void SwitchDroneAmmo(int padIndex, AmmoType ammo)
    {
        var dData = SaveData.GetDrone(padIndex);
        if (dData.CurrentAmmo == ammo) return;
        dData.Ammo = (int)ammo;
        AircraftCarrierPlugin.SaveProgress();
        _drones[padIndex]?.RefreshAmmoStats(refill: true);
        CarrierInventory.Pop($"#{padIndex + 1} 号机切换为 {CarrierRules.AmmoName(ammo)}");
    }

    internal void SyncFleet()
    {
        var tier = CarrierRules.GetTier(SaveData.Level);
        var droneTpl = CarrierModelSupply.DroneTemplate;
        if (droneTpl == null) return;

        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var pad = _padAnchors[i];
            var homePos = pad != null ? pad.position : transform.position + new Vector3(-1f + (i % 3) * 0.54f, 0.85f, i < 3 ? -0.33f : 0.37f);
            var homeRot = transform.rotation * Quaternion.Euler(0f, -90f, 0f);
            if (i < tier.ActivePads)
            {
                if (_drones[i] == null)
                {
                    var dgo = Object.Instantiate(droneTpl)?.TryCast<GameObject>();
                    if (dgo == null) continue;
                    dgo.name = $"AC_Drone_{i + 1:02d}";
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

        // 实时同步搬动后的停机位坐标
        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var d = _drones[i];
            if (d == null) continue;
            var pad = _padAnchors[i];
            if (pad != null) d.SyncHome(pad.position, transform.rotation * Quaternion.Euler(0f, -90f, 0f));
        }

        TickVls(Time.deltaTime);
    }

    private void TickVls(float dt)
    {
        if (AircraftCarrierPlugin.VlsEnabled != null && !AircraftCarrierPlugin.VlsEnabled.Value) return;
        var tier = CarrierRules.GetTier(SaveData.Level);
        if (tier.VlsSalvoCount <= 0) return;

        if (_pendingSalvo > 0)
        {
            _salvoTimer -= dt;
            if (_salvoTimer <= 0f)
            {
                _salvoTimer = 0.25f;
                FireOneVls(tier);
                _pendingSalvo--;
            }
            return;
        }

        _vlsCd -= dt;
        if (_vlsCd > 0f) return;
        var target = CarrierWorldCache.FindNearest(transform.position, tier.VlsRange, out _);
        if (target == null) { _vlsCd = 0.6f; return; }
        _pendingSalvo = tier.VlsSalvoCount;
        _salvoTimer = 0f;
        _vlsCd = tier.VlsCooldown;
    }

    private void FireOneVls(CarrierTierSpec tier)
    {
        var target = CarrierWorldCache.FindNearest(transform.position, tier.VlsRange, out var targetPos);
        if (target == null) return;
        var muzzlePos = _vlsMuzzles.Count > 0
            ? _vlsMuzzles[_vlsMuzzleIdx++ % _vlsMuzzles.Count].position
            : transform.position + new Vector3(0.85f, 0.90f, -0.18f);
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
        }
    }

    public void OnDestroy()
    {
        AllCarriers.Remove(this);
        for (var i = 0; i < _drones.Length; i++)
        {
            if (_drones[i] != null) Object.Destroy(_drones[i].gameObject);
            _drones[i] = null;
        }
    }
}
