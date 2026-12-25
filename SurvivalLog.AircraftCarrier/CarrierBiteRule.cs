using System;
using System.Collections.Generic;
using System.Reflection;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;
using SurvivalLog.DefenseShared;
using SurvivalLog.ModShared;

namespace SurvivalLog.AircraftCarrier;

/// <summary>登记全部僵尸可啃咬航空母舰（99020），实际咬伤时置 0 交官方 AttackValue 兜底。</summary>
internal static class CarrierBiteRule
{
    private const string AttackRuleKey = "TowerZombieAttackDevice";
    private static bool _done;
    private static int _injects;
    internal static Zombie BitingZombie;

    internal static void OnStep()
    {
        if (_done) return;
        try
        {
            var dict = BagTable.Cm()?._Config_GlobalSetting_Dict;
            if (dict == null || dict.Count == 0) return;
            if (!dict.TryGetValue(AttackRuleKey, out var row) || row == null || string.IsNullOrEmpty(row.Params3))
            {
                _done = true;
                return;
            }
            var raw = row.Params3;
            if (raw.Contains(CarrierConfig.Id + ":")) return;

            var zDict = BagTable.Cm()?._Config_TowerZombieType_Dict;
            if (zDict == null || zDict.Count == 0) return;
            var adds = new List<string>();
            foreach (var pair in zDict) adds.Add(pair.Key + ":" + CarrierConfig.Id + ":1");
            if (adds.Count == 0) return;
            if (++_injects > 10) { _done = true; return; }
            row.Params3 = raw.TrimEnd(';') + ";" + string.Join(";", adds);
            AircraftCarrierPlugin.Trace($"[AC] biteRule +{adds.Count} 条");
        }
        catch (Exception e)
        {
            _done = true;
            AircraftCarrierPlugin.Trace("[AC] biteRule: " + e.Message);
        }
    }

    [HarmonyPatch]
    private static class BiteWindowPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(TowerCombatManager), "ApplyZombieBite", new[] { typeof(Zombie) });

        private static void Prefix(Zombie zombie) => BitingZombie = zombie;
        private static void Postfix() => BitingZombie = null;
    }

    [HarmonyPatch]
    private static class DeviceBiteDamagePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(TowerCombatManager), "GetDeviceBiteDamage", new[] { typeof(int), typeof(int) });

        private static void Postfix(int __1, ref int __result)
        {
            if (BitingZombie != null && ModDevices.BiteByAll(__1)) __result = 0;
        }
    }
}
