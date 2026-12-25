using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>构建 8 层物理导弹爆炸 ParticleSystem Prefab（Unity Labs CC0 Houdini 仿真序列 + 冲击波/尘浪/火球/黑烟/破片/焦坑）。</summary>
public static class ACExplosionBuilder
{
    private const string FxDir = "Assets/CarrierNimitz/fx";
    private const string OutDir = "Assets/CarrierBundle";

    public static (GameObject prefab, List<Material> mats, List<string> texPaths) Build()
    {
        var texSpecs = new (string file, int maxSize)[]
        {
            ("fx_exp_main_5x5.png", 1024),
            ("fx_fireball_8x8.png", 1024),
            ("fx_smoke_8x8.png", 1024),
            ("fx_shockwave.png", 512),
            ("fx_scorch.png", 512),
            ("fx_spark_streak.png", 128),
            ("fx_debris_chunk.png", 128),
        };
        var texPaths = new List<string>();
        foreach (var (file, maxSize) in texSpecs)
        {
            var path = $"{FxDir}/{file}";
            texPaths.Add(path);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing explosion FX texture: " + path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        var shCore = Shader.Find("AC/FxExplosionCore");
        var shAdd  = Shader.Find("AC/FxParticleAdditive");
        var shAlp  = Shader.Find("AC/FxParticleAlpha");
        if (shCore == null || shAdd == null || shAlp == null)
            throw new Exception($"Missing explosion shaders core={shCore != null} add={shAdd != null} alp={shAlp != null}");

        var mats = new List<Material>();
        Material MakeMat(string name, Shader sh, string texFile, float intensity = -1f, float fireBoost = -1f, float fireThresh = -1f)
        {
            var p = $"{OutDir}/{name}.mat";
            AssetDatabase.DeleteAsset(p);
            var m = new Material(sh) { name = name };
            if (!string.IsNullOrEmpty(texFile))
                m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{FxDir}/{texFile}"));
            m.SetColor("_Color", Color.white);
            if (intensity >= 0f) m.SetFloat("_Intensity", intensity);
            if (fireBoost >= 0f) m.SetFloat("_FireBoost", fireBoost);
            if (fireThresh >= 0f) m.SetFloat("_FireThresh", fireThresh);
            AssetDatabase.CreateAsset(m, p);
            mats.Add(m);
            return m;
        }

        var mCore   = MakeMat("Exp_MainCore",  shCore, "fx_exp_main_5x5.png", fireBoost: 2.9f, fireThresh: 0.34f);
        var mFire   = MakeMat("Exp_Fireball",  shAdd,  "fx_fireball_8x8.png", intensity: 2.1f);
        var mSmoke  = MakeMat("Exp_Smoke",     shAlp,  "fx_smoke_8x8.png");
        var mFlash  = MakeMat("Exp_Flash",     shAdd,  "fx_glow.png",         intensity: 3.2f);
        var mShock  = MakeMat("Exp_Shockwave", shAdd,  "fx_shockwave.png",    intensity: 1.55f);
        var mSpark  = MakeMat("Exp_Spark",     shAdd,  "fx_spark_streak.png", intensity: 2.6f);
        var mDebris = MakeMat("Exp_Debris",    shAlp,  "fx_debris_chunk.png");
        var mScorch = MakeMat("Exp_Scorch",    shAlp,  "fx_scorch.png");

        var root = new GameObject("MissileExplosionRoot");
        BuildFlashCore(root.transform, mFlash);
        BuildShockwave(root.transform, mShock);
        BuildGroundDust(root.transform, mSmoke);
        BuildMainBlast(root.transform, mCore);
        BuildFireballCore(root.transform, mFire);
        BuildSmokePlume(root.transform, mSmoke);
        BuildSparks(root.transform, mSpark);
        BuildDebris(root.transform, mDebris);
        BuildGroundScorch(root.transform, mScorch);

        var prefabPath = $"{OutDir}/MissileExplosionPrefab.prefab";
        AssetDatabase.DeleteAsset(prefabPath);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return (prefab, mats, texPaths);
    }

    private static ParticleSystem CreateLayer(Transform parent, string name, Vector3 localPos, Material mat,
        ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard, int sortFudge = 0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.stopAction = ParticleSystemStopAction.None;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sh = ps.shape;
        sh.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = renderMode;
        r.sortingFudge = sortFudge;
        return ps;
    }

    private static void SetBurst(ParticleSystem ps, params ParticleSystem.Burst[] bursts)
    {
        var em = ps.emission;
        em.SetBursts(bursts);
    }

    private static void SetFlipbook(ParticleSystem ps, int cols, int rows, bool randomSingleFrame = false)
    {
        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.numTilesX = cols;
        tsa.numTilesY = rows;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        if (randomSingleFrame)
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            tsa.cycleCount = 1;
        }
        else
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
            tsa.cycleCount = 1;
        }
    }

    private static Gradient MakeGrad(GradientColorKey[] cks, GradientAlphaKey[] aks)
    {
        var g = new Gradient();
        g.SetKeys(cks, aks);
        return g;
    }

    private static void BuildFlashCore(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L1_FlashCore", new Vector3(0f, 1.15f, 0f), mat, sortFudge: -10);
        var m = ps.main;
        m.duration = 0.22f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.11f, 0.16f);
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(2.0f, 2.8f);
        m.startColor = new Color(1.0f, 0.92f, 0.72f, 0.90f);
        SetBurst(ps, new ParticleSystem.Burst(0f, 2));

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 1.18f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(1f, 0.97f, 0.84f), 0f), new GradientColorKey(new Color(1f, 0.60f, 0.18f), 0.50f), new GradientColorKey(new Color(0.75f, 0.18f, 0.04f), 1f) },
            new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.48f, 0.35f), new GradientAlphaKey(0f, 1f) });
    }

    private static void BuildShockwave(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L2_ShockwaveRing", new Vector3(0f, 0.09f, 0f), mat, ParticleSystemRenderMode.HorizontalBillboard, sortFudge: -2);
        var m = ps.main;
        m.duration = 0.45f;
        m.startLifetime = 0.38f;
        m.startSpeed = 0f;
        m.startSize = 8.4f;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        SetBurst(ps, new ParticleSystem.Burst(0f, 1));

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.14f, 4.2f, 4.2f), new Keyframe(0.35f, 0.72f, 1.1f, 1.1f), new Keyframe(1f, 1.0f, 0.2f, 0.2f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(1f, 0.91f, 0.74f), 0f), new GradientColorKey(new Color(0.82f, 0.76f, 0.68f), 0.5f), new GradientColorKey(new Color(0.55f, 0.52f, 0.48f), 1f) },
            new[] { new GradientAlphaKey(0.82f, 0f), new GradientAlphaKey(0.42f, 0.42f), new GradientAlphaKey(0f, 1f) });
    }

    private static void BuildGroundDust(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L3_GroundDustWave", new Vector3(0f, 0.58f, 0f), mat, sortFudge: 4);
        var m = ps.main;
        m.duration = 1.6f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.90f, 1.45f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(4.6f, 7.8f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.72f, 1.12f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        SetBurst(ps, new ParticleSystem.Burst(0.02f, 18));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 82f; sh.radius = 0.42f; sh.radiusThickness = 0.35f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
        lv.limit = 0.45f; lv.dampen = 0.16f;

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.68f), new Keyframe(0.45f, 1.25f), new Keyframe(1f, 1.75f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(0.44f, 0.38f, 0.33f), 0f), new GradientColorKey(new Color(0.24f, 0.22f, 0.20f), 0.55f), new GradientColorKey(new Color(0.15f, 0.15f, 0.15f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.54f, 0.10f), new GradientAlphaKey(0.32f, 0.62f), new GradientAlphaKey(0f, 1f) });
        SetFlipbook(ps, 8, 8);
    }

    private static void BuildMainBlast(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L4_MainBlastVol", new Vector3(0f, 1.32f, 0f), mat, sortFudge: -4);
        var m = ps.main;
        m.duration = 1.65f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.25f, 1.55f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
        m.startSize = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
        m.startRotation = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
        SetBurst(ps, new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.03f, 2), new ParticleSystem.Burst(0.08f, 2));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.52f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime; vel.enabled = true;
        vel.y = new ParticleSystem.MinMaxCurve(0.75f);

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.28f, 1.05f), new Keyframe(1f, 1.28f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.94f, 0.88f, 0.84f), 0.55f), new GradientColorKey(new Color(0.42f, 0.40f, 0.39f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.68f), new GradientAlphaKey(0f, 1f) });
        SetFlipbook(ps, 5, 5);
    }

    private static void BuildFireballCore(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L5_FireballCore", new Vector3(0f, 0.95f, 0f), mat, sortFudge: -7);
        var m = ps.main;
        m.duration = 1.05f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.62f, 0.92f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.1f);
        m.startSize = new ParticleSystem.MinMaxCurve(2.0f, 3.0f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        SetBurst(ps, new ParticleSystem.Burst(0f, 4), new ParticleSystem.Burst(0.06f, 3));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.65f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
        lv.limit = 0.6f; lv.dampen = 0.12f;

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.32f, 1.15f), new Keyframe(1f, 1.38f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.72f), 0f), new GradientColorKey(new Color(1f, 0.52f, 0.14f), 0.38f), new GradientColorKey(new Color(0.68f, 0.12f, 0.03f), 0.78f), new GradientColorKey(Color.black, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.82f, 0.35f), new GradientAlphaKey(0f, 1f) });
        SetFlipbook(ps, 8, 8);
    }

    private static void BuildSmokePlume(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L6_SmokePlume", new Vector3(0f, 1.05f, 0f), mat, sortFudge: 2);
        var m = ps.main;
        m.duration = 3.9f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
        m.startSize = new ParticleSystem.MinMaxCurve(1.8f, 2.7f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        SetBurst(ps, new ParticleSystem.Burst(0.14f, 9), new ParticleSystem.Burst(0.32f, 8));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.85f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime; vel.enabled = true;
        vel.y = new ParticleSystem.MinMaxCurve(0.85f);
        var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
        lv.limit = 1.15f; lv.dampen = 0.08f;

        var rol = ps.rotationOverLifetime; rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.62f), new Keyframe(0.4f, 1.38f), new Keyframe(1f, 2.05f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(0.26f, 0.18f, 0.14f), 0f), new GradientColorKey(new Color(0.11f, 0.11f, 0.12f), 0.25f), new GradientColorKey(new Color(0.09f, 0.09f, 0.10f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.64f, 0.16f), new GradientAlphaKey(0.46f, 0.58f), new GradientAlphaKey(0f, 1f) });
        SetFlipbook(ps, 8, 8);
    }

    private static void BuildSparks(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L7_Sparks", new Vector3(0f, 0.45f, 0f), mat, ParticleSystemRenderMode.Stretch, sortFudge: -8);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.055f;
        r.lengthScale = 1.6f;

        var m = ps.main;
        m.duration = 1.35f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(7.5f, 15.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        m.gravityModifier = 1.85f;
        SetBurst(ps, new ParticleSystem.Burst(0f, 48));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.35f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(1f, 0.96f, 0.80f), 0f), new GradientColorKey(new Color(1f, 0.58f, 0.14f), 0.45f), new GradientColorKey(new Color(0.7f, 0.15f, 0.03f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.90f, 0.65f), new GradientAlphaKey(0f, 1f) });
    }

    private static void BuildDebris(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L7_Debris", new Vector3(0f, 0.35f, 0f), mat, sortFudge: -1);
        var m = ps.main;
        m.duration = 1.4f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 11.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = 2.5f;
        SetBurst(ps, new ParticleSystem.Burst(0f, 22));

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 0.4f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var rol = ps.rotationOverLifetime; rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(0.28f, 0.24f, 0.21f), 0f), new GradientColorKey(new Color(0.14f, 0.13f, 0.13f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.90f, 0.72f), new GradientAlphaKey(0f, 1f) });
        SetFlipbook(ps, 2, 2, randomSingleFrame: true);
    }

    private static void BuildGroundScorch(Transform root, Material mat)
    {
        var ps = CreateLayer(root, "L8_GroundScorch", new Vector3(0f, 0.05f, 0f), mat, ParticleSystemRenderMode.HorizontalBillboard, sortFudge: 8);
        var m = ps.main;
        m.duration = 5.6f;
        m.startLifetime = 5.5f;
        m.startSpeed = 0f;
        m.startSize = 4.6f;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        SetBurst(ps, new ParticleSystem.Burst(0.03f, 1));

        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = MakeGrad(
            new[] { new GradientColorKey(new Color(0.08f, 0.07f, 0.06f), 0f), new GradientColorKey(new Color(0.06f, 0.06f, 0.06f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.03f), new GradientAlphaKey(0.56f, 0.68f), new GradientAlphaKey(0f, 1f) });
    }
}
