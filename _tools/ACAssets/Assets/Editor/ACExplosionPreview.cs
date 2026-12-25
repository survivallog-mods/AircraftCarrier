using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>按游戏实机 40° 俯角渲染导弹爆炸 6 帧分镜（白天 + 黑夜）供离线视觉自审。</summary>
public static class ACExplosionPreview
{
    private const string ReviewDir = @"E:\Game\Mod\survivallog-mods\AircraftCarrier\work\nimitz\review";
    private static readonly float[] Times = { 0.04f, 0.14f, 0.30f, 0.65f, 1.20f, 2.20f };

    public static void RenderOnly()
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CarrierBundle/MissileExplosionPrefab.prefab");
        RenderAll(prefab);
    }

    public static void RenderAll(GameObject explosionPrefab)
    {
        if (explosionPrefab == null) return;
        Directory.CreateDirectory(ReviewDir);
        RenderSheet(explosionPrefab, isNight: false, Path.Combine(ReviewDir, "explosion_day.png"));
        RenderSheet(explosionPrefab, isNight: true, Path.Combine(ReviewDir, "explosion_night.png"));
    }

    private static void RenderSheet(GameObject prefab, bool isNight, string outPath)
    {
        const int fw = 640, fh = 360, cols = 3, rows = 2;

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sheet = new Texture2D(fw * cols, fh * rows, TextureFormat.RGBA32, false);
        SetupScene(isNight);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gMat.SetColor("_BaseColor", isNight ? new Color(0.08f, 0.085f, 0.098f) : new Color(0.28f, 0.30f, 0.28f));
        gMat.SetFloat("_Smoothness", isNight ? 0.38f : 0.14f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

        // 1.8m 人形比例参考柱，站在爆心旁 3.8m 处帮助校验尺度
        var refCol = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        refCol.transform.position = new Vector3(3.8f, 0.9f, 0f);
        refCol.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
        var rMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        rMat.SetColor("_BaseColor", new Color(0.52f, 0.55f, 0.58f));
        refCol.GetComponent<MeshRenderer>().sharedMaterial = rMat;

        var cam = new GameObject("ExpCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = isNight ? new Color(0.035f, 0.042f, 0.055f) : new Color(0.45f, 0.50f, 0.56f);
        cam.fieldOfView = 43f;
        cam.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
        cam.transform.position = new Vector3(0f, 1.1f, 0f) - cam.transform.forward * 12.2f;

        var blastLight = new GameObject("BlastLight").AddComponent<Light>();
        blastLight.type = LightType.Point;
        blastLight.color = new Color(1.0f, 0.74f, 0.36f);
        blastLight.range = 14f;
        blastLight.transform.position = new Vector3(0f, 0.85f, 0f);

        var inst = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        var systems = inst.GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in systems)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = 12345u;
        }

        var rt = new RenderTexture(fw, fh, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;
        var frameTex = new Texture2D(fw, fh, TextureFormat.RGBA32, false);

        for (var i = 0; i < Times.Length; i++)
        {
            var t = Times[i];
            foreach (var ps in systems)
                ps.Simulate(t, withChildren: false, restart: true, fixedTimeStep: false);

            var lt = Mathf.Clamp01(t / 0.38f);
            blastLight.intensity = t < 0.38f ? 14f * Mathf.Pow(1f - lt, 2.4f) : 0f;

            cam.Render();
            RenderTexture.active = rt;
            frameTex.ReadPixels(new Rect(0, 0, fw, fh), 0, 0);
            frameTex.Apply();
            RenderTexture.active = null;

            var col = i % cols;
            var row = rows - 1 - (i / cols);
            sheet.SetPixels(col * fw, row * fh, fw, fh, frameTex.GetPixels());
        }

        sheet.Apply();
        File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        Debug.Log($"[ACBundle] Explosion preview -> {outPath}");

        Object.DestroyImmediate(frameTex);
        Object.DestroyImmediate(sheet);
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(inst);
    }

    private static void SetupScene(bool isNight)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        if (isNight)
        {
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.14f, 0.20f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.085f, 0.115f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.040f, 0.050f);
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.74f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.30f, 0.32f);
        }
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = isNight ? 0.26f : 1.95f;
        sun.color = isNight ? new Color(0.56f, 0.68f, 0.90f) : new Color(1f, 0.97f, 0.92f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
    }
}
