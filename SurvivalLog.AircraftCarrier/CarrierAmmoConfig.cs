using System;
using System.Collections.Generic;
using System.IO;
using GameCore.HotUpdate;
using SurvivalLog.DefenseShared;

namespace SurvivalLog.AircraftCarrier;

/// <summary>航母专用弹药道具与工作台配方注入：爆炸弹(99022)、燃烧弹(99023)、巡航导弹(99024)；普通子弹复用官方 26133。</summary>
internal static class CarrierAmmoConfig
{
    internal const int OfficialBulletId = 26133;
    internal const int ExplosiveId = 99022;
    internal const int IncendiaryId = 99023;
    internal const int MissileId = 99024;

    private const int DefenseLvKey = 4;
    private const string FallbackIcon = "../../Res/Material/UI_Item_Icon_Mat_zidan.png";
    private const string PackageModel = "Assets/RuntimeAssets/Prefabs/Furniture/P_Paperbox_009_S1_M02";
    private const string ResPrefix = "SurvivalLog.AircraftCarrier.Resources.";

    private sealed class AmmoDef
    {
        public int Id;
        public string Name, RecipeName, Des1, Des2, IconFile;
        public int StackLimit, SizeW, SizeH, Weight, Price, UseTimes, LifeMin;
    }

    private static readonly AmmoDef[] Defs =
    {
        new()
        {
            Id = ExplosiveId, Name = "爆炸弹", RecipeName = "爆炸弹 ×2",
            Des1 = "一盒 30 发航母无人机专用高爆弹药，存入航母弹药库后供无人机补弹。",
            Des2 = "航母弹药库装填使用",
            IconFile = "ac_ammo_explosive.png",
            StackLimit = 5, SizeW = 1, SizeH = 1, Weight = 250, Price = 45, UseTimes = 30, LifeMin = 40,
        },
        new()
        {
            Id = IncendiaryId, Name = "燃烧弹", RecipeName = "燃烧弹 ×2",
            Des1 = "一盒 25 发航母无人机专用燃烧弹药，存入航母弹药库后供无人机补弹。",
            Des2 = "航母弹药库装填使用",
            IconFile = "ac_ammo_incendiary.png",
            StackLimit = 5, SizeW = 1, SizeH = 1, Weight = 250, Price = 40, UseTimes = 25, LifeMin = 40,
        },
        new()
        {
            Id = MissileId, Name = "巡航导弹", RecipeName = "巡航导弹 ×3",
            Des1 = "航母 VLS 垂直发射井专用远程追踪导弹，存入航母弹药库后自动发射。",
            Des2 = "航母弹药库装填使用",
            IconFile = "ac_ammo_missile.png",
            StackLimit = 3, SizeW = 2, SizeH = 1, Weight = 800, Price = 60, UseTimes = 1, LifeMin = 45,
        },
    };

    private static readonly Dictionary<string, string> IconWebReady = new();

    internal static bool IsAmmoRecipeId(int id) => id == ExplosiveId || id == IncendiaryId || id == MissileId;

    internal static bool SentinelsGreen(
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_Item> it,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_ProductionList> pl,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_DefenseLv> dl)
    {
        try
        {
            var lv4 = dl.TryGetValue(DefenseLvKey, out var row) ? row : null;
            if (lv4 == null) return false;
            foreach (var d in Defs)
                if (!it.ContainsKey(d.Id) || !pl.ContainsKey(d.Id) || !Contains(lv4.unlock_recipes, d.Id))
                    return false;
            return true;
        }
        catch { return false; }
    }

    internal static void EnsureInjected(
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_Item> it,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_ProductionList> pl,
        Il2CppSystem.Collections.Generic.Dictionary<int, Config_DefenseLv> dl)
    {
        var lv4 = dl.TryGetValue(DefenseLvKey, out var row) ? row : null;
        if (lv4 != null && lv4.unlock_recipes == null) lv4.unlock_recipes = L();

        foreach (var d in Defs)
        {
            var iconWeb = EnsureAmmoIcon(d.IconFile) ?? FallbackIcon;
            InjectItem(it, d, iconWeb);
            InjectRecipe(pl, d);
            if (lv4 != null && !Contains(lv4.unlock_recipes, d.Id))
                lv4.unlock_recipes.Add(d.Id);
        }
    }

    private static void InjectItem(Il2CppSystem.Collections.Generic.Dictionary<int, Config_Item> it, AmmoDef d, string iconWeb)
    {
        if (!it.TryGetValue(d.Id, out var i) || i == null) { i = new Config_Item(); it[d.Id] = i; }
        i.ID = d.Id;
        i.ItemName = d.Name; i.ItemName_Local = d.Name;
        i.ItemDes1 = d.Des1; i.ItemDes1_Local = d.Des1;
        i.ItemDes2 = d.Des2; i.ItemDes2_Local = d.Des2;
        i.ValueDisplay1 = 0f; i.ValueDisplay2 = 0f; i.ValueDisplay3 = 0f; i.ValueDisplay4 = 0f; i.ValueDisplay5 = 0f;
        i.StackLimit = d.StackLimit;
        i.Category = 9;
        i.SubCategory = 12; // 官方弹药子分类 (Ammo)
        i.CanCook = false; i.FoodTag1 = 0; i.FoodTag2 = 0; i.FoodTag3 = 0;
        i.Size = L(d.SizeW, d.SizeH);
        i.price = d.Price; i.weight = d.Weight; i.Life = -1;
        i.IT_Rot_Threshold = 0f; i.It_Rot_Product_Id = L();
        i.UseTimes = d.UseTimes; i.CantUse = true; i.CanUsePeace = false;
        i.OverdueDebuff = L(); i.DebuffPow = L();
        i.Taste = 0; i.WishPower = 0; i.Story = 0; i.DailyMax = 0;
        i.Plant = 0; i.Plant_Fast = 0f; i.Burnable = false; i.BurnValue = 0; i.Trap = 0;
        i.TargetFurnitureID = 0;
        i.Prey_Rarity = 0; i.IT_Discovery_Exp = 0; i.CaptureExp = 0;
        i.ItemFmodPath = "event:/UI/put_jinshu";
        i.Icon = iconWeb; i.WebIcon = iconWeb; i.Model = PackageModel;
        i.ConditionSetId = 0; i.IsHighDemand = false; i.TradeValue = d.Price;
        i.RecommendType = 0; i.RecommendWeight = 0;
        i.InCodex = false; i.DemoTwoMode = 0; i.VaseLife = 0; i.VaseMoraleRate = 0f;
        i.VaseModel = ""; i.CanBrew = false; i.CutProductId = 0; i.TradeSellRate = 0f;
        i.KeepWeightOnUse = false; i.UseAction = 0;
    }

    private static void InjectRecipe(Il2CppSystem.Collections.Generic.Dictionary<int, Config_ProductionList> pl, AmmoDef d)
    {
        if (!pl.TryGetValue(d.Id, out var r) || r == null) { r = new Config_ProductionList(); pl[d.Id] = r; }
        r.ID = d.Id;
        r.ShopName = d.RecipeName; r.ShopName_Local = d.RecipeName;
        r.DemoTwoMode = 0; r.IsUseable = true;
        r.MaterialList = L(CarrierMaterialsCatalog.GetAmmoCraftMaterials(d.Id));
        var prodCount = CarrierMaterialsCatalog.GetAmmoCraftProductCount(d.Id);
        var products = new Il2CppSystem.Collections.Generic.List<int>();
        for (var i = 0; i < prodCount; i++) products.Add(d.Id);
        r.ProductID = products;
        r.FailedID = L();
        r.Level = 1; r.DiscountRate = 1f; r.LifeMin = d.LifeMin;
        r.show_level = 0; r.craft_level = 0;
        r.perfect_item_id = L(); r.perfect_rate = 0f;
        r.discovery_exp = 20; r.InCodex = true; r.NoteCategory = 6; r.defense_exp = 10;
    }

    private static string EnsureAmmoIcon(string iconFile)
    {
        if (IconWebReady.TryGetValue(iconFile, out var cached)) return cached;
        string webPath = null;
        try
        {
            var root = Path.GetFullPath(Path.Combine(BepInEx.Paths.BepInExRootPath, ".."));
            var resDir = Path.Combine(root, "SurvivalLog_Data", "StreamingAssets", "WebUI", "Res");
            if (Directory.Exists(resDir))
            {
                var bytes = ModDevices.ReadEmbeddedIcon(ResPrefix + iconFile);
                if (bytes != null && bytes.Length > 0)
                {
                    var dir = Path.Combine(resDir, "Icon");
                    Directory.CreateDirectory(dir);
                    var target = Path.Combine(dir, iconFile);
                    var fi = new FileInfo(target);
                    if (!fi.Exists || fi.Length != bytes.Length)
                    {
                        var tmp = target + ".tmp";
                        File.WriteAllBytes(tmp, bytes);
                        File.Move(tmp, target, true);
                    }
                    webPath = "../../Res/Icon/" + iconFile;
                }
            }
        }
        catch (Exception e) { AircraftCarrierPlugin.Trace("[AC] ammo icon " + iconFile + ": " + e.Message); }
        IconWebReady[iconFile] = webPath;
        return webPath;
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
}
