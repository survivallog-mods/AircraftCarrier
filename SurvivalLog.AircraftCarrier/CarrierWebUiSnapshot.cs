using System;
using System.Globalization;
using System.Text;

namespace SurvivalLog.AircraftCarrier;

/// <summary>WebUI 总控台与单机页零反射 StringBuilder JSON 快照拼装。</summary>
internal static class CarrierWebUiSnapshot
{
    internal static string BuildModalJson(StringBuilder sb, CarrierController carrier, int selectedPad)
    {
        var data = carrier.SaveData;
        var tier = CarrierRules.GetTier(data.Level);
        var nextTier = CarrierRules.GetNextTier(data.Level);
        var canUpCarrier = nextTier != null && CarrierInventory.CanAfford(nextTier.UpgradeCost);
        var fireLv = carrier.FirepowerTechLv;
        carrier.GetLiveDurability(out var curHp, out var maxHp);

        sb.Clear();
        sb.Append("{\"open\":true,\"view\":\"").Append(selectedPad >= 0 ? "drone" : "carrier")
          .Append("\",\"level\":").Append(tier.Level)
          .Append(",\"maxLevel\":").Append(CarrierRules.MaxCarrierLevel)
          .Append(",\"curHp\":").Append(curHp)
          .Append(",\"maxHp\":").Append(maxHp)
          .Append(",\"armorRedPct\":").Append(carrier.ArmorReductionPct)
          .Append(",\"powered\":").Append(B(carrier.IsPowered))
          .Append(",\"powerMode\":").Append((int)carrier.PowerMode)
          .Append(",\"powerModeText\":\"").Append(Esc(carrier.IsPowered ? CarrierRules.PowerModeLabel(carrier.PowerMode) : "已断电"))
          .Append("\",\"powerCost\":").Append(carrier.CurrentPowerCost)
          .Append(",\"rawPowerCost\":").Append(carrier.RawPowerCost)
          .Append(",\"standbyPower\":").Append(carrier.StandbyPowerCost)
          .Append(",\"peakPower\":").Append(carrier.PeakCombatPowerCost)
          .Append(",\"detRange\":").Append(F(carrier.EffectiveDetectionRange))
          .Append(",\"activePads\":").Append(tier.ActivePads)
          .Append(",\"vlsTube\":").Append(carrier.VlsTubeReady)
          .Append(",\"vlsTubeMax\":").Append(carrier.EffectiveVlsMaxStock)
          .Append(",\"vlsLoadMin\":").Append(carrier.VlsNextLoadMinutes)
          .Append(",\"vlsStock\":").Append(carrier.VlsArmoryStock)
          .Append(",\"vlsMaxStock\":").Append(CarrierArmory.GetCapacity(carrier, ArmorySlot.Missile))
          .Append(",\"vlsUnlocked\":").Append(B(tier.VlsSalvoCount > 0))
          .Append(",\"vlsDmg\":").Append(carrier.EffectiveVlsDamage)
          .Append(",\"vlsRange\":").Append(F(carrier.EffectiveVlsRange))
          .Append(",\"maxed\":").Append(B(nextTier == null))
          .Append(",\"canUpgrade\":").Append(B(canUpCarrier))
          .Append(",\"costs\":");
        AppendCosts(sb, nextTier?.UpgradeCost);
        sb.Append(",\"armory\":");
        CarrierArmory.AppendSnapshotJson(sb, carrier);
        sb.Append(",\"repair\":");
        CarrierRepairBay.AppendSnapshotJson(sb, carrier);
        sb.Append(",\"techs\":");
        AppendTechsJson(sb, data);

        sb.Append(",\"pads\":[");
        for (var i = 0; i < CarrierRules.MaxDronePads; i++)
        {
            if (i > 0) sb.Append(',');
            var d = carrier.GetDrone(i);
            var dd = data.GetDrone(i);
            var ammo = dd.CurrentAmmo;
            var lv = dd.GetLevel(ammo);
            var st = d != null ? d.GetDisplayState() : (carrier.IsPowered ? "甲板待命" : "停电待机");
            var maxA = d != null ? d.MaxAmmo : CarrierRules.ComputeDroneMaxAmmo(CarrierRules.GetAmmoSpec(ammo, lv).MaxAmmo, fireLv);
            sb.Append("{\"idx\":").Append(i)
              .Append(",\"unlocked\":").Append(B(i < tier.ActivePads))
              .Append(",\"reqLv\":").Append(CarrierRules.RequiredLevelForPad(i))
              .Append(",\"state\":\"").Append(Esc(st))
              .Append("\",\"ammoName\":\"").Append(Esc(CarrierRules.AmmoName(ammo)))
              .Append("\",\"ammoLv\":").Append(lv)
              .Append(",\"ammoLeft\":").Append(d != null ? d.AmmoLeft : 0)
              .Append(",\"maxAmmo\":").Append(maxA).Append('}');
        }
        sb.Append("],\"drone\":");

        if (selectedPad >= 0) AppendDroneJson(sb, carrier, data, selectedPad, fireLv);
        else sb.Append("null");

        sb.Append('}');
        return sb.ToString();
    }

    private static void AppendTechsJson(StringBuilder sb, CarrierSaveData data)
    {
        sb.Append('[');
        for (var t = 0; t < CarrierRules.TechTypeCount; t++)
        {
            if (t > 0) sb.Append(',');
            var tech = (CarrierTechType)t;
            var lv = data.GetTech(tech);
            var maxed = lv >= CarrierRules.MaxTechLevel;
            var cost = maxed ? Array.Empty<CostItem>() : CarrierMaterialsCatalog.GetTechUpgradeCost(tech, lv + 1);
            var canUp = !maxed && CarrierInventory.CanAfford(cost);
            sb.Append("{\"id\":").Append(t)
              .Append(",\"name\":\"").Append(Esc(CarrierRules.TechName(tech)))
              .Append("\",\"lv\":").Append(lv)
              .Append(",\"maxLv\":").Append(CarrierRules.MaxTechLevel)
              .Append(",\"curDesc\":\"").Append(Esc(CarrierRules.TechSummary(tech, lv)))
              .Append("\",\"nextDesc\":\"").Append(Esc(maxed ? "已达最高研发等级" : CarrierRules.TechSummary(tech, lv + 1)))
              .Append("\",\"maxed\":").Append(B(maxed))
              .Append(",\"canUpgrade\":").Append(B(canUp))
              .Append(",\"costs\":");
            AppendCosts(sb, cost);
            sb.Append('}');
        }
        sb.Append(']');
    }

    private static void AppendDroneJson(StringBuilder sb, CarrierController carrier, CarrierSaveData data, int pad, int fireLv)
    {
        var dd = data.GetDrone(pad);
        var d = carrier.GetDrone(pad);
        var ammo = dd.CurrentAmmo;
        var lv = dd.GetLevel(ammo);
        var spec = CarrierRules.GetAmmoSpec(ammo, lv);
        var next = CarrierRules.GetNextAmmoSpec(ammo, lv);
        var canUp = next != null && CarrierInventory.CanAfford(next.UpgradeCost);
        var armSpec = CarrierRules.GetArmorySpec(CarrierRules.ToArmorySlot(ammo));
        var effDmg = CarrierRules.ComputeDroneDamage(spec.Damage, fireLv);
        var effBurn = CarrierRules.ComputeDroneBurnDps(spec.BurnDps, fireLv);
        var effMaxAmmo = CarrierRules.ComputeDroneMaxAmmo(spec.MaxAmmo, fireLv);
        var effReload = CarrierRules.ComputeDroneReloadSeconds(spec.ReloadSeconds, fireLv);
        var nextDmg = next != null ? CarrierRules.ComputeDroneDamage(next.Damage, fireLv) : effDmg;
        var nextBurn = next != null ? CarrierRules.ComputeDroneBurnDps(next.BurnDps, fireLv) : effBurn;
        var nextMaxAmmo = next != null ? CarrierRules.ComputeDroneMaxAmmo(next.MaxAmmo, fireLv) : effMaxAmmo;
        var nextReload = next != null ? CarrierRules.ComputeDroneReloadSeconds(next.ReloadSeconds, fireLv) : effReload;

        sb.Append("{\"pad\":").Append(pad)
          .Append(",\"state\":\"").Append(Esc(d != null ? d.GetDisplayState() : "甲板待命"))
          .Append("\",\"ammo\":").Append((int)ammo)
          .Append(",\"ammoLv\":").Append(lv)
          .Append(",\"ammoLeft\":").Append(d != null ? d.AmmoLeft : dd.AmmoLeft)
          .Append(",\"maxAmmo\":").Append(effMaxAmmo)
          .Append(",\"armoryStock\":").Append(CarrierArmory.GetStock(carrier, ammo))
          .Append(",\"armoryUnit\":\"").Append(Esc(armSpec.Unit))
          .Append("\",\"dmg\":").Append(effDmg)
          .Append(",\"burnDps\":").Append(F(effBurn))
          .Append(",\"radius\":").Append(F(spec.Radius))
          .Append(",\"interval\":").Append(F(spec.FireInterval))
          .Append(",\"reload\":").Append(F(effReload))
          .Append(",\"maxed\":").Append(B(next == null))
          .Append(",\"canUpgrade\":").Append(B(canUp))
          .Append(",\"nextDmg\":").Append(nextDmg)
          .Append(",\"nextBurnDps\":").Append(F(nextBurn))
          .Append(",\"nextRadius\":").Append(F(next?.Radius ?? spec.Radius))
          .Append(",\"nextInterval\":").Append(F(next?.FireInterval ?? spec.FireInterval))
          .Append(",\"nextMaxAmmo\":").Append(nextMaxAmmo)
          .Append(",\"nextReload\":").Append(F(nextReload))
          .Append(",\"costs\":");
        AppendCosts(sb, next?.UpgradeCost);
        sb.Append(",\"branches\":[");
        for (var b = 0; b < 3; b++)
        {
            if (b > 0) sb.Append(',');
            var bt = (AmmoType)b;
            sb.Append("{\"type\":").Append(b).Append(",\"name\":\"").Append(Esc(CarrierRules.AmmoName(bt)))
              .Append("\",\"lv\":").Append(dd.GetLevel(bt)).Append('}');
        }
        sb.Append("]}");
    }

    private static void AppendCosts(StringBuilder sb, CostItem[] cost)
    {
        sb.Append('[');
        if (cost != null)
        {
            var first = true;
            foreach (var kv in CarrierRules.ToCostDict(cost))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"id\":").Append(kv.Key)
                  .Append(",\"name\":\"").Append(Esc(CarrierInventory.GetName(kv.Key)))
                  .Append("\",\"have\":").Append(CarrierInventory.GetCount(kv.Key))
                  .Append(",\"need\":").Append(kv.Value).Append('}');
            }
        }
        sb.Append(']');
    }

    internal static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    internal static string B(bool v) => v ? "true" : "false";
    internal static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
