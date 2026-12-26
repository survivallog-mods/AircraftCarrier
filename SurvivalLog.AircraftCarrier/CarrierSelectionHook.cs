using System;
using System.Reflection;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Show;
using GameCore.HotUpdate.ReduxUI;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>双模式两步交互：正常模式直接点航母/无人机弹浮窗；布局模式 SelectMenu 也注入「航母总控」。</summary>
internal static class CarrierSelectionHook
{
    private const float ClickMaxDragPx = 10f;
    private const float ClickMaxDuration = 0.40f;

    internal static CarrierController SelectedCarrier { get; private set; }
    internal static DroneUnit SelectedDrone { get; private set; }

    private static bool _lmbTracking, _lmbStartedOverUi, _lmbStartedInPopover;
    private static Vector2 _lmbDownPos;
    private static float _lmbDownTime;

    private static bool IsPointerOverGameUi()
    {
        try { return MouseRaycastService.IsPointerOverUI(); }
        catch { return false; }
    }

    internal static void ClearDroneSelection()
    {
        if (SelectedDrone != null) SelectedDrone.SetSelected(false);
        SelectedDrone = null;
    }

    internal static void ClearAllSelection()
    {
        ClearDroneSelection();
        CarrierWebUi.HidePopover();
    }

    internal static void Tick()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CarrierWebUi.IsOpen) { CarrierWebUi.Close(); return; }
                if (CarrierWebUi.IsPopoverVisible || SelectedDrone != null) { ClearAllSelection(); return; }
            }
            if (CarrierWebUi.IsOpen) { _lmbTracking = false; return; }
            if (CarrierWebUi.IsPopoverVisible
                && (Input.GetMouseButtonDown(1) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f))
            {
                ClearAllSelection();
                _lmbTracking = false;
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                var downPos = Input.mousePosition;
                var inPop = CarrierWebUi.IsPointerInPopoverRect(downPos);
                _lmbTracking = true;
                _lmbDownPos = downPos;
                _lmbDownTime = Time.unscaledTime;
                _lmbStartedInPopover = inPop;
                _lmbStartedOverUi = !inPop && IsPointerOverGameUi();
                return;
            }

            if (Input.GetMouseButton(0))
            {
                if (_lmbTracking && Vector2.Distance((Vector2)Input.mousePosition, _lmbDownPos) > ClickMaxDragPx)
                {
                    _lmbTracking = false;
                    if (!_lmbStartedInPopover && CarrierWebUi.IsPopoverVisible) ClearAllSelection();
                }
                return;
            }

            if (!Input.GetMouseButtonUp(0) || !_lmbTracking) return;
            _lmbTracking = false;
            // 点击落在浮窗按钮矩形内时，交给 WebView 处理 pointerdown，绝不当作点空地关闭
            if (_lmbStartedInPopover) return;
            if (_lmbStartedOverUi || IsPointerOverGameUi())
            {
                if (CarrierWebUi.IsPopoverVisible) ClearAllSelection();
                return;
            }
            if (Vector2.Distance((Vector2)Input.mousePosition, _lmbDownPos) > ClickMaxDragPx
                || Time.unscaledTime - _lmbDownTime > ClickMaxDuration)
                return;

            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            var hits = Physics.RaycastAll(ray, 200f);

            DroneUnit bestDrone = null;
            var bestDroneDist = float.MaxValue;
            CarrierController bestCarrier = null;
            var bestCarrierDist = float.MaxValue;

            if (hits != null)
            {
                for (var i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    if (h.collider == null) continue;
                    var d = h.collider.GetComponent<DroneUnit>() ?? h.collider.GetComponentInParent<DroneUnit>();
                    if (d != null && h.distance < bestDroneDist)
                    {
                        bestDroneDist = h.distance;
                        bestDrone = d;
                        continue;
                    }
                    var c = h.collider.GetComponent<CarrierController>() ?? h.collider.GetComponentInParent<CarrierController>();
                    if (c != null && c.transform.position.sqrMagnitude > 0.01f && h.distance < bestCarrierDist)
                    {
                        bestCarrierDist = h.distance;
                        bestCarrier = c;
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
            else if (bestCarrier != null)
            {
                ClearDroneSelection();
                SelectedCarrier = bestCarrier;
                CarrierWebUi.ShowCarrierMenu(bestCarrier);
                AircraftCarrierPlugin.Trace($"[AC] carrier quick-menu key={bestCarrier.SaveKey}");
            }
            else if (CarrierWebUi.IsPopoverVisible || SelectedDrone != null)
            {
                ClearAllSelection();
            }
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
            ClearAllSelection();
            var ctrl = FindCarrierByLogicId(logicId);
            if (ctrl == null) return false;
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
                if (__0 == null) return;
                ClearAllSelection();
                if (__0.FurnitureConfigId != CarrierConfig.Id) return;
                var ctrl = FindCarrierByLogicId(__0.FurnitureLogicId);
                if (ctrl != null) { ctrl.BindLogicId(__0.FurnitureLogicId); SelectedCarrier = ctrl; }

                var list = __0.BtnDataList;
                if (list == null) return;
                var hasBtn = false;
                for (var i = 0; i < list.Count; i++)
                    if (list[i] != null && list[i].FurnitureFuncId == CarrierConfig.CommandFuncId) { hasBtn = true; break; }
                if (!hasBtn)
                {
                    list.Insert(0, new BattleSelectBtnData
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
                    });
                    for (var i = 0; i < list.Count; i++)
                        if (list[i] != null) list[i].Index = i;
                }
                AircraftCarrierPlugin.Trace($"[AC] SelectMenu open cfg={__0.FurnitureConfigId} btns={list.Count}");
            }
            catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] SelectMenuOpen: " + e.Message); }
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
