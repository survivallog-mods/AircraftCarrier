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

/// <summary>Vuplex WebView 指挥台桥接：静默预注入 + 零反射 StringBuilder JSON + 紧凑型浮窗与面板（零首次卡顿）。</summary>
internal static class CarrierWebUi
{
    private const string MsgPrefix = "__ACUI__:";
    private const string JsResource = "SurvivalLog.AircraftCarrier.carrier_panel.js";

    private static readonly ConcurrentQueue<string> CmdQueue = new();
    private static readonly StringBuilder Sb = new(2048);
    private static string _panelJs, _lastModalJson, _lastPopState;
    private static CarrierController _activeCarrier, _popoverCarrier;
    private static DroneUnit _popoverDrone;
    private static int _selectedPad = -1;
    private static bool _open, _popoverOpen;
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

    internal static void ShowDroneMenu(DroneUnit drone)
    {
        if (drone == null || drone.Owner == null) return;
        _popoverDrone = drone;
        _popoverCarrier = null;
        _activeCarrier = drone.Owner;
        _popoverOpen = true;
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
        if (sp.z < 0f) return false;
        var dx = Mathf.Abs(mousePos.x - sp.x);
        var dy = mousePos.y - sp.y;
        return dx <= 86f && dy >= -8f && dy <= 82f;
    }

    internal static void HidePopover()
    {
        if (!_popoverOpen && _popoverDrone == null && _popoverCarrier == null) return;
        _popoverOpen = false;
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
        // 静默预注入 JS，消除首次点击总控台时的卡顿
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
            if (_popoverDrone == null && _popoverCarrier == null) { CarrierSelectionHook.ClearAllSelection(); return; }
            _popAcc += Time.unscaledDeltaTime;
            if (_popAcc >= 0.14f) { _popAcc = 0f; PushPopoverNow(force: false); }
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
            }
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] WebUI cmd: " + e.Message); }
    }

    private static void PushPopoverNow(bool force)
    {
        if (!_popoverOpen) return;
        var cam = Camera.main;
        var web = GetWebView();
        if (cam == null || web == null) return;
        EnsureInjected(web);

        var anchor = _popoverDrone != null
            ? _popoverDrone.transform.position + Vector3.up * 0.40f
            : (_popoverCarrier != null ? _popoverCarrier.transform.position + Vector3.up * 1.25f : Vector3.zero);
        var sp = cam.WorldToScreenPoint(anchor);
        if (sp.z < 0f) { CarrierSelectionHook.ClearAllSelection(); return; }
        var xPct = (sp.x / Mathf.Max(1f, Screen.width)) * 100f;
        var yPct = (1f - sp.y / Mathf.Max(1f, Screen.height)) * 100f;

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
            stateKey = $"C|{tier.Level}|{tier.ActivePads}";
            Sb.Append("{\"open\":true,\"kind\":\"carrier\",\"x\":").Append(F(xPct)).Append(",\"y\":").Append(F(yPct))
              .Append(",\"level\":").Append(tier.Level).Append(",\"activePads\":").Append(tier.ActivePads)
              .Append(",\"state\":\"").Append(tier.ActivePads).Append("/8 架\"}");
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
        var json = BuildSnapshotJson();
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

    /// <summary>零反射 StringBuilder JSON 拼装（< 0.1ms，杜绝首次打开 System.Text.Json 反射 JIT 卡顿）。</summary>
    private static string BuildSnapshotJson()
    {
        var data = _activeCarrier.SaveData;
        var tier = CarrierRules.GetTier(data.Level);
        var nextTier = CarrierRules.GetNextTier(data.Level);
        var canUpCarrier = nextTier != null && CarrierInventory.CanAfford(nextTier.UpgradeCost);
        _activeCarrier.GetLiveDurability(out var curHp, out var maxHp);

        Sb.Clear();
        Sb.Append("{\"open\":true,\"view\":\"").Append(_selectedPad >= 0 ? "drone" : "carrier")
          .Append("\",\"level\":").Append(tier.Level)
          .Append(",\"maxLevel\":").Append(CarrierRules.MaxCarrierLevel)
          .Append(",\"curHp\":").Append(curHp)
          .Append(",\"maxHp\":").Append(maxHp)
          .Append(",\"activePads\":").Append(tier.ActivePads)
          .Append(",\"vlsTube\":").Append(_activeCarrier.VlsTubeReady)
          .Append(",\"vlsTubeMax\":").Append(tier.VlsMaxStock)
          .Append(",\"vlsLoadMin\":").Append(_activeCarrier.VlsNextLoadMinutes)
          .Append(",\"vlsStock\":").Append(_activeCarrier.VlsArmoryStock)
          .Append(",\"vlsMaxStock\":").Append(CarrierRules.GetArmorySpec(ArmorySlot.Missile).Capacity)
          .Append(",\"vlsUnlocked\":").Append(B(tier.VlsSalvoCount > 0))
          .Append(",\"vlsDmg\":").Append(tier.VlsDamage)
          .Append(",\"vlsRange\":").Append(F(tier.VlsRange))
          .Append(",\"maxed\":").Append(B(nextTier == null))
          .Append(",\"canUpgrade\":").Append(B(canUpCarrier))
          .Append(",\"costs\":");
        AppendCosts(Sb, nextTier?.UpgradeCost);
        Sb.Append(",\"armory\":");
        CarrierArmory.AppendSnapshotJson(Sb, _activeCarrier);

        Sb.Append(",\"pads\":[");
        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            if (i > 0) Sb.Append(',');
            var d = _activeCarrier.GetDrone(i);
            var dd = data.GetDrone(i);
            var ammo = dd.CurrentAmmo;
            var lv = dd.GetLevel(ammo);
            var st = d != null ? d.GetDisplayState() : "甲板待命";
            var maxA = d != null ? d.MaxAmmo : CarrierRules.GetAmmoSpec(ammo, lv).MaxAmmo;
            Sb.Append("{\"idx\":").Append(i)
              .Append(",\"unlocked\":").Append(B(i < tier.ActivePads))
              .Append(",\"reqLv\":").Append(i < 6 ? 2 : 3)
              .Append(",\"state\":\"").Append(Esc(st))
              .Append("\",\"ammoName\":\"").Append(Esc(CarrierRules.AmmoName(ammo)))
              .Append("\",\"ammoLv\":").Append(lv)
              .Append(",\"ammoLeft\":").Append(d != null ? d.AmmoLeft : 0)
              .Append(",\"maxAmmo\":").Append(maxA).Append('}');
        }
        Sb.Append("],\"drone\":");

        if (_selectedPad >= 0)
        {
            var dd = data.GetDrone(_selectedPad);
            var d = _activeCarrier.GetDrone(_selectedPad);
            var ammo = dd.CurrentAmmo;
            var lv = dd.GetLevel(ammo);
            var spec = CarrierRules.GetAmmoSpec(ammo, lv);
            var next = CarrierRules.GetNextAmmoSpec(ammo, lv);
            var canUp = next != null && CarrierInventory.CanAfford(next.UpgradeCost);
            var armSpec = CarrierRules.GetArmorySpec(CarrierRules.ToArmorySlot(ammo));
            Sb.Append("{\"pad\":").Append(_selectedPad)
              .Append(",\"state\":\"").Append(Esc(d != null ? d.GetDisplayState() : "甲板待命"))
              .Append("\",\"ammo\":").Append((int)ammo)
              .Append(",\"ammoLv\":").Append(lv)
              .Append(",\"ammoLeft\":").Append(d != null ? d.AmmoLeft : dd.AmmoLeft)
              .Append(",\"maxAmmo\":").Append(spec.MaxAmmo)
              .Append(",\"armoryStock\":").Append(CarrierArmory.GetStock(_activeCarrier, ammo))
              .Append(",\"armoryUnit\":\"").Append(Esc(armSpec.Unit))
              .Append("\",\"dmg\":").Append(spec.Damage)
              .Append(",\"burnDps\":").Append(F(spec.BurnDps))
              .Append(",\"radius\":").Append(F(spec.Radius))
              .Append(",\"interval\":").Append(F(spec.FireInterval))
              .Append(",\"reload\":").Append(F(spec.ReloadSeconds))
              .Append(",\"maxed\":").Append(B(next == null))
              .Append(",\"canUpgrade\":").Append(B(canUp))
              .Append(",\"nextDmg\":").Append(next?.Damage ?? spec.Damage)
              .Append(",\"nextBurnDps\":").Append(F(next?.BurnDps ?? spec.BurnDps))
              .Append(",\"nextRadius\":").Append(F(next?.Radius ?? spec.Radius))
              .Append(",\"nextInterval\":").Append(F(next?.FireInterval ?? spec.FireInterval))
              .Append(",\"nextMaxAmmo\":").Append(next?.MaxAmmo ?? spec.MaxAmmo)
              .Append(",\"nextReload\":").Append(F(next?.ReloadSeconds ?? spec.ReloadSeconds))
              .Append(",\"costs\":");
            AppendCosts(Sb, next?.UpgradeCost);
            Sb.Append(",\"branches\":[");
            for (var b = 0; b < 3; b++)
            {
                if (b > 0) Sb.Append(',');
                var bt = (AmmoType)b;
                Sb.Append("{\"type\":").Append(b).Append(",\"name\":\"").Append(Esc(CarrierRules.AmmoName(bt)))
                  .Append("\",\"lv\":").Append(dd.GetLevel(bt)).Append('}');
            }
            Sb.Append("]}");
        }
        else Sb.Append("null");

        Sb.Append('}');
        return Sb.ToString();
    }

    private static void AppendCosts(StringBuilder sb, CostItem[] cost)
    {
        sb.Append('[');
        if (cost != null)
        {
            var first = true;
            foreach (var kv in CarrierRules.ToCostDict(cost))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"id\":").Append(kv.Key)
                  .Append(",\"name\":\"").Append(Esc(CarrierInventory.GetName(kv.Key)))
                  .Append("\",\"have\":").Append(CarrierInventory.GetCount(kv.Key))
                  .Append(",\"need\":").Append(kv.Value).Append('}');
            }
        }
        sb.Append(']');
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string B(bool v) => v ? "true" : "false";
    private static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");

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
