using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母甲板昼夜探照灯控制（随昼夜亮度柔和调节，停电时自动熄灭）。</summary>
internal sealed class CarrierDeckLights
{
    private Transform _spotFwdTr, _spotFwdTgt, _spotAftTr, _spotAftTgt;
    private Light _spotFwdLight, _spotAftLight;
    private bool _built;

    internal void BindAnchor(Transform t)
    {
        if (t == null) return;
        switch (t.name)
        {
            case "Light_DeckSpotFwd": _spotFwdTr = t; break;
            case "Light_DeckSpotFwd_Target": _spotFwdTgt = t; break;
            case "Light_DeckSpotAft": _spotAftTr = t; break;
            case "Light_DeckSpotAft_Target": _spotAftTgt = t; break;
        }
    }

    internal void Setup(bool isPowered)
    {
        if (_built) return;
        _built = true;
        _spotFwdLight = AddSpot(_spotFwdTr, _spotFwdTgt, new Color(1.0f, 0.96f, 0.90f), 92f, 46f, 6.8f, 3.8f);
        _spotAftLight = AddSpot(_spotAftTr, _spotAftTgt, new Color(1.0f, 0.92f, 0.80f), 86f, 42f, 5.6f, 3.0f);
        UpdateLights(isPowered);
    }

    internal void UpdateLights(bool isPowered)
    {
        if (_spotFwdLight == null && _spotAftLight == null) return;
        if (!isPowered)
        {
            if (_spotFwdLight != null) _spotFwdLight.intensity = 0f;
            if (_spotAftLight != null) _spotAftLight.intensity = 0f;
            return;
        }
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

    private static Light AddSpot(Transform anchor, Transform target, Color color, float angle, float inner, float range, float intensity)
    {
        if (anchor == null || target == null) return null;
        anchor.LookAt(target.position);
        var l = anchor.GetComponent<Light>() ?? anchor.gameObject.AddComponent<Light>();
        l.type = UnityEngine.LightType.Spot;
        l.color = color;
        l.spotAngle = angle;
        l.innerSpotAngle = inner;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }
}
