using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using SurvivalLog.ModShared;

namespace SurvivalLog.AircraftCarrier;

/// <summary>背包材料查询、批量扣料、物品中文名与飘字封装。</summary>
internal static class CarrierInventory
{
    private static readonly Dictionary<int, string> NameCache = new();

    private static ItemManager Im() =>
        BaseSingleton<BattleLogicWorld>.IsInstanceCreated ? BaseSingleton<BattleLogicWorld>.Instance?._ItemManager : null;

    internal static int GetCount(int itemConfigId)
    {
        try
        {
            var im = Im();
            return im != null ? im.GetAvailableItemCount(itemConfigId) : 0;
        }
        catch { return 0; }
    }

    internal static string GetName(int itemConfigId)
    {
        if (NameCache.TryGetValue(itemConfigId, out var cached)) return cached;
        try
        {
            var dict = BagTable.Cm()?._Config_Item_Dict;
            if (dict != null && dict.TryGetValue(itemConfigId, out var row) && row != null)
            {
                var n = row.ItemName_Local ?? row.ItemName;
                if (!string.IsNullOrEmpty(n)) { NameCache[itemConfigId] = n; return n; }
            }
        }
        catch { }
        return CarrierRules.FallbackItemName(itemConfigId);
    }

    internal static bool CanAfford(CostItem[] cost)
    {
        var req = CarrierRules.ToCostDict(cost);
        foreach (var kv in req)
            if (GetCount(kv.Key) < kv.Value) return false;
        return true;
    }

    internal static bool TryConsume(CostItem[] cost)
    {
        var req = CarrierRules.ToCostDict(cost);
        if (req.Count == 0) return true;
        var im = Im();
        if (im == null) return false;
        foreach (var kv in req)
            if (im.GetAvailableItemCount(kv.Key) < kv.Value) return false;

        try
        {
            var leader = BaseSingleton<BattleLogicWorld>.Instance?._AgentManager?.GetLeadingRoleId() ?? 0;
            var ilDict = new Il2CppSystem.Collections.Generic.Dictionary<int, int>();
            foreach (var kv in req) ilDict[kv.Key] = kv.Value;
            im.BatchCostItems(leader, ilDict, true);
            return true;
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] TryConsume: " + e.Message);
            return false;
        }
    }

    internal static bool TryGiveItem(int itemConfigId, int count, int useTimes)
    {
        if (count <= 0) return true;
        var im = Im();
        if (im == null) return false;
        try
        {
            var world = BaseSingleton<BattleLogicWorld>.Instance;
            var leader = world?._AgentManager?.GetLeadingRoleId() ?? 0;
            if (leader <= 0) return false;
            if (!im.CanBagAcceptNewItem(leader, itemConfigId, count)) return false;
            var startTime = 0;
            try { startTime = world._GameTimeManager.GetTotalSeconds(); } catch { }
            return im.TryAddItemToBag(
                leader, itemConfigId, count, startTime, -1,
                useTimes, 1f, null, useTimes, null, null,
                -1, 0, false, false, false, false, 0, 0, false);
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] TryGiveItem: " + e.Message);
            return false;
        }
    }

    internal static string FormatCostStatus(CostItem[] cost)
    {
        var req = CarrierRules.ToCostDict(cost);
        if (req.Count == 0) return "无需材料";
        var parts = new List<string>();
        foreach (var kv in req)
        {
            var have = GetCount(kv.Key);
            var tag = have >= kv.Value ? "#8EF2B5" : "#FF7D7D";
            parts.Add($"<color={tag}>{GetName(kv.Key)} {have}/{kv.Value}</color>");
        }
        return string.Join("  ", parts);
    }

    internal static void Pop(string text)
    {
        try { Ac_PopText_AddPopText.SendAction(text); }
        catch { }
    }
}
