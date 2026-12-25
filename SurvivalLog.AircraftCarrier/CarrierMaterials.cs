using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>运行时材质工厂：只借游戏原生场景的 URP Lit/Unlit 着色器，跳过本 Mod 占位材质。</summary>
internal static class CarrierMaterials
{
    private const string LitName = "Universal Render Pipeline/Lit";
    private const string UnlitName = "Universal Render Pipeline/Unlit";
    private static Shader _lit, _unlit;
    private static bool _tracedLit, _tracedUnlit;

    internal static Material CreatePbr(string name, Texture albedo, Texture normal, Texture metGloss,
        Texture ao, float metallic, float smooth, Color? baseColor = null, float occlusionStrength = 0.35f,
        bool useMetGlossMap = false, Texture emission = null, Color? emissionColor = null)
    {
        var sh = ResolveShader(LitName, ref _lit, ref _tracedLit, preferScene: true);
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_SrcBlend", 1f);
        m.SetFloat("_DstBlend", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.renderQueue = 2000;
        m.SetColor("_BaseColor", baseColor ?? Color.white);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_BumpScale", 1.0f);
        m.SetFloat("_OcclusionStrength", occlusionStrength);
        if (albedo != null) m.SetTexture("_BaseMap", albedo);
        if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        if (useMetGlossMap && metGloss != null) { m.SetTexture("_MetallicGlossMap", metGloss); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
        if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); }
        if (emission != null)
        {
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetTexture("_EmissionMap", emission);
            m.SetColor("_EmissionColor", emissionColor ?? new Color(0.25f, 0.92f, 1.0f) * 1.4f);
            m.EnableKeyword("_EMISSION");
        }
        return m;
    }

    internal static Material CreateSimpleLit(string name, Color color, float metallic = 0.18f, float smooth = 0.45f)
    {
        var sh = ResolveShader(LitName, ref _lit, ref _tracedLit, preferScene: true);
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    internal static Material CreateUnlit(string name, Color color, bool transparent = false)
    {
        var sh = ResolveShader(UnlitName, ref _unlit, ref _tracedUnlit, preferScene: false)
                 ?? ResolveShader(LitName, ref _lit, ref _tracedLit, preferScene: true);
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", color);
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3000;
        }
        return m;
    }

    private static bool IsOwnMaterialName(string matName)
    {
        if (string.IsNullOrEmpty(matName)) return true;
        return matName.StartsWith("Carrier", StringComparison.OrdinalIgnoreCase)
               || matName.StartsWith("Drone", StringComparison.OrdinalIgnoreCase)
               || matName.StartsWith("Missile", StringComparison.OrdinalIgnoreCase)
               || matName.StartsWith("AC_", StringComparison.OrdinalIgnoreCase);
    }

    private static Shader ResolveShader(string shaderName, ref Shader cache, ref bool traced, bool preferScene)
    {
        if (cache != null) return cache;
        Shader sh = null;
        var via = "";

        if (!preferScene)
        {
            sh = Shader.Find(shaderName);
            if (sh != null) via = "Shader.Find";
        }

        if (sh == null)
        {
            var rs = Object.FindObjectsOfType<Renderer>();
            for (var i = 0; i < rs.Length; i++)
            {
                var mat = rs[i] != null ? rs[i].sharedMaterial : null;
                if (mat == null || IsOwnMaterialName(mat.name)) continue;
                var candidate = mat.shader;
                if (candidate != null && candidate.name == shaderName)
                {
                    sh = candidate;
                    via = "native-scene:" + mat.name;
                    break;
                }
            }
        }

        if (sh == null && preferScene)
        {
            sh = Shader.Find(shaderName);
            if (sh != null) via = "Shader.Find(fallback)";
        }

        if (sh != null)
        {
            cache = sh;
            if (!traced)
            {
                traced = true;
                AircraftCarrierPlugin.Trace($"[AC] shader {shaderName} ok via {via}");
            }
        }
        return sh;
    }
}
