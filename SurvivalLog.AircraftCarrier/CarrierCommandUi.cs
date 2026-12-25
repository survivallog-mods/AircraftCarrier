using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>原生 uGUI ScreenSpaceOverlay 指挥台：快捷入口按钮 + 航母总控 + 单架无人机武装/弹种升级。</summary>
internal static class CarrierCommandUi
{
    private static GameObject _canvasGo, _entryBtnGo, _panelGo;
    private static RectTransform _panelRt;
    private static Font _font;

    private static CarrierController _activeCarrier;
    private static int _selectedPad = -1; // -1 = 航母总控页，0..5 = 单机配置页
    private static bool _open;
    private static float _refreshAcc;

    private static Text _titleText, _bodyText, _costText;
    private static readonly GameObject[] _padRowGos = new GameObject[CarrierRules.MaxDronePads];
    private static readonly Text[] _padRowTexts = new Text[CarrierRules.MaxDronePads];
    private static GameObject _carrierFooterGo, _droneFooterGo;
    private static Button _carrierUpBtn, _droneUpBtn;
    private static Text _carrierUpText, _droneUpText;
    private static readonly Image[] _ammoTabBgs = new Image[3];

    internal static bool IsOpen => _open;

    internal static bool IsPointerOverPanel(Vector3 screenPos)
    {
        if (!_open || _panelRt == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(_panelRt, new Vector2(screenPos.x, screenPos.y));
    }

    internal static void OpenCarrier(CarrierController carrier)
    {
        if (carrier == null) return;
        EnsureBuilt();
        _activeCarrier = carrier;
        _selectedPad = -1;
        _open = true;
        Refresh();
    }

    internal static void OpenDrone(CarrierController carrier, int padIndex)
    {
        if (carrier == null) return;
        EnsureBuilt();
        _activeCarrier = carrier;
        _selectedPad = Mathf.Clamp(padIndex, 0, CarrierRules.MaxDronePads - 1);
        _open = true;
        Refresh();
    }

    internal static void Close()
    {
        _open = false;
        if (_panelGo != null) _panelGo.SetActive(false);
    }

    internal static void Tick()
    {
        var showEntry = !_open && CarrierSelectionHook.SelectedCarrier != null;
        if (showEntry) EnsureBuilt();
        if (_entryBtnGo != null) _entryBtnGo.SetActive(showEntry);
        if (_panelGo != null) _panelGo.SetActive(_open && _activeCarrier != null);
        if (!_open) return;

        if (_activeCarrier == null) { Close(); return; }
        _refreshAcc += Time.unscaledDeltaTime;
        if (_refreshAcc >= 0.25f)
        {
            _refreshAcc = 0f;
            Refresh();
        }
    }

    private static void Refresh()
    {
        if (_activeCarrier == null || _panelGo == null) return;
        var data = _activeCarrier.SaveData;
        var tier = CarrierRules.GetTier(data.Level);

        if (_selectedPad < 0)
        {
            _titleText.text = $"航空母舰总控台  [Lv{tier.Level}/{CarrierRules.MaxCarrierLevel}]";
            var vlsInfo = tier.VlsSalvoCount > 0
                ? $"VLS 垂发：{tier.VlsSalvoCount} 联装（伤 {tier.VlsDamage} / 射程 {tier.VlsRange:0}m / CD {tier.VlsCooldown:0.0}s）"
                : "VLS 垂发：Lv2 解锁";
            _bodyText.text = $"活跃机位：{tier.ActivePads}/{CarrierRules.MaxDronePads}  |  目标耐久：{tier.MaxHp}\n{vlsInfo}";
            _carrierFooterGo.SetActive(true);
            _droneFooterGo.SetActive(false);

            for (var i = 0; i < CarrierRules.MaxDronePads; i++)
            {
                _padRowGos[i].SetActive(true);
                if (i >= tier.ActivePads)
                {
                    _padRowTexts[i].text = $"#{i + 1} 号机位  —  未解锁（需航母 Lv{(i < 4 ? 2 : 3)}）";
                }
                else
                {
                    var d = _activeCarrier.GetDrone(i);
                    var dd = data.GetDrone(i);
                    var ammo = dd.CurrentAmmo;
                    var lv = dd.GetLevel(ammo);
                    var status = d != null ? DroneUnit.StateText(d.State) : "待命";
                    var ammoStr = d != null ? $"{d.AmmoLeft}/{d.MaxAmmo}" : "-/-";
                    _padRowTexts[i].text = $"#{i + 1} 号机  |  {status}  |  {CarrierRules.AmmoName(ammo)} Lv{lv}  |  弹药 {ammoStr}  [点击配置]";
                }
            }

            var next = CarrierRules.GetNextTier(data.Level);
            if (next == null)
            {
                _costText.text = "<color=#8EF2B5>航母已满级</color>";
                _carrierUpText.text = "已满级";
                _carrierUpBtn.interactable = false;
            }
            else
            {
                _costText.text = $"升至 Lv{next.Level}（{next.ActivePads} 机位 + VLS {next.VlsSalvoCount} 联）：{CarrierInventory.FormatCostStatus(next.UpgradeCost)}";
                _carrierUpText.text = $"升阶 Lv{next.Level}";
                _carrierUpBtn.interactable = CarrierInventory.CanAfford(next.UpgradeCost);
            }
        }
        else
        {
            var pad = _selectedPad;
            var dd = data.GetDrone(pad);
            var d = _activeCarrier.GetDrone(pad);
            var ammo = dd.CurrentAmmo;
            var lv = dd.GetLevel(ammo);
            var spec = CarrierRules.GetAmmoSpec(ammo, lv);
            var next = CarrierRules.GetNextAmmoSpec(ammo, lv);

            _titleText.text = $"#{pad + 1} 号舰载无人机武装改造";
            var extra = ammo == AmmoType.Normal ? ""
                : ammo == AmmoType.Explosive ? $" / 半径 {spec.Radius:0.0}m"
                : $" / 灼烧 {spec.BurnDps:0}/s ({spec.BurnSeconds:0}s) 半径 {spec.Radius:0.0}m";
            var st = d != null ? $"{DroneUnit.StateText(d.State)}  余弹 {d.AmmoLeft}/{d.MaxAmmo}" : "待命";
            _bodyText.text = $"状态：{st}\n当前：{CarrierRules.AmmoName(ammo)} Lv{lv}/{CarrierRules.MaxAmmoLevel}  |  伤 {spec.Damage}{extra}\n射速间隔 {spec.FireInterval:0.00}s  |  载弹 {spec.MaxAmmo}  |  补弹 {spec.ReloadSeconds:0.0}s\n\n分支等级：普通 Lv{dd.GetLevel(AmmoType.Normal)}  |  爆炸 Lv{dd.GetLevel(AmmoType.Explosive)}  |  燃烧 Lv{dd.GetLevel(AmmoType.Incendiary)}";

            for (var i = 0; i < CarrierRules.MaxDronePads; i++) _padRowGos[i].SetActive(false);
            _carrierFooterGo.SetActive(false);
            _droneFooterGo.SetActive(true);

            for (var b = 0; b < 3; b++)
                _ammoTabBgs[b].color = (int)ammo == b ? new Color(0.16f, 0.56f, 0.72f, 0.96f) : new Color(0.18f, 0.22f, 0.28f, 0.92f);

            if (next == null)
            {
                _costText.text = $"<color=#8EF2B5>{CarrierRules.AmmoName(ammo)} 已满级</color>";
                _droneUpText.text = "已满级";
                _droneUpBtn.interactable = false;
            }
            else
            {
                _costText.text = $"升级 {CarrierRules.AmmoName(ammo)} Lv{next.Level}：{CarrierInventory.FormatCostStatus(next.UpgradeCost)}";
                _droneUpText.text = $"升级 Lv{next.Level}";
                _droneUpBtn.interactable = CarrierInventory.CanAfford(next.UpgradeCost);
            }
        }
    }

    private static void EnsureBuilt()
    {
        if (_canvasGo != null) return;
        _font = ResolveFont();

        _canvasGo = new GameObject("AircraftCarrier.UI");
        Object.DontDestroyOnLoad(_canvasGo);
        var canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 550;
        var scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        _canvasGo.AddComponent<GraphicRaycaster>();

        // 底部快捷入口按钮
        _entryBtnGo = MakeButton(_canvasGo.transform, "航母总控台", new Vector2(0f, -430f), new Vector2(220f, 52f),
            new Color(0.10f, 0.36f, 0.48f, 0.94f), () => OpenCarrier(CarrierSelectionHook.SelectedCarrier), out _);
        _entryBtnGo.SetActive(false);

        // 主面板
        _panelGo = MakeRect(_canvasGo.transform, "Panel", new Vector2(0f, 0f), new Vector2(780f, 560f), new Color(0.08f, 0.11f, 0.15f, 0.95f));
        _panelRt = _panelGo.GetComponent<RectTransform>();

        _titleText = MakeText(_panelGo.transform, "Title", new Vector2(0f, 240f), new Vector2(680f, 44f), 26, TextAnchor.MiddleLeft, Color.white);
        MakeButton(_panelGo.transform, "×", new Vector2(345f, 240f), new Vector2(44f, 40f), new Color(0.45f, 0.18f, 0.18f, 0.95f), Close, out _);

        _bodyText = MakeText(_panelGo.transform, "Body", new Vector2(0f, 150f), new Vector2(720f, 120f), 19, TextAnchor.UpperLeft, new Color(0.86f, 0.92f, 0.96f));

        // 6 个机位行
        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            var idx = i;
            _padRowGos[i] = MakeButton(_panelGo.transform, "", new Vector2(0f, 58f - i * 44f), new Vector2(720f, 38f),
                new Color(0.14f, 0.19f, 0.25f, 0.92f), () =>
                {
                    var tier = CarrierRules.GetTier(_activeCarrier.SaveData.Level);
                    if (idx < tier.ActivePads) { _selectedPad = idx; Refresh(); }
                }, out _padRowTexts[i]);
            _padRowTexts[i].fontSize = 17;
        }

        _costText = MakeText(_panelGo.transform, "Cost", new Vector2(0f, -195f), new Vector2(720f, 44f), 18, TextAnchor.MiddleCenter, Color.white);

        // 航母页底部按钮
        _carrierFooterGo = MakeRect(_panelGo.transform, "CarrierFooter", new Vector2(0f, -245f), new Vector2(720f, 48f), new Color(0f, 0f, 0f, 0f));
        var cupGo = MakeButton(_carrierFooterGo.transform, "升阶航母", Vector2.zero, new Vector2(220f, 44f),
            new Color(0.14f, 0.52f, 0.36f, 0.95f), () =>
            {
                if (_activeCarrier != null && _activeCarrier.TryUpgradeCarrier(out _)) Refresh();
            }, out _carrierUpText);
        _carrierUpBtn = cupGo.GetComponent<Button>();

        // 单机页底部按钮
        _droneFooterGo = MakeRect(_panelGo.transform, "DroneFooter", new Vector2(0f, -245f), new Vector2(720f, 96f), new Color(0f, 0f, 0f, 0f));
        for (var b = 0; b < 3; b++)
        {
            var bt = (AmmoType)b;
            var bx = -200f + b * 200f;
            var tabGo = MakeButton(_droneFooterGo.transform, CarrierRules.AmmoName(bt), new Vector2(bx, 24f), new Vector2(180f, 40f),
                new Color(0.18f, 0.22f, 0.28f, 0.92f), () =>
                {
                    if (_activeCarrier != null && _selectedPad >= 0) { _activeCarrier.SwitchDroneAmmo(_selectedPad, bt); Refresh(); }
                }, out _);
            _ammoTabBgs[b] = tabGo.GetComponent<Image>();
        }
        MakeButton(_droneFooterGo.transform, "返回航母", new Vector2(-150f, -26f), new Vector2(180f, 42f),
            new Color(0.24f, 0.28f, 0.34f, 0.94f), () => { _selectedPad = -1; Refresh(); }, out _);
        var dupGo = MakeButton(_droneFooterGo.transform, "升级弹种", new Vector2(150f, -26f), new Vector2(200f, 42f),
            new Color(0.14f, 0.52f, 0.36f, 0.95f), () =>
            {
                if (_activeCarrier != null && _selectedPad >= 0 && _activeCarrier.TryUpgradeDroneAmmo(_selectedPad, out _)) Refresh();
            }, out _droneUpText);
        _droneUpBtn = dupGo.GetComponent<Button>();

        _panelGo.SetActive(false);
    }

    private static GameObject MakeRect(Transform parent, string name, Vector2 pos, Vector2 size, Color bg)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = bg;
        return go;
    }

    private static Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = _font;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private static GameObject MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Action onClick, out Text txt)
    {
        var go = MakeRect(parent, "Btn_" + label, pos, size, bg);
        var btn = go.AddComponent<Button>();
        btn.onClick.AddListener((UnityEngine.Events.UnityAction)onClick);
        txt = MakeText(go.transform, "Txt", Vector2.zero, size - new Vector2(12f, 4f), 19, TextAnchor.MiddleCenter, Color.white);
        txt.text = label;
        return go;
    }

    private static Font ResolveFont()
    {
        var existing = Object.FindObjectsOfType<Text>();
        for (var i = 0; i < existing.Length; i++)
            if (existing[i] != null && existing[i].font != null) return existing[i].font;
        try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
    }
}
