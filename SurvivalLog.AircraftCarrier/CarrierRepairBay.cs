using System;
using System.Text;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.Battle.Show;

namespace SurvivalLog.AircraftCarrier;

/// <summary>官方原生「维修零件(20302)」预存仓与分等级自动维修系统（按份记账、兼容半残件、小数累计零浪费）。</summary>
internal static class CarrierRepairBay
{
    internal static int GetBagAvailableUnits()
    {
        try { return Math.Max(0, TowerRepairMaterial.CountAvailable(CarrierRules.RepairPartItemId)); }
        catch { return 0; }
    }

    internal static int GetCapacity(CarrierController c) =>
        c == null ? CarrierRules.BaseRepairCapacity
            : CarrierRules.ComputeRepairCapacity(c.SaveData.GetTech(CarrierTechType.Storage));

    internal static bool TryDeposit(CarrierController c, int reqPacks, out string message)
    {
        message = "";
        if (c == null) return false;
        var cap = GetCapacity(c);
        var cur = c.SaveData.RepairParts;
        var room = cap - cur;
        var avail = GetBagAvailableUnits();
        if (avail <= 0)
        {
            message = "背包/仓库没有维修零件";
            CarrierInventory.Pop(message);
            return false;
        }
        if (room <= 0)
        {
            message = $"维修零件预存仓已满（{cur}/{cap} 份）";
            CarrierInventory.Pop(message);
            return false;
        }

        var wantUnits = reqPacks <= 0
            ? Math.Min(room, avail)
            : Math.Min(reqPacks * CarrierRules.RepairPartUnitsPerPack, Math.Min(room, avail));
        if (wantUnits <= 0) return false;

        try
        {
            var ilDict = new Il2CppSystem.Collections.Generic.Dictionary<int, int>();
            ilDict[CarrierRules.RepairPartItemId] = wantUnits;
            if (!TowerRepairMaterial.TryConsume(ilDict, 0))
            {
                message = "扣除维修零件失败";
                CarrierInventory.Pop(message);
                return false;
            }
        }
        catch (Exception e)
        {
            AircraftCarrierPlugin.Trace("[AC] repair deposit: " + e.Message);
            message = "扣除维修零件失败";
            CarrierInventory.Pop(message);
            return false;
        }

        c.SaveData.RepairParts = cur + wantUnits;
        AircraftCarrierPlugin.SaveProgress();
        message = $"已存入维修零件 +{wantUnits} 份（{c.SaveData.RepairParts}/{cap}）";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] repair deposit +{wantUnits} -> {c.SaveData.RepairParts}/{cap}");
        return true;
    }

    internal static bool TryWithdraw(CarrierController c, int reqPacks, out string message)
    {
        message = "";
        if (c == null) return false;
        var perPack = CarrierRules.RepairPartUnitsPerPack;
        var cur = c.SaveData.RepairParts;
        var packs = CarrierRules.ComputeWithdrawPacks(cur, perPack, reqPacks <= 0 ? 1 : reqPacks);
        if (packs <= 0)
        {
            message = $"预存维修零件不足 1 整件（需 ≥{perPack} 份）";
            CarrierInventory.Pop(message);
            return false;
        }
        if (!CarrierInventory.TryGiveItem(CarrierRules.RepairPartItemId, packs, perPack))
        {
            message = "背包空间不足，无法取出维修零件";
            CarrierInventory.Pop(message);
            return false;
        }
        var removed = packs * perPack;
        c.SaveData.RepairParts = cur - removed;
        AircraftCarrierPlugin.SaveProgress();
        message = $"已取出维修零件 {packs} 件（-{removed} 份）";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] repair withdraw -{removed} -> {c.SaveData.RepairParts}/{GetCapacity(c)}");
        return true;
    }

    internal static bool TickAutoRepair(CarrierController c, float dt, bool isPowered)
    {
        if (c == null || !isPowered || dt <= 0f) return false;
        var data = c.SaveData;
        if (!data.AutoRepairEnabled) return false;
        var repairLv = data.GetTech(CarrierTechType.AutoRepair);
        if (repairLv <= 0 || data.RepairParts <= 0) return false;

        var f = c.ResolveLogicFurniture();
        var dur = CarrierController.GetDurabilityComponent(f);
        if (f == null || dur == null) return false;
        var missing = dur.MaxDurability - dur.CurrentDurability;
        if (missing <= 0) { c.ResetRepairHpAccumulator(); return false; }

        var rate = CarrierRules.GetAutoRepairHpPerSec(repairLv);
        var hpPerUnit = CarrierRules.GetAutoRepairHpPerUnit(repairLv);
        if (rate <= 0f || hpPerUnit <= 0f) return false;

        var wantHeal = c.ConsumeRepairHpAccumulator(rate * dt, missing);
        if (wantHeal <= 0) return true;

        var usableUnits = Math.Max(0f, data.RepairParts - data.RepairPartFrac);
        var maxHealByParts = (int)Math.Floor(usableUnits * hpPerUnit + 1e-4f);
        if (maxHealByParts <= 0 && data.RepairParts > 0) maxHealByParts = 1;
        var heal = Math.Min(wantHeal, maxHealByParts);
        if (heal <= 0) return false;

        var newCur = Math.Min(dur.MaxDurability, dur.CurrentDurability + heal);
        dur.SetCurrentDurability(newCur);
        NotifyHeadBar(f, dur, newCur, dur.MaxDurability);

        data.RepairPartFrac += heal / hpPerUnit;
        if (data.RepairPartFrac >= 1f)
        {
            var whole = (int)Math.Floor(data.RepairPartFrac);
            data.RepairParts = Math.Max(0, data.RepairParts - whole);
            data.RepairPartFrac = data.RepairParts > 0 ? Math.Max(0f, data.RepairPartFrac - whole) : 0f;
        }
        c.MarkSaveDirty();
        return true;
    }

    internal static void SyncDurability(CarrierController c)
    {
        try
        {
            var f = c.ResolveLogicFurniture();
            var dur = CarrierController.GetDurabilityComponent(f);
            if (f == null || dur == null) return;

            var wantMax = c.EffectiveMaxHp;
            SyncConfigHpCeiling(wantMax);

            var oldMax = dur.MaxDurability;
            var oldCur = dur.CurrentDurability;
            if (oldMax == wantMax) return;

            var delta = Math.Max(0, wantMax - oldMax);
            var newCur = oldMax <= 0 ? wantMax : Math.Clamp(oldCur + delta, 1, wantMax);
            dur.SetMaxDurability(wantMax);
            dur.SetCurrentDurability(newCur);
            NotifyHeadBar(f, dur, newCur, wantMax);

            AircraftCarrierPlugin.Trace($"[AC] durability synced {oldCur}/{oldMax} -> {newCur}/{wantMax} (Lv{c.SaveData.Level} armor={c.SaveData.GetTech(CarrierTechType.Armor)})");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] SyncDurability: " + e.Message); }
    }

    internal static void GetLiveDurability(CarrierController c, out int cur, out int max)
    {
        var wantMax = c.EffectiveMaxHp;
        cur = wantMax; max = wantMax;
        try
        {
            var dur = CarrierController.GetDurabilityComponent(c.ResolveLogicFurniture());
            if (dur != null && dur.MaxDurability > 0) { cur = dur.CurrentDurability; max = dur.MaxDurability; }
        }
        catch { }
    }

    private static void SyncConfigHpCeiling(int wantMax)
    {
        try
        {
            var dict = SurvivalLog.ModShared.BagTable.Cm()?._Config_Furniture_Dict;
            if (dict == null || !dict.TryGetValue(CarrierConfig.Id, out var cfg) || cfg == null) return;
            var top = wantMax;
            for (var i = 0; i < CarrierController.AllCarriers.Count; i++)
            {
                var c = CarrierController.AllCarriers[i];
                if (c != null && c.EffectiveMaxHp > top) top = c.EffectiveMaxHp;
            }
            if (cfg.FurnitureHPMax < top) { cfg.FurnitureHPMax = top; cfg.FurnitureHP = top; }
        }
        catch { }
    }

    private static void NotifyHeadBar(Furniture f, FurnitureDurabilityComponent dur, int cur, int max)
    {
        try { dur.CheckAndNotifyHeadBarVisibility(); } catch { }
        try
        {
            if (BaseSingleton<BattleShowWorld>.IsInstanceCreated)
            {
                var amm = BaseSingleton<BattleShowWorld>.Instance?._AgentModelManager;
                var model = amm?.GetAgentModel(f.ShowInstanceId) ?? amm?.GetAgentModelByLogicInstanceId(f.InstanceId);
                model?.Furniture_ShowHeadBar(cur, max, dur.HeadBarShieldValue);
            }
        }
        catch { }
    }

    internal static void AppendSnapshotJson(StringBuilder sb, CarrierController c)
    {
        var data = c.SaveData;
        var stock = data.RepairParts;
        var cap = GetCapacity(c);
        var bagUnits = GetBagAvailableUnits();
        var techLv = data.GetTech(CarrierTechType.AutoRepair);
        var canDep = bagUnits > 0 && stock < cap;
        var canWth = stock >= CarrierRules.RepairPartUnitsPerPack;
        sb.Append("{\"stock\":").Append(stock)
          .Append(",\"cap\":").Append(cap)
          .Append(",\"bagUnits\":").Append(bagUnits)
          .Append(",\"perPack\":").Append(CarrierRules.RepairPartUnitsPerPack)
          .Append(",\"icon\":\"").Append(CarrierRules.RepairPartWebIcon)
          .Append("\",\"techLv\":").Append(techLv)
          .Append(",\"enabled\":").Append(data.AutoRepairEnabled ? "true" : "false")
          .Append(",\"hpPerSec\":").Append((int)CarrierRules.GetAutoRepairHpPerSec(techLv))
          .Append(",\"hpPerUnit\":").Append((int)CarrierRules.GetAutoRepairHpPerUnit(techLv))
          .Append(",\"costRatioPct\":").Append(CarrierRules.GetAutoRepairCostRatioPct(techLv))
          .Append(",\"canDeposit\":").Append(canDep ? "true" : "false")
          .Append(",\"canWithdraw\":").Append(canWth ? "true" : "false")
          .Append('}');
    }
}
