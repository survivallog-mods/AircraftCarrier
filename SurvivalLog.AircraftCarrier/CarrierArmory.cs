using System;
using System.Text;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母弹药库业务封装：动态扩容上限、整盒存取、无人机/VLS 实弹扣减、换弹退库与零反射 UI 快照。</summary>
internal static class CarrierArmory
{
    internal static int GetStock(CarrierController c, ArmorySlot slot) =>
        c == null ? 0 : c.SaveData.GetArmory(slot);

    internal static int GetStock(CarrierController c, AmmoType ammo) =>
        GetStock(c, CarrierRules.ToArmorySlot(ammo));

    internal static int GetCapacity(CarrierController c, ArmorySlot slot) =>
        CarrierRules.ComputeArmoryCapacity(slot, c != null ? c.SaveData.GetTech(CarrierTechType.Storage) : 0);

    internal static bool TryDeposit(CarrierController c, ArmorySlot slot, int reqPacks, out string message)
    {
        message = "";
        if (c == null) return false;
        var spec = CarrierRules.GetArmorySpec(slot);
        var cap = GetCapacity(c, slot);
        var cur = c.SaveData.GetArmory(slot);
        var bagHave = CarrierInventory.GetCount(spec.ItemId);
        var packs = CarrierRules.ComputeDepositPacks(cur, cap, spec.PerPack, bagHave, reqPacks);
        if (packs <= 0)
        {
            message = bagHave <= 0
                ? $"背包/仓库没有 {spec.Name}"
                : $"{spec.Name} 弹药库剩余空间不足 1 {spec.PackUnit}";
            CarrierInventory.Pop(message);
            return false;
        }
        if (!CarrierInventory.TryConsume(new[] { new CostItem(spec.ItemId, packs) }))
        {
            message = $"扣除 {spec.Name} 失败";
            CarrierInventory.Pop(message);
            return false;
        }
        var added = packs * spec.PerPack;
        c.SaveData.SetArmory(slot, cur + added);
        AircraftCarrierPlugin.SaveProgress();
        message = $"已存入 {spec.Name} {packs} {spec.PackUnit}（+{added} {spec.Unit}）";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] armory deposit {slot} +{added} -> {c.SaveData.GetArmory(slot)}/{cap}");
        return true;
    }

    internal static bool TryWithdraw(CarrierController c, ArmorySlot slot, int reqPacks, out string message)
    {
        message = "";
        if (c == null) return false;
        var spec = CarrierRules.GetArmorySpec(slot);
        var cur = c.SaveData.GetArmory(slot);
        var packs = CarrierRules.ComputeWithdrawPacks(cur, spec.PerPack, reqPacks <= 0 ? 1 : reqPacks);
        if (packs <= 0)
        {
            message = $"弹药库 {spec.Name} 不足 1 {spec.PackUnit}（需 ≥{spec.PerPack} {spec.Unit}）";
            CarrierInventory.Pop(message);
            return false;
        }
        if (!CarrierInventory.TryGiveItem(spec.ItemId, packs, spec.PerPack))
        {
            message = "背包空间不足，无法取出弹药";
            CarrierInventory.Pop(message);
            return false;
        }
        var removed = packs * spec.PerPack;
        c.SaveData.SetArmory(slot, cur - removed);
        AircraftCarrierPlugin.SaveProgress();
        message = $"已取出 {spec.Name} {packs} {spec.PackUnit}（-{removed} {spec.Unit}）";
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] armory withdraw {slot} -{removed} -> {c.SaveData.GetArmory(slot)}/{GetCapacity(c, slot)}");
        return true;
    }

    internal static bool TryDepositAll(CarrierController c, out string message)
    {
        message = "";
        if (c == null) return false;
        var totalPacks = 0;
        var parts = new StringBuilder();
        for (var i = 0; i < CarrierRules.ArmorySlotCount; i++)
        {
            var slot = (ArmorySlot)i;
            var spec = CarrierRules.GetArmorySpec(slot);
            var cap = GetCapacity(c, slot);
            var cur = c.SaveData.GetArmory(slot);
            var bagHave = CarrierInventory.GetCount(spec.ItemId);
            var packs = CarrierRules.ComputeDepositPacks(cur, cap, spec.PerPack, bagHave, 0);
            if (packs <= 0) continue;
            if (!CarrierInventory.TryConsume(new[] { new CostItem(spec.ItemId, packs) })) continue;
            c.SaveData.SetArmory(slot, cur + packs * spec.PerPack);
            totalPacks += packs;
            if (parts.Length > 0) parts.Append("、");
            parts.Append(spec.Name).Append('+').Append(packs * spec.PerPack).Append(spec.Unit);
        }
        if (totalPacks <= 0)
        {
            message = "没有可补充的弹药（背包无存货或弹药库已满）";
            CarrierInventory.Pop(message);
            return false;
        }
        AircraftCarrierPlugin.SaveProgress();
        message = "一键补给完成：" + parts;
        CarrierInventory.Pop(message);
        AircraftCarrierPlugin.Trace($"[AC] armory deposit-all: {parts}");
        return true;
    }

    internal static int TakeForDrone(CarrierController c, AmmoType ammo, int wanted)
    {
        if (c == null || wanted <= 0) return 0;
        var slot = CarrierRules.ToArmorySlot(ammo);
        var cur = c.SaveData.GetArmory(slot);
        var take = Math.Min(cur, wanted);
        if (take <= 0) return 0;
        c.SaveData.SetArmory(slot, cur - take);
        c.MarkSaveDirty();
        return take;
    }

    internal static void ReturnFromDrone(CarrierController c, AmmoType ammo, int amount)
    {
        if (c == null || amount <= 0) return;
        var slot = CarrierRules.ToArmorySlot(ammo);
        var cur = c.SaveData.GetArmory(slot);
        c.SaveData.SetArmory(slot, cur + amount);
        c.MarkSaveDirty();
    }

    internal static bool TryLoadMissileToTube(CarrierController c)
    {
        if (c == null) return false;
        var maxTubes = c.EffectiveVlsMaxStock;
        if (maxTubes <= 0 || c.SaveData.VlsTubeReady >= maxTubes) return false;
        var cur = c.SaveData.GetArmory(ArmorySlot.Missile);
        if (cur <= 0) return false;
        c.SaveData.SetArmory(ArmorySlot.Missile, cur - 1);
        c.SaveData.VlsTubeReady++;
        c.MarkSaveDirty();
        return true;
    }

    internal static bool TryConsumeMissile(CarrierController c)
    {
        if (c == null || c.SaveData.VlsTubeReady <= 0) return false;
        c.SaveData.VlsTubeReady--;
        c.MarkSaveDirty();
        return true;
    }

    internal static void AppendSnapshotJson(StringBuilder sb, CarrierController c)
    {
        sb.Append('[');
        var anyCanDeposit = false;
        for (var i = 0; i < CarrierRules.ArmorySlotCount; i++)
        {
            if (i > 0) sb.Append(',');
            var slot = (ArmorySlot)i;
            var spec = CarrierRules.GetArmorySpec(slot);
            var cap = GetCapacity(c, slot);
            var stock = c.SaveData.GetArmory(slot);
            var bagHave = CarrierInventory.GetCount(spec.ItemId);
            var canDep = CarrierRules.ComputeDepositPacks(stock, cap, spec.PerPack, bagHave, 1) > 0;
            var canWith = CarrierRules.ComputeWithdrawPacks(stock, spec.PerPack, 1) > 0;
            if (canDep) anyCanDeposit = true;
            sb.Append("{\"slot\":").Append(i)
              .Append(",\"itemId\":").Append(spec.ItemId)
              .Append(",\"name\":\"").Append(Esc(spec.Name))
              .Append("\",\"icon\":\"").Append(Esc(spec.WebIcon))
              .Append("\",\"stock\":").Append(stock)
              .Append(",\"cap\":").Append(cap)
              .Append(",\"perPack\":").Append(spec.PerPack)
              .Append(",\"unit\":\"").Append(Esc(spec.Unit))
              .Append("\",\"packUnit\":\"").Append(Esc(spec.PackUnit))
              .Append("\",\"bagHave\":").Append(bagHave)
              .Append(",\"canDeposit\":").Append(canDep ? "true" : "false")
              .Append(",\"canWithdraw\":").Append(canWith ? "true" : "false")
              .Append('}');
        }
        sb.Append("],\"canDepositAny\":").Append(anyCanDeposit ? "true" : "false");
    }

    private static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
