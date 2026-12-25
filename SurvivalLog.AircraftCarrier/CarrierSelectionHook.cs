using System;
using System.Reflection;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Show;
using GameCore.HotUpdate.ReduxUI;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>两步原生交互：① 航母 SelectMenu 注入「航母总控」免跑动直开；② 无人机先选中亮光环+小按钮，再开弹窗。</summary>
internal static class CarrierSelectionHook
{
    internal static CarrierController SelectedCarrier { get; private set; }
    internal static DroneUnit SelectedDrone { get; private set; }

    internal static void ClearDroneSelection()
    {
        if (SelectedDrone != null) SelectedDrone.SetSelected(false);
        SelectedDrone = null;
        CarrierWebUi.HidePopover();
    }

    internal static void Tick()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CarrierWebUi.IsOpen) { CarrierWebUi.Close(); return; }
                if (SelectedDrone != null) { ClearDroneSelection(); return; }
            }
            if (CarrierWebUi.IsOpen) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (CarrierWebUi.IsPopoverVisible && IsNearPopover(Input.mousePosition)) return;
            if (DroneUnit.ActiveUnits.Count == 0) { if (SelectedDrone != null) ClearDroneSelection(); return; }

            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            var hits = Physics.RaycastAll(ray, 200f);

            DroneUnit bestDrone = null;
            var bestDist = float.MaxValue;
            if (hits != null)
            {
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
            }

            if (bestDrone != null && bestDrone.Owner != null)
            {
                if (SelectedDrone != null && SelectedDrone != bestDrone) SelectedDrone.SetSelected(false);
                SelectedDrone = bestDrone;
                SelectedCarrier = bestDrone.Owner;
                bestDrone.SetSelected(true);
                CarrierWebUi.ShowDroneMenu(bestDrone);
                AircraftCarrierPlugin.Trace($"[AC] drone selected #{bestDrone.PadIndex + 1}");
            }
            else if (SelectedDrone != null)
            {
                ClearDroneSelection();
            }
        }
        catch { }
    }

    private static bool IsNearPopover(Vector3 mousePos)
    {
        if (SelectedDrone == null) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        var sp = cam.WorldToScreenPoint(SelectedDrone.transform.position + Vector3.up * 0.35f);
        return Mathf.Abs(mousePos.x - sp.x) < 150f && Mathf.Abs(mousePos.y - sp.y) < 110f;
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
            ClearDroneSelection();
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

        private static void Postfix(long __0)
        {
            try
            {
                if (!BaseSingleton<BattleShowWorld>.IsInstanceCreated) return;
                var model = BaseSingleton<BattleShowWorld>.Instance?._AgentModelManager?.GetAgentModel(__0);
                if (model == null || model.Obj == null) return;
                var ctrl = model.Obj.GetComponentInChildren<CarrierController>();
                if (ctrl == null) return;
                ctrl.BindLogicId(model.logicInstanceId);
                SelectedCarrier = ctrl;
                AircraftCarrierPlugin.Trace($"[AC] carrier selected key={ctrl.SaveKey} logicId={model.logicInstanceId}");
            }
            catch { }
        }
    }

    [HarmonyPatch]
    private static class SelectMenuOpenPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(Reducer_Web_SelectMenu), "RA_Open");

        private static void Prefix(Ac_SelectMenu_Open __0)
        {
            try
            {
                if (__0 == null || __0.FurnitureConfigId != CarrierConfig.Id) return;
                ClearDroneSelection();
                var ctrl = FindCarrierByLogicId(__0.FurnitureLogicId);
                if (ctrl != null) { ctrl.BindLogicId(__0.FurnitureLogicId); SelectedCarrier = ctrl; }

                var list = __0.BtnDataList;
                if (list == null) return;
                var hasBtn = false;
                for (var i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].FurnitureFuncId == CarrierConfig.CommandFuncId)
                    { hasBtn = true; break; }
                }
                if (!hasBtn)
                {
                    var btn = new BattleSelectBtnData
                    {
                        Index = 0,
                        FurnitureFuncId = CarrierConfig.CommandFuncId,
                        BtnType = BattleSelectBtnType.FurnitureFunc,
                        IsVisible = true,
                        IsLocked = false,
                        BtnName = "航母总控",
                        BtnTips = "打开航空母舰总控台，升阶航母并管理 8 架无人机",
                        BtnIcon = "../../Res/icon/icon_line_upgrade.png",
                        IsPriority = true
                    };
                    list.Insert(0, btn);
                    for (var i = 0; i < list.Count; i++)
                        if (list[i] != null) list[i].Index = i;
                }
                AircraftCarrierPlugin.Trace($"[AC] SelectMenu open cfg={__0.FurnitureConfigId} btns={list.Count} injected={!hasBtn}");
            }
            catch (Exception e)
            {
                AircraftCarrierPlugin.Trace("[AC] SelectMenuOpen: " + e.Message);
            }
        }
    }

    [HarmonyPatch]
    private static class TryDispatchNoRolePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(Reducer_Web_SelectMenu), "TryDispatchWithoutLeadingRole", new[] { typeof(int), typeof(long) });

        private static bool Prefix(int __0, long __1, ref bool __result)
        {
            if (__0 != CarrierConfig.CommandFuncId) return true;
            HandleCommandFunc(__1, __0);
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    private static class ExecuteSelectMenuPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(Reducer_Web_SelectMenu), "ExecuteSelectMenuFunction",
                new[] { typeof(long), typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion) });

        private static bool Prefix(long __0, int __1) => HandleCommandFunc(__0, __1);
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
