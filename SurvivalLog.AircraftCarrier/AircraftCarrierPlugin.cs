using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.Injection;
using SurvivalLog.DefenseShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航空母舰防线：门外 9×3 航母、3 阶升级、8 架独立武装无人机与 VLS 垂发导弹。</summary>
[BepInPlugin(Guid, Name, Version)]
public sealed class AircraftCarrierPlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.aircraftcarrier";
    public const string Name = "AircraftCarrier";
    public const string Version = "1.1.0";

    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<float> DetectionRange;
    internal static ConfigEntry<bool> VlsEnabled;
    internal static ConfigEntry<float> DroneScale;
    internal static ConfigEntry<bool> AmmoConsumeEnabled;
    internal static ConfigEntry<bool> SfxEnabled;
    internal static ConfigEntry<float> SfxVolume;
    internal static CarrierSaveStore SaveStore;

    public override void Load()
    {
        Log = base.Log;
        DefenseHost.Trace = Trace;
        DefenseHost.SlotKey = () => WorldGeneration.Key;

        Enabled = Config.Bind("General", "Enabled", true, "总开关：false=停用航母逻辑与表注入（重启后完全干净）。");
        DetectionRange = Config.Bind("Combat", "DetectionRange", CarrierRules.BaseDetectionRange,
            new ConfigDescription("无人机基础侦测半径（米；火力研发科技可额外提升最高 +60%）。", new AcceptableValueRange<float>(6f, 24f)));
        VlsEnabled = Config.Bind("Combat", "VlsEnabled", true, "启用 VLS 垂发追踪导弹（航母 Lv3 解锁）。");
        DroneScale = Config.Bind("Combat", "DroneScale", 1.0f,
            new ConfigDescription("舰载无人机视觉缩放系数。", new AcceptableValueRange<float>(0.7f, 1.3f)));
        AmmoConsumeEnabled = Config.Bind("Combat", "AmmoConsumeEnabled", true, "无人机攻击消耗载弹量并在归零时自动返航补弹。");
        SfxEnabled = Config.Bind("Combat", "SfxEnabled", true, "启用无人机开火、爆炸、燃烧、补弹与 VLS 巡航导弹 3D 战斗音效（倍速自适应防刺耳）。");
        SfxVolume = Config.Bind("Combat", "SfxVolume", 0.85f,
            new ConfigDescription("航母战斗音效音量倍率。", new AcceptableValueRange<float>(0.2f, 1.0f)));

        var savePath = Path.Combine(Paths.ConfigPath, "AircraftCarrier_save.json");
        SaveStore = new CarrierSaveStore(savePath, Trace);
        SaveStore.Load();

        ModDevices.Register(CarrierConfig.Def);

        // 逐类挂载 + 异常隔离
        var harmony = new HarmonyLib.Harmony(Guid);
        var mounted = 0;
        var failed = 0;
        foreach (var t in typeof(AircraftCarrierPlugin).Assembly.GetTypes())
        {
            if (!t.IsClass || !t.IsDefined(typeof(HarmonyLib.HarmonyPatch), false)) continue;
            try { harmony.CreateClassProcessor(t).Patch(); mounted++; }
            catch (Exception e) { failed++; Trace("patch 挂载失败 " + t.Name + ": " + e.Message); }
        }
        Trace($"[AC] patches mounted={mounted} failed={failed}");

        RegisterIl2CppTypes();

        var go = new GameObject("AircraftCarrier.Ticker");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<AcTicker>();

        var fastGo = new GameObject("AircraftCarrier.FastTicker");
        Object.DontDestroyOnLoad(fastGo);
        fastGo.AddComponent<AcFastTicker>();

        SurvivalLog.ModShared.WelcomeTip.Install(Log);

        Trace($"loaded: cfg={Enabled.Value} det={DetectionRange.Value} vls={VlsEnabled.Value}");
        Log.LogInfo("[AircraftCarrier] 航空母舰防线 loaded");
    }

    private static void RegisterIl2CppTypes()
    {
        Register<AcTicker>();
        Register<AcFastTicker>();
        Register<CarrierController>();
        Register<DroneUnit>();
    }

    private static void Register<T>() where T : class
    {
        if (!ClassInjector.IsTypeRegisteredInIl2Cpp<T>())
            ClassInjector.RegisterTypeInIl2Cpp<T>();
    }

    internal static void SaveProgress()
    {
        try { SaveStore?.Save(); }
        catch (Exception e) { Trace("[AC] SaveStore.Save: " + e.Message); }
    }

    internal static void Trace(string line)
    {
        try
        {
            var p = Path.Combine(Paths.BepInExRootPath, "AircraftCarrier_trace.txt");
            File.AppendAllText(p, $"[{DateTime.Now:HH:mm:ss}] {line}\n");
        }
        catch { }
    }
}

/// <summary>世界代数：战斗世界从无到有时自增（主菜单进档即新槽位），避免自动保存换档名误判。</summary>
internal static class WorldGeneration
{
    private static bool _prev;
    private static int _gen;

    internal static string Key => "world#" + _gen;

    internal static void Poll()
    {
        try
        {
            var created = BaseSingleton<BattleLogicWorld>.IsInstanceCreated;
            if (created && !_prev)
            {
                _gen++;
                CarrierCombatHelper.ClearAll();
                VlsMissileFx.ClearAll();
                MissileExplosionFx.ClearAll();
                DroneWeaponFx.ClearAll();
                CarrierAudio.ClearAll();
                AircraftCarrierPlugin.SaveStore?.MergeMaxInto(Key);
            }
            _prev = created;
        }
        catch { }
    }
}

internal sealed class AcTicker : MonoBehaviour
{
    private float _acc;
    public AcTicker(IntPtr p) : base(p) { }
    public AcTicker() { }

    public void Update()
    {
        WorldGeneration.Poll();
        var dt = Time.deltaTime;
        DroneWeaponFx.Tick(dt);
        MissileExplosionFx.Tick(dt);
        VlsMissileFx.Tick(dt);
        CarrierCombatHelper.TickBurns(dt);
        CarrierSelectionHook.Tick();
        CarrierWebUi.Tick();

        _acc += Time.unscaledDeltaTime;
        if (_acc < 2f) return;
        _acc = 0f;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;
        try { CarrierBiteRule.OnStep(); } catch (Exception e) { AircraftCarrierPlugin.Trace("ticker Bite: " + e.Message); }
        try { DeviceRepairRule.OnStep(); } catch (Exception e) { AircraftCarrierPlugin.Trace("ticker Repair: " + e.Message); }
        var green = false;
        try { green = CarrierConfig.TryInjectFast(); } catch (Exception e) { AircraftCarrierPlugin.Trace("ticker Inject: " + e.Message); }
        if (green)
        {
            try { DeviceModelHeal.HealModellessDevices(); } catch (Exception e) { AircraftCarrierPlugin.Trace("ticker Heal: " + e.Message); }
        }
    }

    public void LateUpdate()
    {
        DroneWeaponFx.LateTick();
    }
}

internal sealed class AcFastTicker : MonoBehaviour
{
    private float _acc;
    private bool _retired;
    public AcFastTicker(IntPtr p) : base(p) { }
    public AcFastTicker() { }

    public void Update()
    {
        if (_retired) return;
        _acc += Time.unscaledDeltaTime;
        if (_acc < 0.25f) return;
        _acc = 0f;
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;
        var green = false;
        try { green = CarrierConfig.TryInjectFast(); } catch (Exception e) { AircraftCarrierPlugin.Trace("fast-inject: " + e.Message); }
        if (green)
        {
            _retired = true;
            try { gameObject.SetActive(false); } catch { }
            AircraftCarrierPlugin.Trace("[AC] fast-inject armed->retired");
        }
    }
}
