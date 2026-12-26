using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GameCore.HotUpdate;
using GameCore.HotUpdate.ReduxUI;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>Vuplex WebView 指挥台桥接：三标签总控台（编队/补给维修/五大科技）+ 零反射 StringBuilder JSON。</summary>
internal static class CarrierWebUi
{
    private const string MsgPrefix = "__ACUI__:";
    private const string JsResource = "SurvivalLog.AircraftCarrier.carrier_panel.js";
    private const float PopMinX = 7f, PopMaxX = 93f, PopMinY = 14f, PopMaxY = 86f;

    private static readonly ConcurrentQueue<string> CmdQueue = new();
    private static readonly StringBuilder Sb = new(4096);
    private static string _panelJs, _lastModalJson, _lastPopState;
    private static CarrierController _activeCarrier, _popoverCarrier;
    private static DroneUnit _popoverDrone;
    private static int _selectedPad = -1;
    private static bool _open, _popoverOpen, _hasPopoverOpenCam;
    private static Vector3 _popoverOpenCamPos;
    private static Quaternion _popoverOpenCamRot;
    private static float _pushAcc, _popAcc, _preInjectAcc, _lastPopX = -999f, _lastPopY = -999f;
    private static IntPtr _lastWebPtr;
    private static volatile bool _injected;

    internal static bool IsOpen => _open;
    internal static bool IsPopoverVisible => _popoverOpen;

    internal static void OpenCarrier(CarrierController carrier)
    {
        if (carrier == null) return;
        HidePopover();
        _activeCarrier = carrier;
        _selectedPad = -1;
        _open = true;
        _lastModalJson = null;
        _pushAcc = 99f;
        PushNow(force: true);
    }

    internal static void OpenDrone(CarrierController carrier, int padIndex)
    {
        if (carrier == null) return;
        HidePopover();
        _activeCarrier = carrier;
        _selectedPad = Mathf.Clamp(padIndex, 0, CarrierRules.MaxDronePads - 1);
        _open = true;
        _lastModalJson = null;
        _pushAcc = 99f;
        PushNow(force: true);
    }

    private static void CapturePopoverOpenCamera()
    {
        var cam = Camera.main;
        if (cam != null)
        {
            _popoverOpenCamPos = cam.transform.position;
            _popoverOpenCamRot = cam.transform.rotation;
            _hasPopoverOpenCam = true;
        }
        else _hasPopoverOpenCam = false;
    }

    internal static void ShowDroneMenu(DroneUnit drone)
    {
        if (drone == null || drone.Owner == null) return;
        _popoverDrone = drone;
        _popoverCarrier = null;
        _activeCarrier = drone.Owner;
        _popoverOpen = true;
        CapturePopoverOpenCamera();
        _lastPopX = -999f;
        _lastPopState = null;
        _popAcc = 99f;
        PushPopoverNow(force: true);
    }

    internal static void ShowCarrierMenu(CarrierController carrier)
    {
        if (carrier == null) return;
        _popoverDrone = null;
        _popoverCarrier = carrier;
        _activeCarrier = carrier;
        _popoverOpen = true;
        CapturePopoverOpenCamera();
        _lastPopX = -999f;
        _lastPopState = null;
        _popAcc = 99f;
        PushPopoverNow(force: true);
    }

    internal static bool IsPointerInPopoverRect(Vector3 mousePos)
    {
        if (!_popoverOpen) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        var anchor = _popoverDrone != null
            ? _popoverDrone.transform.position + Vector3.up * 0.40f
            : (_popoverCarrier != null ? _popoverCarrier.transform.position + Vector3.up * 1.25f : Vector3.zero);
        var sp = cam.WorldToScreenPoint(anchor);
        if (sp.z <= 0f) return false;
        var scale = Mathf.Max(1f, Screen.height / 1080f);
        var dx = Mathf.Abs(mousePos.x - sp.x);
        var dy = mousePos.y - sp.y;
        return dx <= 96f * scale && dy >= -12f * scale && dy <= 96f * scale;
    }

    internal static void HidePopover()
    {
        if (!_popoverOpen && _popoverDrone == null && _popoverCarrier == null) return;
        _popoverOpen = false;
        _hasPopoverOpenCam = false;
        _popoverDrone = null;
        _popoverCarrier = null;
        _lastPopX = -999f;
        _lastPopState = null;
        ExecJs("if(window.__AcRenderPopover)window.__AcRenderPopover({open:false});");
    }

    internal static void Close()
    {
        _open = false;
        _selectedPad = -1;
        _lastModalJson = null;
        ExecJs("if(window.__AcRender)window.__AcRender({open:false});");
    }

    internal static void Tick()
    {
        if (!_injected)
        {
            _preInjectAcc += Time.unscaledDeltaTime;
            if (_preInjectAcc >= 1.5f)
            {
                _preInjectAcc = 0f;
                var web = GetWebView();
                if (web != null) EnsureInjected(web);
            }
        }

        var drained = 0;
        while (drained++ < 8 && CmdQueue.TryDequeue(out var raw))
            HandleCommand(raw);

        if (_open)
        {
            if (_activeCarrier == null) { Close(); return; }
            _pushAcc += Time.unscaledDeltaTime;
            if (_pushAcc >= 0.35f) { _pushAcc = 0f; PushNow(force: false); }
        }
        else if (_popoverOpen)
        {
            if (ShouldAutoDismissPopover(Camera.main, out _, out _, out _)) { CarrierSelectionHook.ClearAllSelection(); return; }
            var interval = _popoverDrone != null ? 0.06f : 0.14f;
            _popAcc += Time.unscaledDeltaTime;
            if (_popAcc >= interval) { _popAcc = 0f; PushPopoverNow(force: false); }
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
                case "close": Close(); break;
                case "dismiss": CarrierSelectionHook.ClearAllSelection(); break;
                case "open_carrier":
                    CarrierSelectionHook.ClearAllSelection();
                    if (_activeCarrier != null) OpenCarrier(_activeCarrier);
                    break;
                case "open_drone":
                    if (_activeCarrier != null && root.TryGetProperty("pad", out var pp))
                    {
                        var pad = pp.GetInt32();
                        CarrierSelectionHook.ClearAllSelection();
                        OpenDrone(_activeCarrier, pad);
                    }
                    break;
                case "view_carrier": _selectedPad = -1; PushNow(force: true); break;
                case "view_drone":
                    if (root.TryGetProperty("pad", out var pProp))
                    {
                        _selectedPad = Mathf.Clamp(pProp.GetInt32(), 0, CarrierRules.MaxDronePads - 1);
                        PushNow(force: true);
                    }
                    break;
                case "upgrade_carrier":
                    if (_activeCarrier != null) { _activeCarrier.TryUpgradeCarrier(out _); PushNow(force: true); }
                    break;
                case "upgrade_tech":
                    if (_activeCarrier != null && root.TryGetProperty("tech", out var tProp))
                    {
                        _activeCarrier.TryUpgradeTech((CarrierTechType)Mathf.Clamp(tProp.GetInt32(), 0, CarrierRules.TechTypeCount - 1), out _);
                        PushNow(force: true);
                    }
                    break;
                case "switch_ammo":
                    if (_activeCarrier != null && _selectedPad >= 0 && root.TryGetProperty("ammo", out var aProp))
                    {
                        _activeCarrier.SwitchDroneAmmo(_selectedPad, (AmmoType)Mathf.Clamp(aProp.GetInt32(), 0, 2));
                        PushNow(force: true);
                    }
                    break;
                case "upgrade_ammo":
                    if (_activeCarrier != null && _selectedPad >= 0) { _activeCarrier.TryUpgradeDroneAmmo(_selectedPad, out _); PushNow(force: true); }
                    break;
                case "deposit_ammo":
                    if (_activeCarrier != null && root.TryGetProperty("slot", out var dsProp))
                    {
                        var packs = root.TryGetProperty("packs", out var dpProp) ? dpProp.GetInt32() : 1;
                        CarrierArmory.TryDeposit(_activeCarrier, (ArmorySlot)Mathf.Clamp(dsProp.GetInt32(), 0, 3), packs, out _);
                        PushNow(force: true);
                    }
                    break;
                case "withdraw_ammo":
                    if (_activeCarrier != null && root.TryGetProperty("slot", out var wsProp))
                    {
                        var packs = root.TryGetProperty("packs", out var wpProp) ? wpProp.GetInt32() : 1;
                        CarrierArmory.TryWithdraw(_activeCarrier, (ArmorySlot)Mathf.Clamp(wsProp.GetInt32(), 0, 3), packs, out _);
                        PushNow(force: true);
                    }
                    break;
                case "deposit_all_ammo":
                    if (_activeCarrier != null) { CarrierArmory.TryDepositAll(_activeCarrier, out _); PushNow(force: true); }
                    break;
                case "deposit_repair":
                    if (_activeCarrier != null)
                    {
                        var packs = root.TryGetProperty("packs", out var rpProp) ? rpProp.GetInt32() : 1;
                        CarrierRepairBay.TryDeposit(_activeCarrier, packs, out _);
                        PushNow(force: true);
                    }
                    break;
                case "withdraw_repair":
                    if (_activeCarrier != null)
                    {
                        var packs = root.TryGetProperty("packs", out var rwpProp) ? rwpProp.GetInt32() : 1;
                        CarrierRepairBay.TryWithdraw(_activeCarrier, packs, out _);
                        PushNow(force: true);
                    }
                    break;
                case "toggle_auto_repair":
                    if (_activeCarrier != null) { _activeCarrier.ToggleAutoRepair(out _); PushNow(force: true); }
                    break;
            }
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] WebUI cmd: " + e.Message); }
    }

    private static bool ShouldAutoDismissPopover(Camera cam, out Vector3 sp, out float xPct, out float yPct)
    {
        sp = Vector3.zero;
        xPct = 0f;
        yPct = 0f;
        if (cam == null || (_popoverDrone == null && _popoverCarrier == null)) return true;
        if (_hasPopoverOpenCam
            && ((cam.transform.position - _popoverOpenCamPos).sqrMagnitude > 0.64f
                || Quaternion.Angle(cam.transform.rotation, _popoverOpenCamRot) > 4f))
            return true;
        var anchor = _popoverDrone != null
            ? _popoverDrone.transform.position + Vector3.up * 0.40f
            : _popoverCarrier.transform.position + Vector3.up * 1.25f;
        sp = cam.WorldToScreenPoint(anchor);
        if (sp.z <= 0f) return true;
        xPct = (sp.x / Mathf.Max(1f, Screen.width)) * 100f;
        yPct = (1f - sp.y / Mathf.Max(1f, Screen.height)) * 100f;
        return xPct < PopMinX || xPct > PopMaxX || yPct < PopMinY || yPct > PopMaxY;
    }

    private static void PushPopoverNow(bool force)
    {
        if (!_popoverOpen) return;
        var cam = Camera.main;
        var web = GetWebView();
        if (cam == null || web == null) return;
        if (ShouldAutoDismissPopover(cam, out _, out var xPct, out var yPct))
        {
            CarrierSelectionHook.ClearAllSelection();
            return;
        }
        EnsureInjected(web);

        string stateKey;
        Sb.Clear();
        if (_popoverDrone != null)
        {
            var dd = _popoverDrone.SaveData;
            var st = _popoverDrone.GetDisplayState();
            var shortAmmo = dd.CurrentAmmo switch { AmmoType.Explosive => "爆炸", AmmoType.Incendiary => "燃烧", _ => "子弹" };
            stateKey = $"D|{_popoverDrone.PadIndex}|{st}|{dd.CurrentAmmo}|{dd.GetLevel(dd.CurrentAmmo)}";
            Sb.Append("{\"open\":true,\"kind\":\"drone\",\"x\":").Append(F(xPct)).Append(",\"y\":").Append(F(yPct))
              .Append(",\"pad\":").Append(_popoverDrone.PadIndex)
              .Append(",\"state\":\"").Append(Esc(st))
              .Append("\",\"ammoName\":\"").Append(shortAmmo)
              .Append("\",\"ammoLv\":").Append(dd.GetLevel(dd.CurrentAmmo)).Append('}');
        }
        else if (_popoverCarrier != null)
        {
            var tier = CarrierRules.GetTier(_popoverCarrier.SaveData.Level);
            var modeTag = _popoverCarrier.PowerMode switch
            {
                CarrierPowerMode.Combat => "战时",
                CarrierPowerMode.Support => "补给",
                _ => "待机"
            };
            var st = _popoverCarrier.IsPowered ? $"{modeTag} ⚡{_popoverCarrier.CurrentPowerCost}" : "停电待机";
            stateKey = $"C|{tier.Level}|{tier.ActivePads}|{_popoverCarrier.IsPowered}|{_popoverCarrier.PowerMode}|{_popoverCarrier.CurrentPowerCost}";
            Sb.Append("{\"open\":true,\"kind\":\"carrier\",\"x\":").Append(F(xPct)).Append(",\"y\":").Append(F(yPct))
              .Append(",\"level\":").Append(tier.Level).Append(",\"activePads\":").Append(tier.ActivePads)
              .Append(",\"powered\":").Append(B(_popoverCarrier.IsPowered))
              .Append(",\"state\":\"").Append(Esc(st)).Append("\"}");
        }
        else return;

        if (!force && stateKey == _lastPopState && Mathf.Abs(xPct - _lastPopX) < 0.35f && Mathf.Abs(yPct - _lastPopY) < 0.35f)
            return;
        _lastPopState = stateKey;
        _lastPopX = xPct;
        _lastPopY = yPct;

        try { web.ExecuteJavaScript("if(window.__AcRenderPopover)window.__AcRenderPopover(" + Sb + ");"); }
        catch { }
    }

    private static void PushNow(bool force)
    {
        if (!_open || _activeCarrier == null) return;
        var web = GetWebView();
        if (web == null) return;
        var sw = force ? System.Diagnostics.Stopwatch.StartNew() : null;
        EnsureInjected(web);
        var json = CarrierWebUiSnapshot.BuildModalJson(Sb, _activeCarrier, _selectedPad);
        if (!force && json == _lastModalJson) return;
        _lastModalJson = json;
        try { web.ExecuteJavaScript("if(window.__AcRender)window.__AcRender(" + json + ");"); }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] WebUI push: " + e.Message); }
        if (sw != null && sw.ElapsedMilliseconds >= 40)
            AircraftCarrierPlugin.Trace($"[AC] WebUI PushNow took {sw.ElapsedMilliseconds}ms");
    }

    private static void ExecJs(string js)
    {
        var web = GetWebView();
        if (web == null) return;
        try { web.ExecuteJavaScript(js); } catch { }
    }

    private static void EnsureInjected(Vuplex.WebView.IWebView web)
    {
        var ptr = IntPtr.Zero;
        try { ptr = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)web).Pointer; } catch { }
        if (_injected && ptr != IntPtr.Zero && ptr == _lastWebPtr) return;
        _panelJs ??= LoadEmbeddedJs();
        if (string.IsNullOrEmpty(_panelJs)) return;
        try { web.ExecuteJavaScript(_panelJs); _lastWebPtr = ptr; _injected = true; AircraftCarrierPlugin.Trace("[AC] WebUI panel.js injected"); }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] WebUI inject: " + e.Message); }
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

    private static string F(float v) => CarrierWebUiSnapshot.F(v);
    private static string B(bool v) => CarrierWebUiSnapshot.B(v);
    private static string Esc(string s) => CarrierWebUiSnapshot.Esc(s);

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
            if (__0.Length >= 2 && __0[0] == '1' && __0[1] == '\x1E') _injected = false;
            return true;
        }
    }
}
