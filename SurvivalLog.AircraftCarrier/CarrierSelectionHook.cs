using System;
using System.Reflection;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Show;
using GameCore.HotUpdate.ReduxUI;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>双入口选择：① 拦截原生家具按钮「航母总控」（99021）打开总控台；② 左键直击无人机打开单机武装页。</summary>
internal static class CarrierSelectionHook
{
    internal static CarrierController SelectedCarrier { get; private set; }

    internal static void ClearSelection() => SelectedCarrier = null;

    internal static void Tick()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.Escape) && CarrierWebUi.IsOpen)
            {
                CarrierWebUi.Close();
                return;
            }
            if (CarrierWebUi.IsOpen) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (DroneUnit.ActiveUnits.Count == 0) return;

            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            var hits = Physics.RaycastAll(ray, 200f);
            if (hits == null || hits.Length == 0) return;

            DroneUnit bestDrone = null;
            var bestDist = float.MaxValue;
            for (var i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                var d = h.collider.GetComponent<DroneUnit>() ?? h.collider.GetComponentInParent<DroneUnit>();
                if (d != null && h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestDrone = d;
                }
            }
            if (bestDrone != null && bestDrone.Owner != null)
            {
                SelectedCarrier = bestDrone.Owner;
                CarrierWebUi.OpenDrone(bestDrone.Owner, bestDrone.PadIndex);
            }
        }
        catch { }
    }

    internal static void OnFurnitureSelected(long showId)
    {
        try
        {
            if (!BaseSingleton<BattleShowWorld>.IsInstanceCreated) return;
            var mgr = BaseSingleton<BattleShowWorld>.Instance?._AgentModelManager;
            var model = mgr != null ? mgr.GetAgentModel(showId) : null;
            if (model == null || model.Obj == null) return;
            var ctrl = model.Obj.GetComponentInChildren<CarrierController>();
            if (ctrl == null) return;
            ctrl.BindLogicId(model.logicInstanceId);
            SelectedCarrier = ctrl;
            AircraftCarrierPlugin.Trace($"[AC] carrier selected key={ctrl.SaveKey} logicId={model.logicInstanceId}");
        }
        catch { }
    }

    private static CarrierController FindCarrierByLogicId(long logicId)
    {
        CarrierController fallback = null;
        for (var i = 0; i < CarrierController.AllCarriers.Count; i++)
        {
            var c = CarrierController.AllCarriers[i];
            if (c == null) continue;
            if (logicId != 0 && c.LogicInstanceId == logicId) return c;
            if (c.transform.position.sqrMagnitude > 0.01f) fallback ??= c;
        }
        return SelectedCarrier ?? fallback;
    }

    private static bool HandleCommandFunc(long logicId, int funcId)
    {
        if (funcId != CarrierConfig.CommandFuncId) return true;
        try
        {
            var ctrl = FindCarrierByLogicId(logicId);
            if (ctrl == null)
            {
                AircraftCarrierPlugin.Trace($"[AC] func 99021 miss logicId={logicId}");
                return false;
            }
            ctrl.BindLogicId(logicId);
            SelectedCarrier = ctrl;
            CarrierWebUi.OpenCarrier(ctrl);
            AircraftCarrierPlugin.Trace($"[AC] func 99021 -> open carrier key={ctrl.SaveKey}");
            return false;
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] HandleCommandFunc: " + e.Message);
            return false;
        }
    }

    [HarmonyPatch]
    private static class SelectFurniturePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(AgentModelManager), "OnSelectFurnitureShow", new[] { typeof(long), typeof(long) });

        private static void Postfix(long __0) => OnFurnitureSelected(__0);
    }

    [HarmonyPatch]
    private static class ExecuteFuncPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(BaseStateReducer), "ExecuteFurnitureFunction",
                new[] { typeof(long), typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion), typeof(long) });

        private static bool Prefix(long __0, int __1) => HandleCommandFunc(__0, __1);
    }

    [HarmonyPatch]
    private static class ExecuteFuncSimplePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(BaseStateReducer), "ExecuteFurnitureFunctionSimple",
                new[] { typeof(long), typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion) });

        private static bool Prefix(long __0, int __1) => HandleCommandFunc(__0, __1);
    }
}
