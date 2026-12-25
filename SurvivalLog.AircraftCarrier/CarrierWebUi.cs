using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using GameCore.HotUpdate;
using GameCore.HotUpdate.ReduxUI;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>Vuplex WebView 指挥台桥接：幂等注入 DroneHub 风格浮层，消息入队后在主帧串行处理。</summary>
internal static class CarrierWebUi
{
    private const string MsgPrefix = "__ACUI__:";
    private const string JsResource = "SurvivalLog.AircraftCarrier.carrier_panel.js";

    private static readonly ConcurrentQueue<string> CmdQueue = new();
    private static string _panelJs;
    private static CarrierController _activeCarrier;
    private static int _selectedPad = -1;
    private static bool _open;
    private static float _pushAcc;
    private static IntPtr _lastWebPtr;
    private static bool _injected;

    internal static bool IsOpen => _open;

    internal static void OpenCarrier(CarrierController carrier)
    {
        if (carrier == null) return;
        _activeCarrier = carrier;
        _selectedPad = -1;
        _open = true;
        _pushAcc = 99f;
        PushNow();
    }

    internal static void OpenDrone(CarrierController carrier, int padIndex)
    {
        if (carrier == null) return;
        _activeCarrier = carrier;
        _selectedPad = Mathf.Clamp(padIndex, 0, CarrierRules.MaxDronePads - 1);
        _open = true;
        _pushAcc = 99f;
        PushNow();
    }

    internal static void Close()
    {
        _open = false;
        _selectedPad = -1;
        ExecJs("if(window.__AcRender)window.__AcRender({open:false});");
    }

    internal static void Tick()
    {
        var drained = 0;
        while (drained++ < 8 && CmdQueue.TryDequeue(out var raw))
            HandleCommand(raw);

        if (!_open) return;
        if (_activeCarrier == null) { Close(); return; }

        _pushAcc += Time.unscaledDeltaTime;
        if (_pushAcc >= 0.25f)
        {
            _pushAcc = 0f;
            PushNow();
        }
    }

    private static void HandleCommand(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var cmd = root.TryGetProperty("cmd", out var cProp) ? cProp.GetString() : "";
            switch (cmd)
            {
                case "close":
                    Close();
                    break;
                case "view_carrier":
                    _selectedPad = -1;
                    PushNow();
                    break;
                case "view_drone":
                    if (root.TryGetProperty("pad", out var pProp))
                    {
                        _selectedPad = Mathf.Clamp(pProp.GetInt32(), 0, CarrierRules.MaxDronePads - 1);
                        PushNow();
                    }
                    break;
                case "upgrade_carrier":
                    if (_activeCarrier != null)
                    {
                        _activeCarrier.TryUpgradeCarrier(out _);
                        PushNow();
                    }
                    break;
                case "switch_ammo":
                    if (_activeCarrier != null && _selectedPad >= 0 && root.TryGetProperty("ammo", out var aProp))
                    {
                        _activeCarrier.SwitchDroneAmmo(_selectedPad, (AmmoType)Mathf.Clamp(aProp.GetInt32(), 0, 2));
                        PushNow();
                    }
                    break;
                case "upgrade_ammo":
                    if (_activeCarrier != null && _selectedPad >= 0)
                    {
                        _activeCarrier.TryUpgradeDroneAmmo(_selectedPad, out _);
                        PushNow();
                    }
                    break;
            }
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] WebUI cmd: " + e.Message);
        }
    }

    private static void PushNow()
    {
        if (!_open || _activeCarrier == null) return;
        var web = GetWebView();
        if (web == null) return;
        EnsureInjected(web);
        var json = BuildSnapshotJson();
        try { web.ExecuteJavaScript($"if(window.__AcRender)window.__AcRender({json});"); }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] WebUI push: " + e.Message); }
    }

    private static void ExecJs(string js)
    {
        var web = GetWebView();
        if (web == null) return;
        try { web.ExecuteJavaScript(js); }
        catch { }
    }

    private static void EnsureInjected(Vuplex.WebView.IWebView web)
    {
        var ptr = IntPtr.Zero;
        try { ptr = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)web).Pointer; } catch { }
        if (_injected && ptr != IntPtr.Zero && ptr == _lastWebPtr) return;
        _panelJs ??= LoadEmbeddedJs();
        if (string.IsNullOrEmpty(_panelJs)) return;
        try
        {
            web.ExecuteJavaScript(_panelJs);
            _lastWebPtr = ptr;
            _injected = true;
            AircraftCarrierPlugin.Trace("[AC] WebUI panel.js injected");
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] WebUI inject: " + e.Message);
        }
    }

    private static Vuplex.WebView.IWebView GetWebView()
    {
        try
        {
            if (!BaseSingleton<ReduxUISystem>.IsInstanceCreated) return null;
            return BaseSingleton<ReduxUISystem>.Instance?.GetWebUILayer()?.canvasWebViewPrefab?.WebView;
        }
        catch { return null; }
    }

    private static string LoadEmbeddedJs()
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(JsResource);
            if (s == null) return null;
            using var sr = new StreamReader(s);
            return sr.ReadToEnd();
        }
        catch { return null; }
    }

    private static string BuildSnapshotJson()
    {
        var data = _activeCarrier.SaveData;
        var tier = CarrierRules.GetTier(data.Level);
        var nextTier = CarrierRules.GetNextTier(data.Level);

        var pads = new List<object>(CarrierRules.MaxDronePads);
        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var unlocked = i < tier.ActivePads;
            var d = _activeCarrier.GetDrone(i);
            var dd = data.GetDrone(i);
            var ammo = dd.CurrentAmmo;
            pads.Add(new
            {
                idx = i,
                unlocked,
                reqLv = i < 4 ? 2 : 3,
                state = d != null ? DroneUnit.StateText(d.State) : "甲板待命",
                ammoName = CarrierRules.AmmoName(ammo),
                ammoLv = dd.GetLevel(ammo),
                ammoLeft = d != null ? d.AmmoLeft : 0,
                maxAmmo = d != null ? d.MaxAmmo : CarrierRules.GetAmmoSpec(ammo, dd.GetLevel(ammo)).MaxAmmo
            });
        }

        object droneObj = null;
        if (_selectedPad >= 0)
        {
            var dd = data.GetDrone(_selectedPad);
            var d = _activeCarrier.GetDrone(_selectedPad);
            var ammo = dd.CurrentAmmo;
            var lv = dd.GetLevel(ammo);
            var spec = CarrierRules.GetAmmoSpec(ammo, lv);
            var next = CarrierRules.GetNextAmmoSpec(ammo, lv);
            var branches = new List<object>(3);
            for (var b = 0; b < 3; b++)
            {
                var bt = (AmmoType)b;
                branches.Add(new { type = b, name = CarrierRules.AmmoName(bt), lv = dd.GetLevel(bt) });
            }
            droneObj = new
            {
                pad = _selectedPad,
                state = d != null ? DroneUnit.StateText(d.State) : "甲板待命",
                ammo = (int)ammo,
                ammoLv = lv,
                ammoLeft = d != null ? d.AmmoLeft : spec.MaxAmmo,
                maxAmmo = spec.MaxAmmo,
                dmg = spec.Damage,
                burnDps = spec.BurnDps,
                radius = spec.Radius,
                interval = spec.FireInterval,
                reload = spec.ReloadSeconds,
                maxed = next == null,
                canUpgrade = next != null && CarrierInventory.CanAfford(next.UpgradeCost),
                nextDmg = next?.Damage ?? spec.Damage,
                nextBurnDps = next?.BurnDps ?? spec.BurnDps,
                nextRadius = next?.Radius ?? spec.Radius,
                nextInterval = next?.FireInterval ?? spec.FireInterval,
                nextMaxAmmo = next?.MaxAmmo ?? spec.MaxAmmo,
                nextReload = next?.ReloadSeconds ?? spec.ReloadSeconds,
                costs = BuildCostList(next?.UpgradeCost),
                branches
            };
        }

        return JsonSerializer.Serialize(new
        {
            open = true,
            view = _selectedPad >= 0 ? "drone" : "carrier",
            level = tier.Level,
            maxLevel = CarrierRules.MaxCarrierLevel,
            maxHp = tier.MaxHp,
            activePads = tier.ActivePads,
            vlsCount = tier.VlsSalvoCount,
            vlsDmg = tier.VlsDamage,
            vlsRange = tier.VlsRange,
            maxed = nextTier == null,
            canUpgrade = nextTier != null && CarrierInventory.CanAfford(nextTier.UpgradeCost),
            costs = BuildCostList(nextTier?.UpgradeCost),
            pads,
            drone = droneObj
        });
    }

    private static List<object> BuildCostList(CostItem[] cost)
    {
        var list = new List<object>();
        if (cost == null) return list;
        var req = CarrierRules.ToCostDict(cost);
        foreach (var kv in req)
            list.Add(new { id = kv.Key, name = CarrierInventory.GetName(kv.Key), have = CarrierInventory.GetCount(kv.Key), need = kv.Value });
        return list;
    }

    [HarmonyPatch]
    private static class WebMessageBridgePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(Vuplex.WebView.Internal.BaseWebView), "HandleMessageEmitted", new[] { typeof(string) });

        private static bool Prefix(string __0)
        {
            if (string.IsNullOrEmpty(__0)) return true;
            if (__0.StartsWith(MsgPrefix, StringComparison.Ordinal))
            {
                CmdQueue.Enqueue(__0.Substring(MsgPrefix.Length));
                return false;
            }
            if (__0.Length >= 2 && __0[0] == '1' && __0[1] == '\x1E')
                _injected = false; // Root 文档重载后重新注入
            return true;
        }
    }
}
