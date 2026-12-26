using System;
using GameCore.HotUpdate;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母全武器原生 FMOD 3D 战斗音效调度器：多武器分层音色 + 真实时间节流 + 并发预算 + 倍速防刺耳保护。</summary>
internal static class CarrierAudio
{
    private const int KindCount = 9;
    private const float GlobalWindowSec = 0.24f;
    private const int GlobalSoftCap = 6;
    private const int GlobalHardCap = 9;

    private const string SfxBulletFire    = "event:/Battle/Model/Human/Attack/Tower_Fire_Autogun_01";
    private const string SfxExplosiveFire = "event:/Battle/Model/Human/Attack/Tower_StunGrenade_Throw_01";
    private const string SfxIncendiaryFire = "event:/Battle/Model/Human/Attack/Molotov_Ignite";
    private const string SfxVlsLaunch     = "event:/TimeLine/VetEnd_MissileLaunch_01";
    private const string SfxVlsBoomMain   = "event:/TimeLine/VetEnd_FarExplosion_01";
    private const string SfxVlsBoomWave   = "event:/TimeLine/VetEnd_BlastWave_01";
    private const string SfxDroneReload   = "event:/Battle/Model/Human/Attack/Tower_Gun_Reload_01";

    private static readonly string[] SfxBulletHits =
    {
        "event:/Battle/Model/Human/Attack/Tower_Hit_Auto_01",
        "event:/Battle/Model/Human/Attack/Tower_Hit_Auto_02",
        "event:/Battle/Model/Human/Attack/Tower_Hit_Auto_03"
    };

    private static readonly string[] SfxExplosiveBooms =
    {
        "event:/Battle/Model/Human/Attack/Tower_Trap_Explode_01",
        "event:/Battle/Model/Human/Attack/Tower_StunGrenade_Explode_01"
    };

    private static readonly string[] SfxIncendiaryBooms =
    {
        "event:/Battle/Model/Human/Attack/Molotov_Break",
        "event:/Battle/Model/Human/Attack/Tower_Ditch_Ignite_01"
    };

    private static readonly float[] LastKindTime = new float[KindCount];
    private static readonly float[] RecentTimes = new float[GlobalHardCap];
    private static int _recentHead, _bulletHitIdx, _expBoomIdx, _incBoomIdx;
    private static bool _errTraced;

    static CarrierAudio() => ClearAll();

    internal static void ClearAll()
    {
        for (var i = 0; i < LastKindTime.Length; i++) LastKindTime[i] = -99f;
        for (var i = 0; i < RecentTimes.Length; i++) RecentTimes[i] = -99f;
        _recentHead = 0;
    }

    internal static void PlayBulletFire(Vector3 pos) =>
        Play(CarrierSfxKind.BulletFire, SfxBulletFire, pos, baseInterval: 0.11f, baseVol: 0.56f, basePitch: 0.98f, isHighFreq: true, priority: 2);

    internal static void PlayBulletHit(Vector3 pos)
    {
        var path = SfxBulletHits[_bulletHitIdx++ % SfxBulletHits.Length];
        Play(CarrierSfxKind.BulletHit, path, pos, baseInterval: 0.17f, baseVol: 0.40f, basePitch: 0.98f, isHighFreq: true, priority: 1);
    }

    internal static void PlayExplosiveFire(Vector3 pos) =>
        Play(CarrierSfxKind.ExplosiveFire, SfxExplosiveFire, pos, baseInterval: 0.18f, baseVol: 0.50f, basePitch: 0.96f, isHighFreq: false, priority: 2);

    internal static void PlayExplosiveBoom(Vector3 pos)
    {
        var path = SfxExplosiveBooms[_expBoomIdx++ % SfxExplosiveBooms.Length];
        Play(CarrierSfxKind.ExplosiveBoom, path, pos, baseInterval: 0.22f, baseVol: 0.78f, basePitch: 0.95f, isHighFreq: false, priority: 4);
    }

    internal static void PlayIncendiaryFire(Vector3 pos) =>
        Play(CarrierSfxKind.IncendiaryFire, SfxIncendiaryFire, pos, baseInterval: 0.20f, baseVol: 0.52f, basePitch: 0.98f, isHighFreq: false, priority: 2);

    internal static void PlayIncendiaryBoom(Vector3 pos)
    {
        var path = SfxIncendiaryBooms[_incBoomIdx++ % SfxIncendiaryBooms.Length];
        Play(CarrierSfxKind.IncendiaryBoom, path, pos, baseInterval: 0.24f, baseVol: 0.72f, basePitch: 0.96f, isHighFreq: false, priority: 3);
    }

    internal static void PlayVlsLaunch(Vector3 pos) =>
        Play(CarrierSfxKind.VlsLaunch, SfxVlsLaunch, pos, baseInterval: 0.35f, baseVol: 0.92f, basePitch: 0.97f, isHighFreq: false, priority: 5);

    internal static void PlayVlsBoom(Vector3 pos)
    {
        if (Play(CarrierSfxKind.VlsBoom, SfxVlsBoomMain, pos, baseInterval: 0.35f, baseVol: 0.98f, basePitch: 0.94f, isHighFreq: false, priority: 5))
            EmitFmod3d(SfxVlsBoomWave, pos, 0.72f, 0.93f, isHighFreq: false);
    }

    internal static void PlayDroneReload(Vector3 pos) =>
        Play(CarrierSfxKind.DroneReload, SfxDroneReload, pos, baseInterval: 0.45f, baseVol: 0.36f, basePitch: 1.00f, isHighFreq: true, priority: 1);

    private static bool Play(CarrierSfxKind kind, string eventPath, Vector3 pos, float baseInterval, float baseVol, float basePitch, bool isHighFreq, int priority)
    {
        if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return false;
        if (AircraftCarrierPlugin.SfxEnabled != null && !AircraftCarrierPlugin.SfxEnabled.Value) return false;

        var now = Time.unscaledTime;
        var speed = Mathf.Max(1f, Time.timeScale);
        var minGap = CarrierAudioMath.ComputeSpeedAdjustedInterval(baseInterval, speed, isHighFreq);
        var idx = (int)kind;
        if (now - LastKindTime[idx] < minGap) return false;

        var activeInWindow = CountRecentVoices(now);
        var cap = priority >= 4 ? GlobalHardCap : GlobalSoftCap;
        if (activeInWindow >= cap) return false;

        LastKindTime[idx] = now;
        RecordVoice(now);
        return EmitFmod3d(eventPath, pos, baseVol, basePitch, isHighFreq);
    }

    private static bool EmitFmod3d(string eventPath, Vector3 pos, float baseVol, float basePitch, bool isHighFreq)
    {
        try
        {
            var speed = Mathf.Max(1f, Time.timeScale);
            var userVol = AircraftCarrierPlugin.SfxVolume != null ? AircraftCarrierPlugin.SfxVolume.Value : 0.85f;
            var vol = CarrierAudioMath.ComputeSpeedAdjustedVolume(baseVol, userVol, speed, isHighFreq);
            var jitter = UnityEngine.Random.Range(-1f, 1f);
            var pitch = CarrierAudioMath.ComputeSpeedAdjustedPitch(basePitch, speed, jitter, isHighFreq);
            EventDispatcherTools.NotifyGlobal(EnumNotify_Fmod.Fmod_PlayBattleActionVaried, eventPath, pos, -1L, "", vol, pitch);
            return true;
        }
        catch (Exception e)
        {
            if (!_errTraced)
            {
                _errTraced = true;
                AircraftCarrierPlugin.Trace("[AC] CarrierAudio: " + e.Message);
            }
            return false;
        }
    }

    private static int CountRecentVoices(float now)
    {
        var cnt = 0;
        for (var i = 0; i < RecentTimes.Length; i++)
            if (now - RecentTimes[i] <= GlobalWindowSec) cnt++;
        return cnt;
    }

    private static void RecordVoice(float now)
    {
        RecentTimes[_recentHead] = now;
        _recentHead = (_recentHead + 1) % RecentTimes.Length;
    }
}
