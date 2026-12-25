using System;
using System.Reflection;
using GameCore.HotUpdate;
using HarmonyLib;
using SurvivalLog.DefenseShared;
using SurvivalLog.ModShared;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航空母舰「99020」：四表内存注入（9×3 占地）+ 防线 Lv4 解锁 + 老档配方补解锁。</summary>
internal static class CarrierConfig
{
    internal const int Id = 99020;
    internal const int CommandFuncId = 99021;
    internal const string ResName = "P_AircraftCarrier";
    internal static readonly ModDevices.Def Def = new ModDevices.Def(Id, "ac_aircraft_carrier.png", biteByAll: true);

    internal static readonly int[] CraftMaterials =
    {
        9009, 9009,                         // 核心芯片 ×2
        20378, 20378, 20378, 20378, 20378, 20378, // 碳纤维板 ×6
        20373, 20373, 20373, 20373, 20373, 20373, 20373, 20373, // 不锈钢板 ×8
        20371, 20371, 20371, 20371, 20371, 20371, 20371, 20371, // 集成电路 ×8
        20381, 20381, 20381, 20381,         // 重型电机 ×4
        20372, 20372, 20372, 20372, 20372, 20372, // 电线 ×6
    };

    private const int DefenseLvKey = 4;
    private const string Lv4AppendText = "\\n新增：解锁 航空母舰";
    private const int UnpackAction = 100026004;
    private const string IconTex = "Assets/RuntimeAssets/Texture/Material/UI_Item_Icon_Mat_M_muban";
    private const string IconWebMat = "../../Res/Material/UI_Item_Icon_Mat_M_muban.png";
    private const string PackageModel = "Assets/RuntimeAssets/Prefabs/Furniture/P_Paperbox_009_S1_M02";

    private static string _iconWeb;
    private static string IconNow => _iconWeb ?? IconTex;
    private static string IconWebNow => _iconWeb ?? IconWebMat;

    internal static bool TryInjectFast() => EnsureTables();

    private static bool EnsureTables()
    {
        var cm = BagTable.Cm();
        if (cm == null) return false;
        var td = cm._Config_TowerDevice_Dict;
        var fu = cm._Config_Furniture_Dict;
        var ff = cm._Config_FurnitureFunc_Dict;
        var it = cm._Config_Item_Dict;
        var pl = cm._Config_ProductionList_Dict;
        var dl = cm._Config_DefenseLv_Dict;
        if (td == null || fu == null || ff == null || it == null || pl == null || dl == null) return false;

        _iconWeb = ModDevices.EnsureIcon(Def);

        if (SentinelsGreen(td, fu, ff, it, pl, dl))
        {
            CarrierModelSupply.Arm();
            return true;
        }
        try
        {
            InjectTower(td);
            InjectFurnitureFunc(ff);
            InjectFurniture(fu);
            InjectItem(it);
            InjectRecipe(pl);
            UnlockDefenseLv4(dl);
            CarrierAmmoConfig.EnsureInjected(it, pl, dl);
            AircraftCarrierPlugin.Trace("[AC] tables injected 99020 (9x3) + func 99021 + ammo 99022..99024 + defenseLv4 unlocked");
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] Inject: " + e.Message); }

        if (!SentinelsGreen(td, fu, ff, it, pl, dl)) return false;
        CarrierModelSupply.Arm();
        return true;
    }

    private static bool SentinelsGreen(
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_TowerDevice> td,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_Furniture> fu,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_FurnitureFunc> ff,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_Item> it,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_ProductionList> pl,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_DefenseLv> dl)
    {
        try
        {
            var lv4 = dl.TryGetValue(DefenseLvKey, out var row) ? row : null;
            return td.ContainsKey(Id) && fu.ContainsKey(Id) && ff.ContainsKey(CommandFuncId)
                   && it.ContainsKey(Id) && pl.ContainsKey(Id)
                   && lv4 != null && Contains(lv4.unlock_recipes, Id)
                   && CarrierAmmoConfig.SentinelsGreen(it, pl, dl);
        }
        catch { return false; }
    }

    private static void InjectFurnitureFunc(Il2CppSystem.Collections.Generic.Dictionary<int, Config_FurnitureFunc> ff)
    {
        if (!ff.TryGetValue(CommandFuncId, out var fn) || fn == null) { fn = new Config_FurnitureFunc(); ff[CommandFuncId] = fn; }
        fn.ID = CommandFuncId;
        fn.BtnName = "航母总控";
        fn.BtnName_Local = "航母总控";
        fn.BtnTips = "打开航空母舰总控台，升阶航母并管理 8 架武装无人机";
        fn.BtnTips_Local = fn.BtnTips;
        fn.ConfirmInfo = "";
        fn.ConfirmInfo_Local = "";
        fn.VisibilityConditionSetId = 0;
        fn.DemoTwoMode = 0;
        fn.ConditionSetId = 0;
        fn.BtnIcon = "../../Res/icon/icon_line_upgrade.png";
        fn.Chapter = 2;
        fn.FunCD = 0;
        fn.DailyMax = 0;
        fn.RewardSetId = 0;
        fn.FuncType = 2;
        fn.ActionIds = L(1935); // 无条件打开面板动作（避免 9134 要求 UpgradeToId>0 被官方过滤）
        fn.JumpMapId = 0;
        fn.RecommendWeight = 0;
        fn.PreviewAttrDelta = "";
        fn.GroupKey = "";
        fn.GroupOrder = 0;
    }

    private static void InjectTower(Il2CppSystem.Collections.Generic.Dictionary<int, Config_TowerDevice> td)
    {
        if (!td.TryGetValue(Id, out var t) || t == null) { t = new Config_TowerDevice(); td[Id] = t; }
        t.ID = Id;
        t.AttackPriority = 1;
        t.MaxAttackers = 6;
        t.IsWalkThrough = false;
        t.ExclusiveCharacter = 0;
        t.Attack = 0;                 // 禁用官方直伤炮塔开火，由本 Mod 无人机与 VLS 接管
        t.AttackInterval = 999f;
        t.AttackRange = 0f;
        t.BurstCount = 0;
        t.HitSlowRatio = 0f;
        t.HitSlowSeconds = 0f;
        t.CounterDamage = 0;
        t.SelfDamagePerBite = 0;
        t.PowerCostPerHit = 0f;
        t.MaxHitTargets = 0;
        t.DeviceLine = "carrier";
        t.Tier = 1;
        t.FootW = 9;
        t.FootH = 3;
    }

    private static void InjectFurniture(Il2CppSystem.Collections.Generic.Dictionary<int, Config_Furniture> fu)
    {
        if (!fu.TryGetValue(Id, out var f) || f == null) { f = new Config_Furniture(); fu[Id] = f; }
        f.ID = Id;
        f.Name = "航空母舰"; f.Name_Local = "航空母舰";
        f.FsmName = "Agent/Furniture_TowerDevice";
        f.Story = 0;
        f.ResName = ResName;
        f.BagResName = "P_WoodBox_02";
        f.ICON = IconWebNow;
        f.FurniturePrice = 0; f.PawnPrice = 0; f.PurchaseRewardSetId = 0;
        f.InstallTime = 3600;
        f.Des = "门外 9×3 超大型陆基航空母舰。可升级解锁最多 8 架武装无人机与 VLS 垂发导弹；选中单架无人机可独立切换弹种并升级。";
        f.Des_Local = f.Des;
        f.FurnitureType = 0; f.ShopPage = 0; f.DemoTwoMode = 0;
        f.SlotType = 10;
        f.isAutoSilence = false; f.isShowName = true; f.ShowStorage = 0; f.isShowHP = true;
        var hpFloor = Math.Max(6000, f.FurnitureHPMax);
        f.FurnitureHP = hpFloor; f.FurnitureHPMax = hpFloor;
        f.FurnitureLowHP = ""; f.FurnitureLowHP_Local = "";
        f.isFurnitureDead = false; f.FurnitureDeadText = ""; f.FurnitureDeadText_Local = "";
        f.FurnitureFunc = L(CommandFuncId, 9121, 9122);
        f.RemoveFunc = L(299);
        f.MoveFunc = L(1608);
        f.RemoveGet = L();
        f.ActionId = 2; f.ActionPos = "";
        f.PlantFurnitureID = 0; f.CookFurnitureID = 0; f.VaseCapacity = 0; f.BagId = 0;
        f.IsElectrical = false; f.ElectricalType = 0; f.ColdRate = 0f; f.PowerCost = 0;
        f.PowerMode = 0; f.HeatOutput = 0; f.ElectricalFurnitureID = 0;
        f.RestoreCoeff = 0f; f.DefReduceCoeff = 0f;
        f.InCodex = true;
        f.LootRandomGroupId = 0;
        f.LootRandomGroupId_P1 = 0; f.LootRandomGroupId_P2 = 0; f.LootRandomGroupId_P3 = 0; f.LootRandomGroupId_P4 = 0;
        f.LootRandomCount = 0;
        f.RotProductOverride = L(); f.RotSourceSubCategory = L();
        f.BagAcceptCategory = 0; f.RobotPlayerID = 0;
    }

    private static void InjectItem(Il2CppSystem.Collections.Generic.Dictionary<int, Config_Item> it)
    {
        if (!it.TryGetValue(Id, out var i) || i == null) { i = new Config_Item(); it[Id] = i; }
        i.ID = Id;
        i.ItemName = "航空母舰包裹"; i.ItemName_Local = "航空母舰包裹";
        i.ItemDes1 = ""; i.ItemDes1_Local = "";
        i.ItemDes2 = "拆封后可部署至门外 9×3 防御位的陆基航空母舰"; i.ItemDes2_Local = i.ItemDes2;
        i.ValueDisplay1 = 0f; i.ValueDisplay2 = 0f; i.ValueDisplay3 = 0f; i.ValueDisplay4 = 0f; i.ValueDisplay5 = 0f;
        i.StackLimit = 1; i.Category = 14; i.SubCategory = 0;
        i.CanCook = false; i.FoodTag1 = 0; i.FoodTag2 = 0; i.FoodTag3 = 0;
        i.Size = L(4, 4);
        i.price = 0; i.weight = 40000; i.Life = -1;
        i.IT_Rot_Threshold = 0f; i.It_Rot_Product_Id = L();
        i.UseTimes = 1; i.CantUse = false; i.CanUsePeace = false;
        i.OverdueDebuff = L(); i.DebuffPow = L();
        i.Taste = 0; i.WishPower = 0; i.Story = 0; i.DailyMax = 0;
        i.Plant = 0; i.Plant_Fast = 0f; i.Burnable = false; i.BurnValue = 0; i.Trap = 0;
        i.TargetFurnitureID = Id;
        i.Prey_Rarity = 0; i.IT_Discovery_Exp = 0; i.CaptureExp = 0; i.ItemFmodPath = "";
        i.Icon = IconNow; i.WebIcon = IconWebNow; i.Model = PackageModel;
        i.ConditionSetId = 0; i.IsHighDemand = false; i.TradeValue = 0;
        i.RecommendType = 0; i.RecommendWeight = 0;
        i.InCodex = false; i.DemoTwoMode = 0; i.VaseLife = 0; i.VaseMoraleRate = 0f;
        i.VaseModel = ""; i.CanBrew = false; i.CutProductId = 0; i.TradeSellRate = 0f;
        i.KeepWeightOnUse = false; i.UseAction = UnpackAction;
    }

    private static void InjectRecipe(Il2CppSystem.Collections.Generic.Dictionary<int, Config_ProductionList> pl)
    {
        if (!pl.TryGetValue(Id, out var r) || r == null) { r = new Config_ProductionList(); pl[Id] = r; }
        r.ID = Id;
        r.ShopName = "航空母舰包裹"; r.ShopName_Local = "航空母舰包裹";
        r.DemoTwoMode = 0; r.IsUseable = true;
        r.MaterialList = L(CraftMaterials);
        r.ProductID = L(Id); r.FailedID = L();
        r.Level = 1; r.DiscountRate = 1f; r.LifeMin = 180;
        r.show_level = 0; r.craft_level = 0;
        r.perfect_item_id = L(); r.perfect_rate = 0f;
        r.discovery_exp = 200; r.InCodex = true; r.NoteCategory = 6; r.defense_exp = 60;
    }

    private static void UnlockDefenseLv4(Il2CppSystem.Collections.Generic.Dictionary<int, Config_DefenseLv> dl)
    {
        if (!dl.TryGetValue(DefenseLvKey, out var lv4) || lv4 == null) return;
        if (lv4.unlock_recipes == null) lv4.unlock_recipes = L();
        if (!Contains(lv4.unlock_recipes, Id)) lv4.unlock_recipes.Add(Id);
        var info = string.IsNullOrEmpty(lv4.Info_Local) ? "工事技师" : lv4.Info_Local;
        if (!info.Contains("新增：解锁 航空母舰")) lv4.Info_Local = info + Lv4AppendText;
    }

    private static Il2CppSystem.Collections.Generic.List<int> L(params int[] v)
    {
        var l = new Il2CppSystem.Collections.Generic.List<int>();
        foreach (var x in v) l.Add(x);
        return l;
    }

    private static bool Contains(Il2CppSystem.Collections.Generic.List<int> list, int v)
    {
        if (list == null) return false;
        for (var i = 0; i < list.Count; i++) if (list[i] == v) return true;
        return false;
    }

    [HarmonyPatch]
    private static class LegacySaveUnlockPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(GameKey), "IsRecipeLockedForCurrentSave");

        private static void Postfix(int recipeId, ref bool __result)
        {
            if (!__result || (recipeId != Id && !CarrierAmmoConfig.IsAmmoRecipeId(recipeId))) return;
            if (AircraftCarrierPlugin.Enabled != null && !AircraftCarrierPlugin.Enabled.Value) return;
            __result = false;
        }
    }
}
