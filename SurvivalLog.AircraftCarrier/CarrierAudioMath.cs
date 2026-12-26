using System;

namespace SurvivalLog.AircraftCarrier;

internal enum CarrierSfxKind
{
    BulletFire = 0,
    BulletHit = 1,
    ExplosiveFire = 2,
    ExplosiveBoom = 3,
    IncendiaryFire = 4,
    IncendiaryBoom = 5,
    VlsLaunch = 6,
    VlsBoom = 7,
    DroneReload = 8
}

/// <summary>倍速友好音效纯计算核（纯托管 BCL）：真实墙钟间隔展宽、高频只降不升防刺耳、音量严格钳制 [0.05, 1.0]。</summary>
internal static class CarrierAudioMath
{
    private static float SpeedExcess(float timeScale) =>
        Math.Clamp((Math.Max(1f, timeScale) - 1f) / 4f, 0f, 1f);

    /// <summary>真实墙钟最小节流间隔：倍速越高、高频音效间隔越宽（最多 ×1.45），防止 8 机高倍速叠成电锯啸叫。</summary>
    internal static float ComputeSpeedAdjustedInterval(float baseInterval, float timeScale, bool isHighFreq)
    {
        var b = Math.Max(0.05f, baseInterval);
        var ex = SpeedExcess(timeScale);
        var scale = isHighFreq ? (1f + 0.45f * ex) : (1f + 0.15f * ex);
        return (float)Math.Round(b * scale, 3, MidpointRounding.AwayFromZero);
    }

    /// <summary>倍速自适应音高：绝不随倍速升调，反而向低频柔化（高频最多 -0.08、重音最多 -0.04），叠加微抖消除机械共振。</summary>
    internal static float ComputeSpeedAdjustedPitch(float basePitch, float timeScale, float jitterUnit, bool isHighFreq)
    {
        var ex = SpeedExcess(timeScale);
        var drop = isHighFreq ? (0.08f * ex) : (0.04f * ex);
        var jitter = Math.Clamp(jitterUnit, -1f, 1f) * (isHighFreq ? 0.035f : 0.03f);
        var pitch = basePitch - drop + jitter;
        return Math.Clamp((float)Math.Round(pitch, 3, MidpointRounding.AwayFromZero), 0.84f, 1.06f);
    }

    /// <summary>倍速自适应音量：高频连射在高倍速下平滑柔化至最低 ×0.62，重爆保持扎实；严格钳制在 FMOD 有效区间 [0.05, 1.0]。</summary>
    internal static float ComputeSpeedAdjustedVolume(float baseVolume, float userVolume, float timeScale, bool isHighFreq)
    {
        var ex = SpeedExcess(timeScale);
        var speedMul = isHighFreq ? (1f - 0.38f * ex) : (1f - 0.18f * ex);
        var vol = Math.Max(0f, baseVolume) * Math.Clamp(userVolume, 0f, 1f) * speedMul;
        return Math.Clamp((float)Math.Round(vol, 3, MidpointRounding.AwayFromZero), 0.05f, 1.00f);
    }
}
