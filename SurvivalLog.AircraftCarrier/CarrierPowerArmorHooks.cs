using System;
using System.Reflection;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母真实电网动态功耗（随等级/无人机数递增、受能耗优化科技减免）与护甲增强百分比减伤挂钩。</summary>
internal static class CarrierPowerArmorHooks
{
    private static PowerManager Pm() =>
        BaseSingleton<BattleLogicWorld>.IsInstanceCreated ? BaseSingleton<BattleLogicWorld>.Instance?._PowerManager : null;

    internal static bool IsCarrierPowered(CarrierController c)
    {
        if (c == null) return false;
        try
        {
            var pm = Pm();
            if (pm == null) return true;
            // 注意：IsInPowerOutage() 仅表示灾后市政停电（Tag="NoPower"），家里自发电时仍为 true；
            // IsPowerOff() 才是真正判断自家电网断电（HasTag("NoPower") && !IsAllPowered）。
            if (pm.IsPowerOff()) return false;
            if (c.LogicInstanceId != 0 && !pm.IsConsumerOn(c.LogicInstanceId, 0)) return false;
            return true;
        }
        catch { return true; }
    }

    internal static string DescribePowerState(CarrierController c)
    {
        try
        {
            var pm = Pm();
            if (pm == null) return "pm=null";
            var sw = c != null && c.LogicInstanceId != 0 ? pm.IsConsumerOn(c.LogicInstanceId, 0) : true;
            return $"pmOff={pm.IsPowerOff()} allPwr={pm.IsAllPowered} sw={sw}";
        }
        catch { return "err"; }
    }

    internal static void RegisterAndRefreshPower(CarrierController c, Furniture f)
    {
        if (c == null || f == null) return;
        try
        {
            var pm = Pm();
            if (pm == null) return;
            pm.EnsureConsumerDefault(f.InstanceId, true);
            pm.SyncConsumerPoweredOnSpawn(f);
            pm.RefreshBudgetAndPanel();
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] RegisterPower: " + e.Message); }
    }

    internal static void NotifyPowerGridChanged()
    {
        try { Pm()?.RefreshBudgetAndPanel(); }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] RefreshPower: " + e.Message); }
    }

    internal static CarrierController FindCarrierForLogicId(long instanceId)
    {
        CarrierController fallback = null;
        for (var i = 0; i < CarrierController.AllCarriers.Count; i++)
        {
            var c = CarrierController.AllCarriers[i];
            if (c == null) continue;
            if (instanceId != 0 && c.LogicInstanceId == instanceId) return c;
            if (fallback == null && c.transform.position.sqrMagnitude > 0.01f) fallback = c;
        }
        if (instanceId != 0)
        {
            try
            {
                var agent = BaseSingleton<BattleLogicWorld>.IsInstanceCreated
                    ? BaseSingleton<BattleLogicWorld>.Instance?._AgentManager?.GetAgent(instanceId)
                    : null;
                var f = agent?.TryCast<Furniture>();
                if (f != null && f.AgentConfigId == CarrierConfig.Id && fallback != null)
                {
                    if (fallback.LogicInstanceId == 0) fallback.BindLogicId(instanceId);
                    return fallback;
                }
            }
            catch { }
            return null;
        }
        return fallback;
    }

    [HarmonyPatch]
    private static class EffectivePowerCostPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(PowerManager), "GetEffectivePowerCost", new[] { typeof(Config_Furniture), typeof(long) });

        private static void Postfix(Config_Furniture __0, long __1, ref float __result)
        {
            try
            {
                if (__0 == null || __0.ID != CarrierConfig.Id || __0.PowerCost <= 0 || __result <= 0f) return;
                if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;

                var c = FindCarrierForLogicId(__1);
                var wantBase = c != null ? c.CurrentPowerCost : CarrierRules.StandbyBasePowerCost;
                __result *= wantBase / (float)__0.PowerCost;
            }
            catch { }
        }
    }

    [HarmonyPatch]
    private static class ArmorDamageReductionPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(FurnitureDurabilityComponent), "TakeDamage",
                new[] { typeof(int), typeof(bool), typeof(string), typeof(bool) });

        private static bool Prefix(FurnitureDurabilityComponent __instance, ref int __0, bool __1, bool __3)
        {
            try
            {
                // 官方约定：damage < 0 为扣血受伤，damage > 0 为加血/升上限补血；isRepair(__1) 或 bypassShield(__3) 放行
                if (__instance == null || __1 || __3 || __0 >= 0) return true;
                if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return true;

                var ownerId = __instance.ownerInstanceId;
                if (ownerId == 0) return true;
                var c = FindCarrierForLogicId(ownerId);
                if (c == null) return true;

                var reduce = CarrierRules.GetArmorDamageReduction(c.SaveData.GetTech(CarrierTechType.Armor));
                if (reduce <= 0f) return true;

                var dealt = c.ApplyArmorMitigation(-__0, reduce);
                if (dealt <= 0) return false;
                __0 = -dealt;
            }
            catch { }
            return true;
        }
    }
}
