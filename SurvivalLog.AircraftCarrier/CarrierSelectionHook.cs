using System;
using System.Reflection;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Show;
using HarmonyLib;
using UnityEngine;

namespace SurvivalLog.AircraftCarrier;

/// <summary>双入口选择：选中航母时弹出快捷总控按钮；左键直击任意无人机碰撞体时直接打开单机配置面板。</summary>
internal static class CarrierSelectionHook
{
    internal static CarrierController SelectedCarrier { get; private set; }
    private static float _selectionExpireAt;

    internal static void ClearSelection() => SelectedCarrier = null;

    internal static void Tick()
    {
        if (SelectedCarrier != null && Time.unscaledTime > _selectionExpireAt && !CarrierCommandUi.IsOpen)
            SelectedCarrier = null;

        try
        {
            if (Input.GetKeyDown(KeyCode.Escape) && CarrierCommandUi.IsOpen)
            {
                CarrierCommandUi.Close();
                return;
            }
            if (!Input.GetMouseButtonDown(0)) return;
            if (CarrierCommandUi.IsPointerOverPanel(Input.mousePosition)) return;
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
                var d = h.collider.GetComponent<DroneUnit>();
                if (d == null) d = h.collider.GetComponentInParent<DroneUnit>();
                if (d != null && h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestDrone = d;
                }
            }
            if (bestDrone != null && bestDrone.Owner != null)
            {
                SelectedCarrier = bestDrone.Owner;
                _selectionExpireAt = Time.unscaledTime + 12f;
                CarrierCommandUi.OpenDrone(bestDrone.Owner, bestDrone.PadIndex);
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
            SelectedCarrier = ctrl;
            _selectionExpireAt = Time.unscaledTime + 10f;
            AircraftCarrierPlugin.Trace($"[AC] carrier selected key={ctrl.SaveKey}");
        }
        catch { }
    }

    [HarmonyPatch]
    private static class SelectFurniturePatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(AgentModelManager), "OnSelectFurnitureShow", new[] { typeof(long), typeof(long) });

        private static void Postfix(long __0) => OnFurnitureSelected(__0);
    }
}
