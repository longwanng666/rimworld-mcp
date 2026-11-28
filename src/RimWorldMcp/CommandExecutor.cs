using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Text;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace RimWorldMcp
{
    internal sealed class UserError : Exception
    {
        public UserError(string message) : base(message)
        {
        }
    }

    internal static class CommandExecutor
    {
        public static string Execute(string tool, JsonObject args)
        {
            if (tool == "mod_check")
            {
                return ModCheck();
            }
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null)
            {
                throw new UserError("游戏尚未进入殖民地（当前无地图）");
            }

            switch (tool)
            {
                case "world_state":
                    return WorldState(Find.CurrentMap);
                case "colonists":
                    return Colonists(Find.CurrentMap);
                case "resources":
                    return Resources(Find.CurrentMap);
                case "draft":
                    return Draft(Find.CurrentMap, args);
                case "designate":
                    return Designate(Find.CurrentMap, args);
                case "designations_of":
                    return DesignationsOf(Find.CurrentMap, args);
                case "camera_jump":
                    return CameraJump(Find.CurrentMap, args);
                case "find_empty_rect":
                    return FindEmptyRect(Find.CurrentMap, args);
                case "zone_create_stockpile":
                    return ZoneCreateStockpile(Find.CurrentMap, args);
                case "zone_set_filter":
                    return ZoneSetFilter(Find.CurrentMap, args);
                case "zone_list":
                    return ZoneList(Find.CurrentMap);
                case "zone_rename":
                    return ZoneRename(Find.CurrentMap, args);
                case "zone_remove":
                    return ZoneRemove(Find.CurrentMap, args);
                case "zone_expand":
                    return ZoneResize(Find.CurrentMap, args, true);
                case "zone_shrink":
                    return ZoneResize(Find.CurrentMap, args, false);
                case "work_priorities":
                    return WorkPriorities(Find.CurrentMap, args);
                case "work_set_priority":
                    return WorkSetPriority(Find.CurrentMap, args);
                case "pawn_work_list":
                    return PawnWorkList(Find.CurrentMap, args);
                case "pawn_set_work_priority":
                    return PawnSetWorkPriority(Find.CurrentMap, args);
                case "pawn_work_debug":
                    return PawnWorkDebug(Find.CurrentMap, args);
                case "game_speed":
                    return GameSpeed(Find.CurrentMap, args);
                case "research_list":
                    return ResearchList();
                case "research_set":
                    return ResearchSet(args);
                case "buildable_list":
                    return BuildableList();
                case "build_at":
                    return BuildAt(Find.CurrentMap, args);
                case "trade_list":
                    return TradeList(Find.CurrentMap);
                case "trade_offer":
                    return TradeOffer(Find.CurrentMap, args);
                case "trade_execute":
                    return TradeExecuteLedger(Find.CurrentMap, args);
                case "caravan_list":
                    return CaravanList(Find.CurrentMap);
                case "world_targets":
                    return WorldTargets(Find.CurrentMap);
                case "caravan_estimate":
                    return CaravanEstimate(Find.CurrentMap, args);
                case "caravan_send":
                    return CaravanSend(Find.CurrentMap, args);
                case "food_inventory":
                    return FoodInventory(Find.CurrentMap);
                case "caravan_inventory":
                    return CaravanInventory(Find.CurrentMap, args);
                case "caravan_trade_list":
                    return CaravanTradeList(Find.CurrentMap, args);
                case "caravan_trade_execute":
                    return CaravanTradeExecute(Find.CurrentMap, args);
                case "item_search":
                    return ItemSearch(Find.CurrentMap, args);
                case "threats":
                    return Threats(Find.CurrentMap);
                case "battle_state":
                    return BattleState(Find.CurrentMap);
                case "attack":
                    return Attack(Find.CurrentMap, args);
                case "neutral_targets":
                    return NeutralTargets(Find.CurrentMap, args);
                case "mod_check":
                    return ModCheck();
                default:
                    throw new UserError("未知工具：" + tool);
            }
        }

        private static string ModCheck()
        {
            var sb = new StringBuilder();
            sb.Append("游戏版本：").Append(VersionControl.CurrentVersionString);
            sb.Append("\nMod 版本（DLL）：").Append(McpServer.Build);
            ModContentPack mod = LoadedModManager.RunningModsListForReading
                .FirstOrDefault(m => string.Equals(m.PackageId, "local.rimworld.mcp", StringComparison.OrdinalIgnoreCase));
            if (mod != null && mod.ModMetaData != null)
            {
                sb.Append("\nAbout modVersion：").Append(mod.ModMetaData.ModVersion);
                sb.Append("\nAbout supportedVersions：").Append(string.Join(", ",
                    mod.ModMetaData.SupportedVersionsReadOnly.Select(v => v.ToString()).ToArray()));
            }
            else
            {
                sb.Append("\nAbout：未找到已加载的 local.rimworld.mcp");
            }
            Assembly asm = Assembly.GetExecutingAssembly();
            sb.Append("\nDLL ImageRuntimeVersion：").Append(asm.ImageRuntimeVersion);
            TargetFrameworkAttribute tf = asm.GetCustomAttribute<TargetFrameworkAttribute>();
            sb.Append("\nDLL TargetFramework：").Append(tf == null ? "未声明" : tf.FrameworkName);
            sb.Append("\nHarmony：").Append(typeof(Harmony).Assembly.GetName().Version);
            AddPatchCheck(sb, "Root.Update", typeof(Root).GetMethod("Update"));
            AddPatchCheck(sb, "Root_Play.Update", typeof(Root_Play).GetMethod("Update"));
            bool hasComponent = Current.Game != null && Current.Game.components != null &&
                Current.Game.components.Any(c => c is McpGameComponent);
            sb.Append("\nMcpGameComponent：").Append(hasComponent ? "存在" : "不存在");
            sb.Append("\nMcpServer：").Append(McpServer.Started ? "started" : "not started");
            return sb.ToString();
        }

        private static void AddPatchCheck(StringBuilder sb, string label, MethodInfo method)
        {
            if (method == null)
            {
                sb.Append("\nPatch ").Append(label).Append("：原方法不存在");
                return;
            }
            Patches info = Harmony.GetPatchInfo(method);
            bool hit = info != null && info.Postfixes != null &&
                info.Postfixes.Any(p => p.owner == "local.rimworld.mcp");
            sb.Append("\nPatch ").Append(label).Append("：").Append(hit ? "命中" : "未命中");
            if (hit)
            {
                Patch patch = info.Postfixes.First(p => p.owner == "local.rimworld.mcp");
                sb.Append("（owner=").Append(patch.owner).Append("，priority=").Append(patch.priority).Append("）");
            }
        }

        private static string WorldState(Map map)
        {
            var colonists = map.mapPawns.FreeColonistsSpawned;
            float foodDays = FoodDays(map, colonists);
            var longLat = Find.WorldGrid.LongLatOf(map.Tile);
            long ticks = Find.TickManager.TicksAbs;
            int year = GenDate.Year(ticks, longLat.x);
            Quadrum quadrum = GenDate.Quadrum(ticks, longLat.x);
            int day = GenDate.DayOfQuadrum(ticks, longLat.x) + 1;
            int hour = GenDate.HourInteger(ticks, longLat.x);
            Season season = GenDate.Season(ticks, longLat);
            string research;
            try
            {
                var project = Find.ResearchManager.GetProject();
                research = project == null ? "无" : project.LabelCap.ToString();
            }
            catch
            {
                research = "未知";
            }

            var sb = new StringBuilder();
            sb.Append(year).Append(" 年 ").Append(QuadrumLabel(quadrum)).Append(" 第 ").Append(day).Append(" 天 ")
              .Append(hour).Append(" 时，")
              .Append(SeasonLabel(season)).Append("，")
              .Append(colonists.Count).Append(" 名殖民者，")
              .Append("财富 ").Append(map.PlayerWealthForStoryteller.ToString("N0", CultureInfo.InvariantCulture)).Append("，")
              .Append("食物约 ").Append(foodDays.ToString("0.0", CultureInfo.InvariantCulture)).Append(" 天，")
              .Append(PowerSummary(map)).Append("，")
              .Append("户外 ").Append(map.mapTemperature.OutdoorTemp.ToString("0.#", CultureInfo.InvariantCulture)).Append("℃，")
              .Append("天气").Append(WeatherLabel(map.weatherManager != null ? map.weatherManager.curWeather : null)).Append("，")
              .Append("研究「").Append(research).Append("」。 ")
              .Append(ConstructionSummary(map));
            string shortages = Shortages(map);
            if (shortages.Length > 0)
            {
                sb.Append(" 注意：").Append(shortages).Append("。");
            }
            return sb.ToString();
        }

        private static string Colonists(Map map)
        {
            var pawns = map.mapPawns.FreeColonistsSpawned;
            if (pawns.Count == 0)
            {
                return "没有殖民者。";
            }

            var sb = new StringBuilder();
            sb.Append("殖民者 ").Append(pawns.Count).Append(" 人：");
            foreach (Pawn pawn in pawns.OrderBy(p => p.Name.ToStringShort, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append("\n- ").Append(pawn.Name.ToStringShort).Append("(id=")
                  .Append(pawn.thingIDNumber).Append(")(")
                  .Append(pawn.Position.x).Append(",").Append(pawn.Position.z).Append(")：");
                if (pawn.Dead)
                {
                    sb.Append("已死亡");
                    continue;
                }
                if (pawn.Downed)
                {
                    sb.Append("倒地，");
                }
                float health = pawn.health != null && pawn.health.summaryHealth != null
                    ? pawn.health.summaryHealth.SummaryHealthPercent * 100f
                    : 100f;
                float mood = pawn.needs != null && pawn.needs.mood != null
                    ? pawn.needs.mood.CurLevelPercentage * 100f
                    : 0f;
                sb.Append("健康 ").Append(health.ToString("0", CultureInfo.InvariantCulture)).Append("%，")
                  .Append("心情 ").Append(mood.ToString("0", CultureInfo.InvariantCulture)).Append("%（")
                  .Append(MoodLabel(mood)).Append("），")
                  .Append("擅长 ").Append(TopSkills(pawn)).Append("，")
                  .Append("当前 ").Append(CurrentWork(pawn)).Append("。");
            }
            return sb.ToString();
        }

        private static string Resources(Map map)
        {
            float foodNutrition = 0f;
            int medicine = 0;
            int components = 0;
            int steel = 0;
            int wood = 0;
            int silver = 0;
            int cloth = 0;
            int chemfuel = 0;

            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || thing.Destroyed || !thing.Spawned || thing.stackCount <= 0)
                {
                    continue;
                }
                ThingDef def = thing.def;
                if (def == null)
                {
                    continue;
                }

                if (def.category == ThingCategory.Item && def.IsNutritionGivingIngestible)
                {
                    var rot = thing.TryGetComp<CompRottable>();
                    if (rot != null && rot.Stage != RotStage.Fresh)
                    {
                        continue;
                    }
                    foodNutrition += thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount;
                    continue;
                }
                if (def.IsMedicine)
                {
                    medicine += thing.stackCount;
                    continue;
                }
                switch (def.defName)
                {
                    case "ComponentIndustrial":
                    case "ComponentSpacer":
                        components += thing.stackCount;
                        break;
                    case "Steel":
                        steel += thing.stackCount;
                        break;
                    case "WoodLog":
                        wood += thing.stackCount;
                        break;
                    case "Silver":
                        silver += thing.stackCount;
                        break;
                    case "Cloth":
                        cloth += thing.stackCount;
                        break;
                    case "Chemfuel":
                        chemfuel += thing.stackCount;
                        break;
                }
            }

            float days = FoodDays(map, map.mapPawns.FreeColonistsSpawned);
            var sb = new StringBuilder();
            sb.Append("食物 ").Append(foodNutrition.ToString("0", CultureInfo.InvariantCulture)).Append(" 营养");
            if (days >= 0f)
            {
                sb.Append("（约 ").Append(days.ToString("0.0", CultureInfo.InvariantCulture)).Append(" 天）");
            }
            sb.Append("；医药 ").Append(medicine)
              .Append("；零部件 ").Append(components)
              .Append("；钢铁 ").Append(steel)
              .Append("；木材 ").Append(wood)
              .Append("；白银 ").Append(silver)
              .Append("；布料 ").Append(cloth)
              .Append("；化合燃料 ").Append(chemfuel).Append("。");

            var warnings = new List<string>();
            if (days >= 0f && days < 2f)
            {
                warnings.Add("食物不足 2 天");
            }
            if (medicine < 5)
            {
                warnings.Add("缺医药");
            }
            if (components < 5)
            {
                warnings.Add("缺零部件");
            }
            if (steel < 40)
            {
                warnings.Add("缺钢铁");
            }
            if (warnings.Count > 0)
            {
                sb.Append(" 紧缺：").Append(string.Join("、", warnings.ToArray())).Append("。");
            }
            return sb.ToString();
        }

        private static string Draft(Map map, JsonObject args)
        {
            string key = args.GetString("colonist");
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new UserError("缺少 colonist（姓名或序号）");
            }
            int x = args.GetInt("x", int.MinValue);
            int z = args.GetInt("z", int.MinValue);
            if (x == int.MinValue || z == int.MinValue)
            {
                throw new UserError("缺少 x 或 z 坐标");
            }
            if (!args.GetBool("draft", true))
            {
                throw new UserError("最小闭环只支持征召移动（draft 必须为 true）");
            }

            var pawns = map.mapPawns.FreeColonistsSpawned;
            Pawn pawn = FindColonist(pawns, key);
            if (pawn == null)
            {
                throw new UserError("找不到殖民者「" + key + "」；可用：" + string.Join("、", pawns.Select(p => p.Name.ToStringShort).ToArray()));
            }
            if (pawn.Dead)
            {
                throw new UserError(pawn.Name.ToStringShort + " 已死亡");
            }
            if (pawn.Downed)
            {
                throw new UserError(pawn.Name.ToStringShort + " 已倒地，无法行动");
            }
            if (pawn.Map != map || !pawn.Spawned)
            {
                throw new UserError(pawn.Name.ToStringShort + " 不在这张地图");
            }

            var cell = new IntVec3(x, 0, z);
            if (!cell.InBounds(map))
            {
                throw new UserError("目标 (" + x + "," + z + ") 超出地图范围");
            }
            if (!cell.Walkable(map))
            {
                throw new UserError("目标 (" + x + "," + z + ") 不可通行；" + pawn.Name.ToStringShort + " 在 (" + pawn.Position.x + "," + pawn.Position.z + ")");
            }
            if (pawn.Position == cell)
            {
                return pawn.Name.ToStringShort + " 已在目标点 (" + x + "," + z + ")。";
            }

            bool wasDrafted = pawn.drafter != null && pawn.drafter.Drafted;
            if (pawn.drafter != null && !pawn.drafter.Drafted)
            {
                pawn.drafter.Drafted = true;
            }

            Job job = JobMaker.MakeJob(JobDefOf.Goto, cell);
            job.playerForced = true;
            bool accepted = pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc, false);
            if (!accepted)
            {
                throw new UserError("命令未被接受；" + pawn.Name.ToStringShort + " 当前无法前往 (" + x + "," + z + ")");
            }

            float distance = pawn.Position.DistanceTo(cell);
            return (wasDrafted ? "已命令 " : "已征召 ")
                + pawn.Name.ToStringShort + " 前往 (" + x + "," + z + ")，"
                + "直线约 " + distance.ToString("0", CultureInfo.InvariantCulture) + " 格，当前状态："
                + CurrentWork(pawn) + "。";
        }

        private static string CameraJump(Map map, JsonObject args)
        {
            int x = args.GetInt("x", int.MinValue);
            int z = args.GetInt("z", int.MinValue);
            if (x == int.MinValue || z == int.MinValue)
            {
                throw new UserError("camera_jump 需要 x 和 z");
            }
            var cell = new IntVec3(x, 0, z);
            if (!cell.InBounds(map))
            {
                throw new UserError("坐标超出地图范围：(" + x + "," + z + ")");
            }
            Find.CameraDriver.JumpToCurrentMapLoc(cell);
            string result = "镜头已跳到 (" + x + "," + z + ")，只移动镜头，不改地图。";
            if (args.ContainsKey("rect") || args.ContainsKey("points"))
            {
                result += "\n" + AreaReport(map, ResolveArea(map, args));
            }
            return result;
        }

        private static string FindEmptyRect(Map map, JsonObject args)
        {
            int width = args.GetInt("width", int.MinValue);
            int height = args.GetInt("height", int.MinValue);
            object nearValue;
            var near = args.TryGetValue("nearCell", out nearValue) ? nearValue as JsonObject : null;
            if (width <= 0 || height <= 0 || width > 50 || height > 50)
            {
                throw new UserError("width/height 必须在 1..50");
            }
            if (near == null)
            {
                throw new UserError("需要 nearCell:{x,z}");
            }
            int nx = near.GetInt("x", int.MinValue);
            int nz = near.GetInt("z", int.MinValue);
            if (nx == int.MinValue || nz == int.MinValue)
            {
                throw new UserError("nearCell 缺少 x/z");
            }

            var occupancy = new Dictionary<IntVec3, bool>();
            int maxRadius = Math.Max(map.Size.x, map.Size.z);
            for (int radius = 0; radius <= maxRadius; radius++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        if (Math.Abs(dx) != radius && Math.Abs(dz) != radius)
                        {
                            continue;
                        }
                        int x1 = nx - width / 2 + dx;
                        int z1 = nz - height / 2 + dz;
                        int x2 = x1 + width - 1;
                        int z2 = z1 + height - 1;
                        if (x1 < 0 || z1 < 0 || x2 >= map.Size.x || z2 >= map.Size.z)
                        {
                            continue;
                        }
                        bool clear = true;
                        for (int x = x1; x <= x2 && clear; x++)
                        {
                            for (int z = z1; z <= z2; z++)
                            {
                                var cell = new IntVec3(x, 0, z);
                                bool busy;
                                if (!occupancy.TryGetValue(cell, out busy))
                                {
                                    busy = IsCellOccupied(map, cell);
                                    occupancy[cell] = busy;
                                }
                                if (busy)
                                {
                                    clear = false;
                                    break;
                                }
                            }
                        }
                        if (clear)
                        {
                            return "找到空矩形：" + width + "×" + height + " (" + x1 + "," + z1 + ")-(" + x2 + "," + z2 + ")。";
                        }
                    }
                }
            }
            throw new UserError("在 (" + nx + "," + nz + ") 附近找不到 " + width + "×" + height + " 空矩形");
        }

        private static bool IsCellOccupied(Map map, IntVec3 cell)
        {
            if (map.zoneManager.ZoneAt(cell) != null)
            {
                return true;
            }
            foreach (Thing thing in cell.GetThingList(map))
            {
                if (thing is Plant)
                {
                    var plant = (Plant)thing;
                    if (plant.def.plant != null &&
                        (plant.def.plant.IsTree || (plant.def.plant.harvestedThingDef != null &&
                         plant.def.plant.harvestedThingDef.defName == "WoodLog")))
                    {
                        return true;
                    }
                }
                if (thing.def.building != null || thing is Blueprint || thing is Frame)
                {
                    return true;
                }
                if (thing.def.category == ThingCategory.Item || thing is Pawn)
                {
                    return true;
                }
            }
            return !cell.Walkable(map);
        }

        private static string AreaReport(Map map, List<IntVec3> cells)
        {
            var blocked = new List<IntVec3>();
            var buildings = new List<IntVec3>();
            var items = new List<IntVec3>();
            var trees = new List<IntVec3>();
            var pawns = new List<IntVec3>();

            foreach (IntVec3 cell in cells)
            {
                List<Thing> things = cell.GetThingList(map);
                bool isTree = things.Any(t => t is Plant && ((Plant)t).def.plant != null &&
                    (((Plant)t).def.plant.IsTree || (((Plant)t).def.plant.harvestedThingDef != null &&
                     ((Plant)t).def.plant.harvestedThingDef.defName == "WoodLog")));
                bool isBuilding = things.Any(t => t.def.building != null || t is Blueprint || t is Frame);
                bool isItem = things.Any(t => t.def.category == ThingCategory.Item);
                bool isPawn = things.Any(t => t is Pawn);
                if (isTree)
                {
                    trees.Add(cell);
                }
                else if (isBuilding)
                {
                    buildings.Add(cell);
                }
                else if (isItem)
                {
                    items.Add(cell);
                }
                else if (isPawn)
                {
                    pawns.Add(cell);
                }
                else if (!cell.Walkable(map))
                {
                    blocked.Add(cell);
                }
            }

            int occupied = blocked.Count + buildings.Count + items.Count + trees.Count + pawns.Count;
            var sb = new StringBuilder();
            sb.Append("区域 ").Append(cells.Count).Append(" 格：");
            if (occupied == 0)
            {
                sb.Append("全部为空地/可通行。");
                return sb.ToString();
            }
            sb.Append("占用/阻挡 ").Append(occupied).Append(" 格");
            AppendAreaGroup(sb, "不可通行", blocked);
            AppendAreaGroup(sb, "建筑/蓝图", buildings);
            AppendAreaGroup(sb, "物品", items);
            AppendAreaGroup(sb, "树", trees);
            AppendAreaGroup(sb, "单位", pawns);
            sb.Append("；其余 ").Append(Math.Max(0, cells.Count - occupied)).Append(" 格空地。");
            return sb.ToString();
        }

        private static void AppendAreaGroup(StringBuilder sb, string label, List<IntVec3> cells)
        {
            if (cells.Count == 0)
            {
                return;
            }
            sb.Append("；").Append(label).Append(" ").Append(cells.Count).Append("：");
            for (int i = 0; i < cells.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(" ");
                }
                sb.Append("(").Append(cells[i].x).Append(",").Append(cells[i].z).Append(")");
            }
        }

        private static string ZoneCreateStockpile(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            List<IntVec3> cells = ResolveArea(map, args);
            var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            int added = 0;
            int skipped = 0;
            foreach (IntVec3 cell in cells)
            {
                if (map.zoneManager.ZoneAt(cell) != null)
                {
                    skipped++;
                    continue;
                }
                zone.AddCell(cell);
                added++;
            }
            if (added == 0)
            {
                throw new UserError("没有可划入储存区的格子（已占用 " + skipped + " 格）");
            }
            map.zoneManager.RegisterZone(zone);
            string name = args.GetString("name");
            if (!string.IsNullOrEmpty(name))
            {
                zone.label = name;
            }
            string priorityText = args.GetString("priority");
            if (!string.IsNullOrEmpty(priorityText))
            {
                StoragePriority priority;
                if (!Enum.TryParse(priorityText, true, out priority))
                {
                    throw new UserError("未知 priority：" + priorityText);
                }
                zone.settings.Priority = priority;
            }
            sw.Stop();
            string suffix = skipped > 0 ? "，跳过 " + skipped + " 格（已被其他区域占用）" : string.Empty;
            return "已创建储存区 #" + zone.ID + "「" + zone.label + "」：" + added + " 格，优先级 " + zone.settings.Priority + suffix +
                "；最终 rect=" + ZoneRectText(zone) + "，格数=" + zone.CellCount + "，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string ZoneSetFilter(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = GetZoneKey(args);
            Zone_Stockpile zone = FindStockpile(map, key);
            string mode = (args.GetString("mode") ?? "only").Trim().ToLowerInvariant();
            var items = ReadStringList(args, "items");
            var categories = ReadStringList(args, "categories");
            if (mode != "allow_all" && mode != "disallow_all" && items.Count == 0 && categories.Count == 0)
            {
                throw new UserError("mode=" + mode + " 需要 items 或 categories");
            }

            ThingFilter filter = zone.settings.filter;
            if (mode == "only" || mode == "disallow_all")
            {
                filter.SetDisallowAll(new List<ThingDef>(), new List<SpecialThingFilterDef>());
            }
            else if (mode == "allow_all")
            {
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    filter.SetAllow(def, true);
                }
            }
            else if (mode != "add" && mode != "remove")
            {
                throw new UserError("未知 mode：" + mode);
            }

            bool allow = mode != "remove" && mode != "disallow_all";
            foreach (string item in items)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(item);
                if (def == null)
                {
                    throw new UserError("找不到物品 defName：" + item);
                }
                filter.SetAllow(def, allow);
            }
            foreach (string categoryName in categories)
            {
                ThingCategoryDef category = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(categoryName);
                if (category == null)
                {
                    throw new UserError("找不到类别 defName：" + categoryName);
                }
                filter.SetAllow(category, allow, null, null);
            }
            zone.Notify_SettingsChanged();
            string allowState = (mode == "only" || mode == "disallow_all") ? "，其余禁止" :
                (mode == "add" || mode == "remove" ? "，其余保持" : "，全部允许");
            string request = "mode=" + mode + "，允许类别=[" + string.Join(",", categories.ToArray()) +
                "]，允许物品=[" + string.Join(",", items.ToArray()) + "]" + allowState;
            var probes = new List<string>();
            foreach (string probeName in new[] { "WoodLog", "Steel", "MealSimple" })
            {
                ThingDef probe = DefDatabase<ThingDef>.GetNamedSilentFail(probeName);
                if (probe != null)
                {
                    probes.Add(probeName + "=" + (filter.Allows(probe) ? "允许" : "禁止"));
                }
            }
            sw.Stop();
            return "已更新储存区 #" + zone.ID + "「" + zone.label + "」：" + request +
                "；过滤后 " + ZoneFilterSummary(zone) + "；探针 " + string.Join("，", probes.ToArray()) +
                "；最终 rect=" + ZoneRectText(zone) + "，格数=" + zone.CellCount + "，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string ZoneList(Map map)
        {
            var sw = Stopwatch.StartNew();
            var zones = map.zoneManager.AllZones.OfType<Zone_Stockpile>().ToList();
            if (zones.Count == 0)
            {
                sw.Stop();
                return "储存区：无。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            var sb = new StringBuilder();
            foreach (Zone_Stockpile zone in zones.OrderBy(z => z.ID))
            {
                if (sb.Length > 0)
                {
                    sb.Append("\n");
                }
                sb.Append("#").Append(zone.ID).Append("「").Append(zone.label).Append("」")
                  .Append("rect=").Append(ZoneRectText(zone)).Append(" ")
                  .Append(zone.CellCount).Append(" 格，优先级 ").Append(zone.settings.Priority)
                  .Append("，").Append(ZoneFilterSummary(zone)).Append("。")
                  .Append("\ncells: ").Append(ZoneCellsText(zone));
            }
            sw.Stop();
            sb.Append("\n耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string ZoneRename(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            Zone_Stockpile zone = FindStockpile(map, GetZoneKey(args));
            string newName = args.GetString("newName");
            if (string.IsNullOrWhiteSpace(newName))
            {
                throw new UserError("缺少 newName");
            }
            string oldName = zone.label;
            zone.label = newName.Trim();
            sw.Stop();
            return "已重命名储存区 #" + zone.ID + "：旧名「" + oldName + "」→ 新名「" + zone.label +
                "」；最终 rect=" + ZoneRectText(zone) + "，格数=" + zone.CellCount + "，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string ZoneRemove(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            Zone_Stockpile zone = FindStockpile(map, GetZoneKey(args));
            var cells = new List<IntVec3>(zone.Cells);
            int itemsBefore = CountItems(map, cells);
            string oldName = zone.label;
            string rect = ZoneRectText(zone);
            int cellCount = zone.CellCount;
            int id = zone.ID;
            zone.Delete();
            int itemsAfter = CountItems(map, cells);
            sw.Stop();
            string itemState = itemsBefore == itemsAfter
                ? "区内物品 " + itemsBefore + " 件仍在原地（未销毁）"
                : "警告：删除前 " + itemsBefore + " 件，删除后 " + itemsAfter + " 件";
            return "已删除储存区 #" + id + "「" + oldName + "」：删除前 rect=" + rect + "，格数=" + cellCount +
                "，最终 rect=已删除，格数=0；" + itemState + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string ZoneResize(Map map, JsonObject args, bool expand)
        {
            var sw = Stopwatch.StartNew();
            Zone_Stockpile zone = FindStockpile(map, GetZoneKey(args));
            List<IntVec3> target = ResolveArea(map, args);
            int targetMinX = target.Min(c => c.x);
            int targetMaxX = target.Max(c => c.x);
            int targetMinZ = target.Min(c => c.z);
            int targetMaxZ = target.Max(c => c.z);
            int curMinX, curMaxX, curMinZ, curMaxZ;
            ZoneBounds(zone, out curMinX, out curMaxX, out curMinZ, out curMaxZ);

            int minX, maxX, minZ, maxZ;
            if (expand)
            {
                minX = Math.Min(curMinX, targetMinX);
                maxX = Math.Max(curMaxX, targetMaxX);
                minZ = Math.Min(curMinZ, targetMinZ);
                maxZ = Math.Max(curMaxZ, targetMaxZ);
                var current = new HashSet<IntVec3>(zone.Cells);
                var conflicts = new List<string>();
                for (int x = minX; x <= maxX; x++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        var cell = new IntVec3(x, 0, z);
                        if (current.Contains(cell))
                        {
                            continue;
                        }
                        string conflict = CellConflictText(map, cell, current);
                        if (conflict != null)
                        {
                            conflicts.Add(conflict);
                        }
                    }
                }
                if (conflicts.Count > 0)
                {
                    throw new UserError("扩区冲突 " + conflicts.Count + " 格：" + string.Join("；", conflicts.ToArray()));
                }
                for (int x = minX; x <= maxX; x++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        var cell = new IntVec3(x, 0, z);
                        if (!current.Contains(cell))
                        {
                            zone.AddCell(cell);
                        }
                    }
                }
            }
            else
            {
                minX = Math.Max(curMinX, targetMinX);
                maxX = Math.Min(curMaxX, targetMaxX);
                minZ = Math.Max(curMinZ, targetMinZ);
                maxZ = Math.Min(curMaxZ, targetMaxZ);
                if (minX > maxX || minZ > maxZ)
                {
                    throw new UserError("收缩后区域为空");
                }
                var keep = new HashSet<IntVec3>();
                for (int x = minX; x <= maxX; x++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        keep.Add(new IntVec3(x, 0, z));
                    }
                }
                var remove = zone.Cells.Where(cell => !keep.Contains(cell)).ToList();
                var current = new HashSet<IntVec3>(zone.Cells);
                var conflicts = new List<string>();
                foreach (IntVec3 cell in remove)
                {
                    string conflict = CellConflictText(map, cell, current);
                    if (conflict != null)
                    {
                        conflicts.Add(conflict);
                    }
                }
                if (conflicts.Count > 0)
                {
                    throw new UserError("缩区冲突 " + conflicts.Count + " 格：" + string.Join("；", conflicts.ToArray()));
                }
                foreach (IntVec3 cell in remove)
                {
                    zone.RemoveCell(cell);
                }
            }
            zone.CheckContiguous();
            sw.Stop();
            return (expand ? "已扩展" : "已收缩") + "储存区 #" + zone.ID + "「" + zone.label +
                "」：最终 rect=" + ZoneRectText(zone) + "，格数=" + zone.CellCount + "，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string GetZoneKey(JsonObject args)
        {
            string key = args.GetString("zoneId");
            if (string.IsNullOrEmpty(key))
            {
                key = args.GetString("zone");
            }
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("缺少 zoneId");
            }
            return key;
        }

        private static void ZoneBounds(Zone zone, out int minX, out int maxX, out int minZ, out int maxZ)
        {
            minX = int.MaxValue;
            maxX = int.MinValue;
            minZ = int.MaxValue;
            maxZ = int.MinValue;
            foreach (IntVec3 cell in zone.Cells)
            {
                minX = Math.Min(minX, cell.x);
                maxX = Math.Max(maxX, cell.x);
                minZ = Math.Min(minZ, cell.z);
                maxZ = Math.Max(maxZ, cell.z);
            }
        }

        private static string ZoneRectText(Zone zone)
        {
            int minX, maxX, minZ, maxZ;
            ZoneBounds(zone, out minX, out maxX, out minZ, out maxZ);
            if (minX == int.MaxValue)
            {
                return "-";
            }
            string suffix = (maxX - minX + 1) * (maxZ - minZ + 1) == zone.CellCount ? string.Empty : "（外接）";
            return "(" + minX + "," + minZ + ")-(" + maxX + "," + maxZ + ")" + suffix;
        }

        private static string ZoneCellsText(Zone zone)
        {
            return string.Join(" ", zone.Cells.OrderBy(c => c.z).ThenBy(c => c.x)
                .Select(c => "(" + c.x + "," + c.z + ")").ToArray());
        }

        private static string CellConflictText(Map map, IntVec3 cell, HashSet<IntVec3> current)
        {
            var labels = new List<string>();
            foreach (Thing thing in cell.GetThingList(map))
            {
                if (thing is Plant)
                {
                    var plant = (Plant)thing;
                    if (plant.def.plant != null &&
                        (plant.def.plant.IsTree || (plant.def.plant.harvestedThingDef != null &&
                         plant.def.plant.harvestedThingDef.defName == "WoodLog")))
                    {
                        AddUnique(labels, "树");
                    }
                }
                if (thing.def.building != null || thing is Blueprint || thing is Frame)
                {
                    AddUnique(labels, "建筑/蓝图");
                }
                if (thing.def.category == ThingCategory.Item)
                {
                    AddUnique(labels, "物品");
                }
                if (thing is Pawn)
                {
                    AddUnique(labels, "单位");
                }
            }
            if (map.zoneManager.ZoneAt(cell) != null && !current.Contains(cell))
            {
                AddUnique(labels, "其他区域");
            }
            if (!cell.Walkable(map))
            {
                AddUnique(labels, "不可通行");
            }
            if (labels.Count == 0)
            {
                return null;
            }
            return "(" + cell.x + "," + cell.z + ")" + string.Join("/", labels.ToArray());
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (!list.Contains(value))
            {
                list.Add(value);
            }
        }

        private static int CountItems(Map map, List<IntVec3> cells)
        {
            int count = 0;
            foreach (IntVec3 cell in cells)
            {
                foreach (Thing thing in cell.GetThingList(map))
                {
                    if (thing.def.category == ThingCategory.Item)
                    {
                        count += thing.stackCount;
                    }
                }
            }
            return count;
        }

        private static Zone_Stockpile FindStockpile(Map map, string key)
        {
            string raw = key.Trim();
            if (raw.StartsWith("#"))
            {
                raw = raw.Substring(1);
            }
            int id;
            if (int.TryParse(raw, out id))
            {
                Zone_Stockpile byId = map.zoneManager.AllZones.OfType<Zone_Stockpile>().FirstOrDefault(z => z.ID == id);
                if (byId != null)
                {
                    return byId;
                }
            }
            var byName = map.zoneManager.AllZones.OfType<Zone_Stockpile>()
                .Where(z => string.Equals(z.label, key, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byName.Count == 1)
            {
                return byName[0];
            }
            if (byName.Count > 1)
            {
                throw new UserError("区域名「" + key + "」不唯一，请用 #ID");
            }
            throw new UserError("找不到储存区：" + key);
        }

        private static string ZoneFilterSummary(Zone_Stockpile zone)
        {
            int count = zone.settings.filter.AllowedDefCount;
            if (count <= 0)
            {
                return "不收任何物品";
            }
            if (count >= DefDatabase<ThingDef>.DefCount)
            {
                return "收全部物品";
            }
            var names = zone.settings.filter.AllowedThingDefs.Take(4).Select(def => def.LabelCap.ToString()).ToList();
            string suffix = count > names.Count ? " 等 " + count + " 项" : string.Empty;
            return "收 " + string.Join("、", names.ToArray()) + suffix;
        }

        private static List<string> ReadStringList(JsonObject args, string key)
        {
            var result = new List<string>();
            object value;
            if (!args.TryGetValue(key, out value) || value == null)
            {
                return result;
            }
            var list = value as List<object>;
            if (list == null)
            {
                throw new UserError(key + " 必须是数组");
            }
            foreach (object item in list)
            {
                string text = item as string;
                if (!string.IsNullOrEmpty(text))
                {
                    result.Add(text);
                }
            }
            return result;
        }
        private sealed class WorldTargetInfo
        {
            public string Id;
            public string Name;
            public string Type;
            public float Distance;
            public bool Hostile;
            public PlanetTile Tile;
            public WorldObject WorldObject;
        }

        private sealed class ThreatInfo
        {
            public Thing Thing;
            public Pawn Pawn;
            public string Name;
            public string Faction;
            public float Distance;
            public float Health;
            public string Posture;
            public bool InView;
        }

        private static string Threats(Map map)
        {
            var sw = Stopwatch.StartNew();
            var list = new List<ThreatInfo>();
            foreach (Pawn pawn in map.mapPawns.AllPawns)
            {
                if (pawn == null || pawn.Dead || !IsHostile(pawn))
                {
                    continue;
                }
                list.Add(new ThreatInfo
                {
                    Thing = pawn,
                    Pawn = pawn,
                    Name = pawn.LabelShort,
                    Faction = pawn.Faction == null ? "野生动物" : pawn.Faction.Name,
                    Distance = pawn.Position.DistanceTo(map.Center),
                    Health = HealthPercent(pawn),
                    Posture = PostureOf(pawn),
                    InView = Find.CameraDriver.InViewOf(pawn)
                });
            }
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || thing.Destroyed || thing.def == null || thing.def.building == null ||
                    thing.Faction == null || !thing.Faction.HostileTo(Faction.OfPlayer))
                {
                    continue;
                }
                list.Add(new ThreatInfo
                {
                    Thing = thing,
                    Name = thing.LabelCap,
                    Faction = thing.Faction.Name,
                    Distance = thing.Position.DistanceTo(map.Center),
                    Health = thing.HitPoints <= 0 ? 0f : thing.HitPoints * 100f / thing.MaxHitPoints,
                    Posture = "建筑",
                    InView = Find.CameraDriver.InViewOf(thing)
                });
            }
            if (list.Count == 0)
            {
                sw.Stop();
                return "无威胁。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            list = list.OrderBy(t => t.Distance).ToList();
            var sb = new StringBuilder("威胁 " + list.Count + " 个：");
            foreach (ThreatInfo info in list.Take(20))
            {
                sb.Append("\n- [").Append(info.Thing.thingIDNumber).Append("] ").Append(info.Name)
                  .Append("（").Append(info.Faction).Append("）")
                  .Append(" (x=").Append(info.Thing.Position.x).Append(",z=").Append(info.Thing.Position.z).Append(")")
                  .Append(" 血量 ").Append(info.Health.ToString("0", CultureInfo.InvariantCulture)).Append("%")
                  .Append(" 姿态 ").Append(info.Posture)
                  .Append(" 视野内 ").Append(info.InView ? "是" : "否");
            }
            if (list.Count > 20)
            {
                sb.Append("\n另有 ").Append(list.Count - 20).Append(" 个");
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string BattleState(Map map)
        {
            var sw = Stopwatch.StartNew();
            var enemies = map.mapPawns.AllPawns.Where(p => p != null && !p.Dead && IsHostile(p)).ToList();
            if (enemies.Count == 0)
            {
                sw.Stop();
                return "无战斗。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            var colonists = map.mapPawns.FreeColonistsSpawned;
            bool underAttack = enemies.Any(e =>
            {
                Job job = e.jobs == null ? null : e.jobs.curJob;
                if (job == null)
                {
                    return false;
                }
                Thing a = job.targetA.Thing;
                Thing b = job.targetB.Thing;
                return colonists.Contains(a as Pawn) || colonists.Contains(b as Pawn);
            });
            float nearest = float.MaxValue;
            foreach (Pawn colonist in colonists)
            {
                foreach (Pawn enemy in enemies)
                {
                    nearest = Math.Min(nearest, colonist.Position.DistanceTo(enemy.Position));
                }
            }
            var sb = new StringBuilder();
            sb.Append("战斗：是；敌方 ").Append(enemies.Count).Append(" 人");
            if (nearest < float.MaxValue)
            {
                sb.Append("，最近距离 ").Append(nearest.ToString("0.#", CultureInfo.InvariantCulture)).Append(" 格");
            }
            sb.Append("；我方正在挨打：").Append(underAttack ? "是" : "否").Append("。\n我方：");
            foreach (Pawn colonist in colonists)
            {
                string weapon = colonist.equipment != null && colonist.equipment.Primary != null
                    ? colonist.equipment.Primary.LabelShort : "无";
                string target = CurrentAttackTarget(colonist);
                sb.Append("\n- ").Append(colonist.LabelShort).Append("(id=").Append(colonist.thingIDNumber).Append(")")
                  .Append(" 血量 ").Append(HealthPercent(colonist).ToString("0", CultureInfo.InvariantCulture)).Append("%")
                  .Append(" 征召 ").Append(!colonist.Downed && colonist.drafter != null && colonist.drafter.Drafted ? "是" : "否")
                  .Append(" 倒地 ").Append(colonist.Downed ? "是" : "否")
                  .Append(" 武器 ").Append(weapon)
                  .Append(" 目标 ").Append(target);
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string Attack(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            int attackerId = ReadSingleId(args, "attackerId");
            int targetId = ReadSingleId(args, "targetId");
            Pawn attacker = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == attackerId);
            if (attacker == null)
            {
                throw new UserError("攻击者不在本图殖民者中");
            }
            Thing target = map.mapPawns.AllPawns.FirstOrDefault(p => p.thingIDNumber == targetId);
            if (target == null)
            {
                target = map.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber == targetId);
            }
            if (target == null)
            {
                foreach (Map other in Find.Maps)
                {
                    if (other == map)
                    {
                        continue;
                    }
                    target = other.mapPawns.AllPawns.FirstOrDefault(p => p.thingIDNumber == targetId);
                    if (target == null)
                    {
                        target = other.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber == targetId);
                    }
                    if (target != null)
                    {
                        throw new UserError("目标不在当前地图");
                    }
                }
                foreach (Caravan caravan in Find.WorldObjects.Caravans)
                {
                    if (caravan.PawnsListForReading.Any(p => p.thingIDNumber == targetId))
                    {
                        throw new UserError("目标不在当前地图");
                    }
                }
                throw new UserError("目标已不存在");
            }
            if (target.Destroyed || (target is Pawn deadPawn && deadPawn.Dead))
            {
                throw new UserError("目标已不存在");
            }
            if (target is Pawn ownPawn && ownPawn.IsColonist)
            {
                throw new UserError("目标是己方殖民者");
            }
            if (target is Pawn downedPawn && downedPawn.Downed)
            {
                throw new UserError("目标已倒地");
            }
            if (!IsHostile(target))
            {
                throw new UserError("目标不是敌对目标");
            }
            if (attacker.Dead || attacker.Downed || attacker.InMentalState)
            {
                throw new UserError("攻击者当前不能行动");
            }
            if (attacker.drafter == null || !attacker.drafter.Drafted)
            {
                throw new UserError("攻击者未征召");
            }
            Verb verb = attacker.TryGetAttackVerb(target, false);
            if (verb == null)
            {
                throw new UserError("攻击者没有可用攻击方式");
            }
            Job attack = JobMaker.MakeJob(JobDefOf.AttackStatic, target);
            attack.playerForced = true;
            float distance = attacker.Position.DistanceTo(target.Position);
            if (verb.CanHitTargetFrom(attacker.Position, target))
            {
                attacker.jobs.TryTakeOrderedJob(attack, JobTag.Misc, false);
                sw.Stop();
                return "目标 " + target.LabelCap + "，距离 " + distance.ToString("0.#", CultureInfo.InvariantCulture) +
                    " 格，已下达攻击指令；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            IntVec3 approach = IntVec3.Invalid;
            bool found = false;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Position, verb.EffectiveRange, true))
            {
                if (!cell.InBounds(map) || !cell.Walkable(map) || !verb.CanHitTargetFrom(cell, target) ||
                    !attacker.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                {
                    continue;
                }
                if (!found || cell.DistanceToSquared(attacker.Position) < approach.DistanceToSquared(attacker.Position))
                {
                    approach = cell;
                    found = true;
                }
            }
            if (!found)
            {
                throw new UserError("找不到可攻击目标的接近位置");
            }
            Job go = JobMaker.MakeJob(JobDefOf.Goto, approach);
            go.playerForced = true;
            attacker.jobs.TryTakeOrderedJob(go, JobTag.Misc, false);
            attacker.jobs.jobQueue.EnqueueLast(attack);
            sw.Stop();
            return "目标 " + target.LabelCap + "，距离 " + distance.ToString("0.#", CultureInfo.InvariantCulture) +
                " 格，不在射程内；已下达移动接敌+攻击指令，接敌格 (x=" + approach.x + ",z=" + approach.z +
                ")；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string NeutralTargets(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            int radius = Math.Max(0, args.GetInt("radius", 0));
            string kind = args.GetString("kind");
            string centerId = args.GetString("centerId");
            IntVec3 center = map.Center;
            string centerLabel = "地图中心";
            if (!string.IsNullOrEmpty(centerId))
            {
                Pawn centerPawn = map.mapPawns.AllPawns.FirstOrDefault(p =>
                    p.thingIDNumber.ToString() == centerId ||
                    string.Equals(p.Name.ToStringShort, centerId, StringComparison.OrdinalIgnoreCase));
                if (centerPawn == null)
                {
                    throw new UserError("找不到圆心殖民者：" + centerId);
                }
                center = centerPawn.Position;
                centerLabel = centerPawn.LabelShort + "(id=" + centerPawn.thingIDNumber + ")";
            }
            var list = new List<ThreatInfo>();
            foreach (Pawn pawn in map.mapPawns.AllPawns)
            {
                if (pawn == null || pawn.Dead || pawn.IsColonist || IsHostile(pawn))
                {
                    continue;
                }
                if (pawn.Faction == Faction.OfPlayer)
                {
                    continue;
                }
                if (radius > 0 && pawn.Position.DistanceTo(center) > radius)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(kind))
                {
                    string defName = pawn.def.defName;
                    string label = pawn.def.LabelCap.ToString();
                    if (!string.Equals(defName, kind, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(label, kind, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }
                list.Add(new ThreatInfo
                {
                    Thing = pawn,
                    Pawn = pawn,
                    Name = pawn.LabelShort,
                    Faction = pawn.Faction == null ? "无派系" : pawn.Faction.Name,
                    Distance = pawn.Position.DistanceTo(center),
                    Health = HealthPercent(pawn),
                    Posture = PostureOf(pawn),
                    InView = Find.CameraDriver.InViewOf(pawn)
                });
            }
            if (list.Count == 0)
            {
                sw.Stop();
                return "无中立目标。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            list = list.OrderByDescending(t => t.InView).ThenBy(t => t.Distance).ToList();
            var sb = new StringBuilder("中立目标 " + list.Count + " 个（最多 20，圆心 " + centerLabel + "）：");
            foreach (ThreatInfo info in list.Take(20))
            {
                sb.Append("\n- [").Append(info.Thing.thingIDNumber).Append("] ").Append(info.Name)
                  .Append("（").Append(info.Pawn.def.LabelCap).Append("）")
                  .Append(" 血量 ").Append(info.Health.ToString("0", CultureInfo.InvariantCulture)).Append("%")
                  .Append(" (x=").Append(info.Thing.Position.x).Append(",z=").Append(info.Thing.Position.z).Append(")")
                  .Append(" 敌对：否 视野内：").Append(info.InView ? "是" : "否");
            }
            if (list.Count > 20)
            {
                sb.Append("\n另有 ").Append(list.Count - 20).Append(" 个");
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static bool IsHostile(Thing thing)
        {
            Pawn pawn = thing as Pawn;
            if (pawn != null)
            {
                if (pawn.Faction != null && pawn.Faction.HostileTo(Faction.OfPlayer))
                {
                    return true;
                }
                return pawn.InMentalState && pawn.MentalStateDef != null &&
                    pawn.MentalStateDef.defName.IndexOf("Manhunter", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return thing.Faction != null && thing.Faction.HostileTo(Faction.OfPlayer);
        }

        private static float HealthPercent(Pawn pawn)
        {
            return pawn.health == null || pawn.health.summaryHealth == null
                ? 0f : pawn.health.summaryHealth.SummaryHealthPercent * 100f;
        }

        private static string PostureOf(Pawn pawn)
        {
            if (pawn.Downed)
            {
                return "倒地";
            }
            if (pawn.InMentalState)
            {
                string m = pawn.MentalStateDef == null ? string.Empty : pawn.MentalStateDef.defName;
                if (m.IndexOf("Flee", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "逃窜";
                }
                if (m.IndexOf("Manhunter", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "发狂";
                }
                return "异常";
            }
            Job job = pawn.jobs == null ? null : pawn.jobs.curJob;
            if (job != null)
            {
                if (job.def == JobDefOf.LayDown)
                {
                    return "睡觉";
                }
                if (job.def == JobDefOf.Ingest)
                {
                    return "进食";
                }
                if (job.def == JobDefOf.AttackMelee || job.def == JobDefOf.AttackStatic)
                {
                    return "进攻";
                }
            }
            return "游荡";
        }

        private static string CurrentAttackTarget(Pawn pawn)
        {
            Job job = pawn.jobs == null ? null : pawn.jobs.curJob;
            if (job == null)
            {
                return "无";
            }
            Thing target = job.targetA.Thing ?? job.targetB.Thing;
            if (target == null)
            {
                return "无";
            }
            return target.LabelCap;
        }

        private static int ReadSingleId(JsonObject args, string key)
        {
            object value;
            if (!args.TryGetValue(key, out value) || value == null)
            {
                throw new UserError("缺少 " + key);
            }
            if (value is long)
            {
                return checked((int)(long)value);
            }
            if (value is double)
            {
                return (int)(double)value;
            }
            int id;
            if (!int.TryParse(value as string, out id))
            {
                throw new UserError(key + " 必须是数字 id");
            }
            return id;
        }

        private static string FoodInventory(Map map)
        {
            var sw = Stopwatch.StartNew();
            var groups = new Dictionary<ThingDef, FoodGroup>();
            var corpses = new Dictionary<ThingDef, FoodGroup>();
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || !thing.Spawned || thing.Destroyed || thing.def == null ||
                    !thing.def.IsNutritionGivingIngestible || thing.def.category != ThingCategory.Item)
                {
                    continue;
                }
                if (thing.def.IsCorpse)
                {
                    FoodGroup corpse;
                    if (!corpses.TryGetValue(thing.def, out corpse))
                    {
                        corpse = new FoodGroup { Def = thing.def };
                        corpses[thing.def] = corpse;
                    }
                    corpse.Count += thing.stackCount;
                    corpse.Nutrition += thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount;
                    corpse.Mass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
                    continue;
                }
                var rot = thing.TryGetComp<CompRottable>();
                if (rot != null && rot.Stage != RotStage.Fresh)
                {
                    continue;
                }
                float per = thing.GetStatValue(StatDefOf.Nutrition);
                if (per <= 0.01f)
                {
                    continue;
                }
                FoodGroup group;
                if (!groups.TryGetValue(thing.def, out group))
                {
                    group = new FoodGroup { Def = thing.def };
                    groups[thing.def] = group;
                }
                group.Count += thing.stackCount;
                group.Nutrition += per * thing.stackCount;
                group.Mass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
            }
            sw.Stop();
            var sb = new StringBuilder("可食库存：");
            if (groups.Count == 0)
            {
                sb.Append("无。");
            }
            else
            {
                foreach (FoodGroup group in groups.Values.OrderByDescending(g => g.Nutrition))
                {
                    sb.Append("\n- ").Append(group.Def.LabelCap).Append(" ×").Append(group.Count)
                      .Append(" 总营养 ").Append(group.Nutrition.ToString("0.#", CultureInfo.InvariantCulture))
                      .Append(" 总重 ").Append(group.Mass.ToString("0.#", CultureInfo.InvariantCulture)).Append("kg");
                }
            }
            sb.Append("\n尸体（未计入可食库存）：");
            if (corpses.Count == 0)
            {
                sb.Append("无");
            }
            else
            {
                foreach (FoodGroup group in corpses.Values.OrderByDescending(g => g.Nutrition))
                {
                    sb.Append("\n- ").Append(group.Def.LabelCap).Append(" ×").Append(group.Count)
                      .Append(" 总营养 ").Append(group.Nutrition.ToString("0.#", CultureInfo.InvariantCulture))
                      .Append(" 总重 ").Append(group.Mass.ToString("0.#", CultureInfo.InvariantCulture)).Append("kg");
                }
            }
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private sealed class FoodGroup
        {
            public ThingDef Def;
            public int Count;
            public float Nutrition;
            public float Mass;
        }

        private sealed class InventoryGroup
        {
            public ThingDef Def;
            public int Count;
            public float Mass;
        }

        private static Caravan FindPlayerCaravan(JsonObject args)
        {
            string key = args.GetString("caravanId");
            var caravans = Find.WorldObjects.Caravans.Where(c => c.IsPlayerControlled).ToList();
            if (caravans.Count == 0)
            {
                return null;
            }
            if (string.IsNullOrEmpty(key))
            {
                return caravans[0];
            }
            int id;
            key = key.Replace("caravan:", string.Empty);
            if (int.TryParse(key, out id))
            {
                return caravans.FirstOrDefault(c => c.ID == id);
            }
            return caravans.FirstOrDefault(c => string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase));
        }

        private static ITrader FindCaravanTrader(Caravan caravan)
        {
            Settlement settlement = Find.WorldObjects.SettlementAt(caravan.Tile);
            if (settlement != null && settlement.TraderKind != null)
            {
                return settlement;
            }
            Caravan other = Find.WorldObjects.Caravans.FirstOrDefault(c =>
                c != caravan && c.Tile == caravan.Tile && c.TraderKind != null);
            return other;
        }

        private static string CaravanTradeList(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            Caravan caravan = FindPlayerCaravan(args);
            if (caravan == null)
            {
                throw new UserError("当前没有可交易对象");
            }
            ITrader trader = FindCaravanTrader(caravan);
            if (trader == null || !trader.CanTradeNow)
            {
                throw new UserError("当前没有可交易对象");
            }
            Pawn negotiator = caravan.PawnsListForReading.FirstOrDefault(p => p.IsColonist);
            if (negotiator == null)
            {
                throw new UserError("远征队没有可谈判的殖民者");
            }
            TradeSession.SetupWith(trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                var rows = deal.AllTradeables.Where(t => t.ThingDef != null).ToList();
                var sb = new StringBuilder("远征队「").Append(caravan.Name).Append("」交易对象：")
                  .Append(trader.TraderName).Append("；条目 ").Append(deal.AllTradeables.Count).Append("：");
                foreach (Tradeable t in rows)
                {
                    int traderCount = t.CountHeldBy(Transactor.Trader);
                    int colonyCount = t.CountHeldBy(Transactor.Colony);
                    float buy = t.GetPriceFor(TradeAction.PlayerBuys);
                    float sell = t.GetPriceFor(TradeAction.PlayerSells);
                    sb.Append("\n- ").Append(t.LabelCap)
                      .Append(" 买价 ").Append(buy.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 卖价 ").Append(sell.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 对方 ").Append(traderCount)
                      .Append(" 我方 ").Append(colonyCount)
                      .Append(" 可成交 买:").Append(t.TraderWillTrade && traderCount > 0 ? "是" : "否")
                      .Append(" 卖:").Append(t.TraderWillTrade && colonyCount > 0 ? "是" : "否");
                }
                sw.Stop();
                sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
                return sb.ToString();
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }
        }

        private static int CountInCaravan(Caravan caravan, ThingDef def)
        {
            int count = 0;
            foreach (Thing thing in caravan.AllThings)
            {
                if (thing != null && thing.def == def)
                {
                    count += thing.stackCount;
                }
            }
            return count;
        }

        private static int RemoveFromCaravan(Caravan caravan, ThingDef def, int count)
        {
            int removed = 0;
            foreach (Thing thing in caravan.AllThings.Where(t => t != null && t.def == def).ToList())
            {
                if (removed >= count)
                {
                    break;
                }
                int take = Math.Min(count - removed, thing.stackCount);
                for (int i = 0; i < take; i++)
                {
                    Thing one = thing.stackCount <= 1 ? thing : thing.SplitOff(1);
                    ThingOwner owner = one.holdingOwner;
                    if (owner != null)
                    {
                        owner.Remove(one);
                    }
                    else if (one.Spawned)
                    {
                        one.DeSpawn();
                    }
                }
                removed += take;
            }
            return removed;
        }

        private static int AddToCaravan(Caravan caravan, ThingDef def, ThingDef stuff, int count)
        {
            Thing thing = ThingMaker.MakeThing(def, stuff);
            thing.stackCount = count;
            caravan.AddPawnOrItem(thing, true);
            return count;
        }

        private static string CaravanTradeExecute(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            Caravan caravan = FindPlayerCaravan(args);
            if (caravan == null)
            {
                throw new UserError("当前没有可交易对象");
            }
            ITrader trader = FindCaravanTrader(caravan);
            if (trader == null || !trader.CanTradeNow)
            {
                throw new UserError("当前没有可交易对象");
            }
            string side = args.GetString("side");
            if (side != "buy" && side != "sell")
            {
                throw new UserError("side 只支持 buy/sell");
            }
            string item = args.GetString("item");
            int count = Math.Max(1, args.GetInt("count", 0));
            Pawn negotiator = caravan.PawnsListForReading.FirstOrDefault(p => p.IsColonist);
            if (negotiator == null)
            {
                throw new UserError("远征队没有可谈判的殖民者");
            }
            TradeAction action = side == "buy" ? TradeAction.PlayerBuys : TradeAction.PlayerSells;
            Tradeable tradeable;
            float unitPrice;
            TradeSession.SetupWith(trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                tradeable = ResolveCaravanTradeable(deal, item, action);
                if (tradeable == null)
                {
                    string seen = string.Join("、", deal.AllTradeables
                        .Where(t => t.ThingDef != null)
                        .Select(t => t.ThingDef.defName + "/" + t.LabelCap)
                        .Distinct()
                        .Take(10)
                        .ToArray());
                    throw new UserError("物品不在本次交易清单里；候选：" + seen);
                }
                if (!tradeable.TraderWillTrade)
                {
                    throw new UserError("对方不收或不卖");
                }
                unitPrice = tradeable.GetPriceFor(action);
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }
            ThingDef def = tradeable.ThingDef;
            int total = (int)Math.Round(unitPrice * count);
            int silverBefore = CountInCaravan(caravan, ThingDefOf.Silver);
            int itemBefore = CountInCaravan(caravan, def);
            if (action == TradeAction.PlayerBuys)
            {
                if (silverBefore < total)
                {
                    throw new UserError("钱不够");
                }
                if (RemoveFromCaravan(caravan, ThingDefOf.Silver, total) != total)
                {
                    throw new UserError("扣银失败");
                }
                AddToCaravan(caravan, def, tradeable.StuffDef, count);
                int itemAfter = CountInCaravan(caravan, def);
                int silverAfter = CountInCaravan(caravan, ThingDefOf.Silver);
                if (itemAfter != itemBefore + count || silverAfter != silverBefore - total)
                {
                    throw new UserError("成交后对账不符");
                }
                sw.Stop();
                return "成交（nativeTrade: false）：买 " + tradeable.LabelCap + " ×" + count +
                    "，单价 " + unitPrice.ToString("0.##", CultureInfo.InvariantCulture) +
                    "，应付 " + total + " 白银；物品 " + itemBefore + "→" + itemAfter +
                    "，白银 " + silverBefore + "→" + silverAfter + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            if (itemBefore < count)
            {
                throw new UserError("库存不足");
            }
            int removed = RemoveFromCaravan(caravan, def, count);
            if (removed != count)
            {
                if (removed > 0)
                {
                    AddToCaravan(caravan, def, tradeable.StuffDef, removed);
                }
                throw new UserError("库存不足");
            }
            AddToCaravan(caravan, ThingDefOf.Silver, null, total);
            int finalItem = CountInCaravan(caravan, def);
            int finalSilver = CountInCaravan(caravan, ThingDefOf.Silver);
            if (finalItem != itemBefore - count || finalSilver != silverBefore + total)
            {
                throw new UserError("成交后对账不符");
            }
            sw.Stop();
            return "成交（nativeTrade: false）：卖 " + tradeable.LabelCap + " ×" + count +
                "，单价 " + unitPrice.ToString("0.##", CultureInfo.InvariantCulture) +
                "，应收 " + total + " 白银；物品 " + itemBefore + "→" + finalItem +
                "，白银 " + silverBefore + "→" + finalSilver + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string CaravanInventory(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("id");
            if (string.IsNullOrEmpty(key))
            {
                key = args.GetString("caravan");
            }
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("需要 caravan id 或名字");
            }
            key = key.Replace("caravan:", string.Empty);
            int id;
            Caravan caravan;
            if (int.TryParse(key, out id))
            {
                caravan = Find.WorldObjects.Caravans.FirstOrDefault(c => c.ID == id && c.IsPlayerControlled);
            }
            else
            {
                caravan = Find.WorldObjects.Caravans.FirstOrDefault(c =>
                    c.IsPlayerControlled && string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase));
            }
            if (caravan == null)
            {
                throw new UserError("找不到远征队：" + key);
            }

            var groups = new Dictionary<ThingDef, InventoryGroup>();
            foreach (Thing thing in caravan.AllThings)
            {
                if (thing == null || thing.def == null || thing.def.category != ThingCategory.Item)
                {
                    continue;
                }
                InventoryGroup group;
                if (!groups.TryGetValue(thing.def, out group))
                {
                    group = new InventoryGroup { Def = thing.def };
                    groups[thing.def] = group;
                }
                group.Count += thing.stackCount;
                group.Mass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
            }
            sw.Stop();
            float itemMass = groups.Values.Sum(g => g.Mass);
            var sb = new StringBuilder();
            sb.Append("远征队 #").Append(caravan.ID).Append("「").Append(caravan.Name).Append("」")
              .Append(" 成员 ").Append(caravan.PawnsListForReading.Count)
              .Append(" 物品合计 ").Append(itemMass.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg")
              .Append("，载重显示 ").Append(caravan.MassUsage.ToString("0.##", CultureInfo.InvariantCulture))
              .Append("/").Append(caravan.MassCapacity.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg")
              .Append("（差额 ").Append((caravan.MassUsage - itemMass).ToString("0.##", CultureInfo.InvariantCulture)).Append("kg）");
            if (groups.Count == 0)
            {
                sb.Append("\n队内物品：无");
            }
            else
            {
                foreach (InventoryGroup group in groups.Values.OrderByDescending(g => g.Count))
                {
                    sb.Append("\n- ").Append(group.Def.LabelCap).Append(" ×").Append(group.Count)
                      .Append(" 总重 ").Append(group.Mass.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg");
                }
            }
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string ItemSearch(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string name = args.GetString("defName");
            if (string.IsNullOrEmpty(name))
            {
                name = args.GetString("name");
            }
            if (string.IsNullOrEmpty(name))
            {
                throw new UserError("需要 defName 或 name");
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            if (def == null)
            {
                def = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d =>
                    string.Equals(d.label, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(d.LabelCap.ToString(), name, StringComparison.OrdinalIgnoreCase));
            }
            if (def == null)
            {
                throw new UserError("找不到物品：" + name);
            }

            int mapCount = 0;
            float mapMass = 0f;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing != null && thing.Spawned && !thing.Destroyed && thing.def == def)
                {
                    mapCount += thing.stackCount;
                    mapMass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
                }
            }
            var sb = new StringBuilder();
            sb.Append(def.LabelCap).Append("（").Append(def.defName).Append("）：地图 ×")
              .Append(mapCount).Append(" ").Append(mapMass.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg");
            int total = mapCount;
            float totalMass = mapMass;
            foreach (Caravan caravan in Find.WorldObjects.Caravans.Where(c => c.IsPlayerControlled))
            {
                int count = 0;
                float mass = 0f;
                foreach (Thing thing in caravan.AllThings)
                {
                    if (thing != null && thing.def == def)
                    {
                        count += thing.stackCount;
                        mass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
                    }
                }
                if (count > 0)
                {
                    sb.Append("\n队伍 #").Append(caravan.ID).Append("「").Append(caravan.Name).Append("」×")
                      .Append(count).Append(" ").Append(mass.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg");
                }
                total += count;
                totalMass += mass;
            }
            sb.Append("\n合计 ").Append(total).Append(" ").Append(totalMass.ToString("0.##", CultureInfo.InvariantCulture)).Append("kg。");
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string CaravanList(Map map)
        {
            var sw = Stopwatch.StartNew();
            var caravans = Find.WorldObjects.Caravans
                .Where(c => c != null && c.IsPlayerControlled)
                .ToList();
            if (caravans.Count == 0)
            {
                sw.Stop();
                return "本图暂无远征队。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            var sb = new StringBuilder("远征队 " + caravans.Count + " 支：");
            foreach (Caravan caravan in caravans)
            {
                int members = caravan.PawnsListForReading.Count(p => p != null && p.IsColonist);
                int pack = caravan.PawnsListForReading.Count(p => p != null && p.RaceProps.Animal && p.RaceProps.packAnimal);
                string destination = "无";
                float distance = 0f;
                float days = 0f;
                if (caravan.pather != null && caravan.pather.Destination.Valid)
                {
                    destination = TileLabel(caravan.pather.Destination);
                    distance = Find.WorldGrid.ApproxDistanceInTiles(caravan.Tile, caravan.pather.Destination);
                    int ticksPerMove = Math.Max(1, caravan.TicksPerMove);
                    days = distance * ticksPerMove / 60000f;
                }
                sb.Append("\n- [caravan:").Append(caravan.ID).Append("] ").Append(caravan.Name)
                  .Append(" 成员 ").Append(members).Append(" 驮兽 ").Append(pack)
                  .Append(" 载重 ").Append(caravan.MassUsage.ToString("0.#", CultureInfo.InvariantCulture))
                  .Append("/").Append(caravan.MassCapacity.ToString("0.#", CultureInfo.InvariantCulture))
                  .Append(" 位置 ").Append(TileLabel(caravan.Tile))
                  .Append(" 目的地 ").Append(destination)
                  .Append(" 剩余 ").Append(distance.ToString("0.#", CultureInfo.InvariantCulture)).Append(" 格")
                  .Append(" 预计 ").Append(days.ToString("0.0", CultureInfo.InvariantCulture)).Append(" 天");
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string WorldTargets(Map map)
        {
            var sw = Stopwatch.StartNew();
            List<WorldTargetInfo> targets = CollectWorldTargets(map);
            if (targets.Count == 0)
            {
                sw.Stop();
                return "世界图上暂无可派远征地点。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            var sb = new StringBuilder("可派远征地点 " + targets.Count + " 个：");
            foreach (WorldTargetInfo target in targets.Take(30))
            {
                sb.Append("\n- [").Append(target.Id).Append("] ").Append(target.Name)
                  .Append("（").Append(target.Type).Append("） 派系 ")
                  .Append(target.Hostile ? "敌对" : "非敌对")
                  .Append(" 距离 ").Append(target.Distance.ToString("0.#", CultureInfo.InvariantCulture)).Append(" 格");
            }
            if (targets.Count > 30)
            {
                sb.Append("\n- 另有 ").Append(targets.Count - 30).Append(" 个未列");
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string CaravanEstimate(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string targetId = args.GetString("target");
            if (string.IsNullOrEmpty(targetId))
            {
                targetId = args.GetString("id");
            }
            if (string.IsNullOrEmpty(targetId))
            {
                throw new UserError("需要 target 或 id");
            }
            int people = Math.Max(1, Math.Min(20, args.GetInt("people", 3)));
            WorldTargetInfo target = CollectWorldTargets(map)
                .FirstOrDefault(t => string.Equals(t.Id, targetId, StringComparison.OrdinalIgnoreCase));
            if (target == null)
            {
                throw new UserError("找不到世界目标：" + targetId);
            }
            float distance = Math.Max(0f, target.Distance);
            float speed = 1.5f;
            float oneWayDays = distance / speed;
            float roundTripDays = oneWayDays * 2f;
            float nutrition = roundTripDays * people * 1.6f;
            int meals = (int)Math.Ceiling(nutrition / 0.9f);
            int medicine = (int)Math.Ceiling(people * roundTripDays / 10f);
            float supplyMass = meals * 0.5f + medicine * 0.5f;
            var colonists = map.mapPawns.FreeColonistsSpawned;
            float capacityPerPerson = 35f;
            if (colonists.Count > 0)
            {
                try
                {
                    capacityPerPerson = MassUtility.Capacity(colonists[0], null);
                }
                catch
                {
                }
            }
            float capacity = capacityPerPerson * people;
            bool enough = supplyMass <= capacity;
            sw.Stop();
            return "目标 [" + target.Id + "] " + target.Name + "（" + target.Type + "）：单程 " +
                distance.ToString("0.#", CultureInfo.InvariantCulture) + " 格，往返约 " +
                roundTripDays.ToString("0.0", CultureInfo.InvariantCulture) + " 天（按 " +
                speed.ToString("0.#", CultureInfo.InvariantCulture) + " 格/天估算）。" +
                people + " 人：食物约 " + nutrition.ToString("0", CultureInfo.InvariantCulture) +
                " 营养（" + meals + " 份简单食物），医药约 " + medicine + "。" +
                "补给约 " + supplyMass.ToString("0.#", CultureInfo.InvariantCulture) + " kg，" +
                "队伍估算容量 " + capacity.ToString("0.#", CultureInfo.InvariantCulture) + " kg，" +
                (enough ? "够。" : "不够，缺 " + (supplyMass - capacity).ToString("0.#", CultureInfo.InvariantCulture) + " kg。") +
                "仅计算，未派远征、未改库存；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private sealed class TakenItem
        {
            public ThingDef Def;
            public int Requested;
            public int Before;
            public int After;
        }

        private sealed class CaravanItem
        {
            public ThingDef Def;
            public int Count;
            public int Before;
            public int After;
        }

        private sealed class FoodTake
        {
            public ThingDef Def;
            public int Count;
            public float Nutrition;
            public float Mass;
            public int Before;
            public int After;
        }

        private static string CaravanSend(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string targetId = args.GetString("target");
            if (string.IsNullOrEmpty(targetId))
            {
                throw new UserError("缺少 target");
            }
            List<int> memberIds = ReadIdList(args, "members");
            if (memberIds.Count == 0)
            {
                throw new UserError("members 不能为空，必须显式给成员 id");
            }
            int foodNutrition = Math.Max(0, args.GetInt("food", 0));
            int medicine = Math.Max(0, args.GetInt("medicine", 0));
            int silver = Math.Max(0, args.GetInt("silver", 0));
            List<CaravanItem> extraItems = ReadCaravanItems(args);
            bool dryRun = args.GetBool("dryRun", false);

            WorldTargetInfo target = CollectWorldTargets(map)
                .FirstOrDefault(t => string.Equals(t.Id, targetId, StringComparison.OrdinalIgnoreCase));
            if (target == null)
            {
                throw new UserError("目标不在 world_targets：" + targetId);
            }
            if (target.WorldObject == null || target.WorldObject.Faction == Faction.OfPlayer)
            {
                throw new UserError("不能把自己的殖民地作为远征目标");
            }

            var pawns = new List<Pawn>();
            foreach (int id in memberIds)
            {
                Pawn pawn = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == id);
                if (pawn == null)
                {
                    throw new UserError("成员 id=" + id + " 不在本图殖民者中");
                }
                if (pawns.Contains(pawn))
                {
                    throw new UserError("成员 id=" + id + " 重复");
                }
                if (pawn.Dead || pawn.Downed || pawn.InMentalState || !pawn.health.capacities.CanBeAwake ||
                    !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness) ||
                    !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                {
                    throw new UserError("成员 " + pawn.Name.ToStringShort + "(id=" + id + ") 不是清醒可走路状态");
                }
                pawns.Add(pawn);
            }

            float distance = Math.Max(0f, target.Distance);
            float oneWayDays = EstimateCaravanDays(map, target);
            float roundTripDays = oneWayDays * 2f * 1.5f;
            float requiredNutrition = (float)Math.Ceiling(roundTripDays * pawns.Count * 1.6f);
            int requiredMedicine = (int)Math.Ceiling(pawns.Count * roundTripDays / 10f);
            float availableNutrition = EdibleNutrition(map);
            if (foodNutrition < requiredNutrition)
            {
                throw new UserError("食物营养不足：需要 " + requiredNutrition.ToString("0", CultureInfo.InvariantCulture) +
                    "，给了 " + foodNutrition + "；地图可食 " +
                    availableNutrition.ToString("0.#", CultureInfo.InvariantCulture));
            }
            if (medicine < requiredMedicine)
            {
                throw new UserError("医药不足：需要 " + requiredMedicine + "，给了 " + medicine);
            }

            ThingDef medDef = DefDatabase<ThingDef>.GetNamedSilentFail("MedicineIndustrial");
            if (medDef == null)
            {
                throw new UserError("找不到 MedicineIndustrial");
            }
            int medBefore = CountStock(map, medDef);
            if (medBefore < medicine)
            {
                throw new UserError("地图库存医药不足：需要 " + medicine + "，库存 " + medBefore);
            }
            int silverBefore = CountStock(map, ThingDefOf.Silver);
            if (silverBefore < silver)
            {
                throw new UserError("地图库存白银不足：需要 " + silver + "，库存 " + silverBefore);
            }
            foreach (CaravanItem item in extraItems)
            {
                item.Before = CountStock(map, item.Def);
                if (item.Before < item.Count)
                {
                    throw new UserError("地图库存不足：" + item.Def.LabelCap + " 需要 " +
                        item.Count + "，库存 " + item.Before);
                }
            }

            List<FoodTake> foodPlan = PlanFood(map, foodNutrition);
            float foodMass = foodPlan.Sum(p => p.Mass);
            float capacity = 0f;
            foreach (Pawn pawn in pawns)
            {
                try
                {
                    capacity += MassUtility.Capacity(pawn, null);
                }
                catch
                {
                    capacity += 35f;
                }
            }
            float supplyMass = foodMass + medicine * 0.5f;
            foreach (CaravanItem item in extraItems)
            {
                supplyMass += item.Def.GetStatValueAbstract(StatDefOf.Mass) * item.Count;
            }
            if (supplyMass > capacity)
            {
                throw new UserError("负重不足：补给 " + supplyMass.ToString("0.#", CultureInfo.InvariantCulture) +
                    "kg，队伍容量 " + capacity.ToString("0.#", CultureInfo.InvariantCulture) + "kg");
            }

            string memberText = string.Join("、", pawns.Select(p => p.Name.ToStringShort + "(id=" + p.thingIDNumber + ")").ToArray());
            string plan = "目标 [" + target.Id + "] " + target.Name + "（" + target.Type + "）；成员 " +
                memberText + "；食物 " + foodNutrition + " 营养（需求 " + requiredNutrition.ToString("0", CultureInfo.InvariantCulture) +
                "）；医药 " + medicine + "（需求 " + requiredMedicine + "）；白银 " + silver +
                (extraItems.Count == 0 ? "" : "；随身物品 " + string.Join("、", extraItems.Select(i => i.Def.LabelCap + "×" + i.Count).ToArray())) +
                "；补给约 " +
                supplyMass.ToString("0.#", CultureInfo.InvariantCulture) + "kg / 容量 " +
                capacity.ToString("0.#", CultureInfo.InvariantCulture) + "kg；到达估算 " +
                oneWayDays.ToString("0.00", CultureInfo.InvariantCulture) + " 天，往返含安全余量×1.5 按 " +
                roundTripDays.ToString("0.00", CultureInfo.InvariantCulture) + " 天；地图可食 " +
                availableNutrition.ToString("0.#", CultureInfo.InvariantCulture) + " 营养（" +
                (availableNutrition >= requiredNutrition ? "够" : "缺 " +
                (requiredNutrition - availableNutrition).ToString("0.#", CultureInfo.InvariantCulture)) + "）。";
            string foodLines = string.Join("；", foodPlan.Select(p =>
                p.Def.LabelCap + " ×" + p.Count + "（" + p.Nutrition.ToString("0.#", CultureInfo.InvariantCulture) +
                " 营养，库存 " + p.Before + "）").ToArray());

            if (dryRun)
            {
                sw.Stop();
                return "DRY RUN 校验通过，未改状态：" + plan + " 食物计划：" + foodLines +
                    "；医药库存 " + medBefore + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }

            var originalPositions = new Dictionary<Pawn, IntVec3>();
            foreach (Pawn pawn in pawns)
            {
                originalPositions[pawn] = pawn.Position;
            }
            Caravan caravan = CaravanMaker.MakeCaravan(pawns, Faction.OfPlayer, map.Tile, true);
            foreach (Pawn pawn in pawns)
            {
                if (!caravan.ContainsPawn(pawn))
                {
                    caravan.AddPawn(pawn, true);
                }
            }
            if (caravan.PawnsListForReading.Count != pawns.Count)
            {
                RollbackCaravan(map, caravan, pawns, originalPositions);
                throw new UserError("远征队成员数校验失败，已撤销创建");
            }
            TakePlannedFood(map, caravan, foodPlan);
            var takenItems = new List<TakenItem>();
            TakeFoodOrMedicine(map, caravan, medDef, medicine, medBefore, takenItems);
            if (silver > 0)
            {
                TakeFoodOrMedicine(map, caravan, ThingDefOf.Silver, silver, silverBefore, takenItems);
            }
            foreach (CaravanItem item in extraItems)
            {
                TakeFoodOrMedicine(map, caravan, item.Def, item.Count, item.Before, takenItems);
                item.After = CountStock(map, item.Def);
            }
            string conservationFailure = CheckConservation(map, caravan, foodPlan, medDef, medicine, medBefore);
            if (conservationFailure != null)
            {
                RollbackCaravan(map, caravan, pawns, originalPositions);
                throw new UserError(conservationFailure);
            }
            foreach (CaravanItem item in extraItems)
            {
                if (item.Before != item.After + CountCaravan(caravan, item.Def))
                {
                    RollbackCaravan(map, caravan, pawns, originalPositions);
                    throw new UserError("守恒失败，缺 " + (item.Before - item.After - CountCaravan(caravan, item.Def)) + " 份 " + item.Def.LabelCap);
                }
            }
            if (silver > 0 && silverBefore != CountStock(map, ThingDefOf.Silver) + CountCaravan(caravan, ThingDefOf.Silver))
            {
                RollbackCaravan(map, caravan, pawns, originalPositions);
                throw new UserError("守恒失败，缺 " + (silverBefore - CountStock(map, ThingDefOf.Silver) - CountCaravan(caravan, ThingDefOf.Silver)) + " 份白银");
            }
            if (caravan.PawnsListForReading.Count != pawns.Count)
            {
                RollbackCaravan(map, caravan, pawns, originalPositions);
                throw new UserError("远征队成员数在装货后变化，已撤销创建");
            }

            CaravanArrivalAction action = null;
            if (target.WorldObject is Settlement settlement)
            {
                action = target.Hostile ? (CaravanArrivalAction)new CaravanArrivalAction_AttackSettlement(settlement)
                    : new CaravanArrivalAction_VisitSettlement(settlement);
            }
            else if (target.WorldObject is Site site)
            {
                action = new CaravanArrivalAction_VisitSite(site);
            }
            else if (target.WorldObject is MapParent parent)
            {
                action = new CaravanArrivalAction_Enter(parent);
            }
            caravan.pather.StartPath(target.Tile, action, false, true);
            int remaining = map.mapPawns.FreeColonistsSpawned.Count;
            sw.Stop();
            var sb = new StringBuilder();
            sb.Append("已派出远征队「").Append(caravan.Name).Append("」：").Append(plan)
              .Append("\n成员：");
            foreach (Pawn pawn in pawns)
            {
                sb.Append("\n- ").Append(pawn.Name.ToStringShort).Append("(id=").Append(pawn.thingIDNumber).Append(") 已离开本图");
            }
            sb.Append("\n物品：");
            foreach (FoodTake item in foodPlan)
            {
                sb.Append("\n- ").Append(item.Def.LabelCap).Append(" ×").Append(item.Count)
                  .Append(" 扣 ").Append(item.Nutrition.ToString("0.#", CultureInfo.InvariantCulture))
                  .Append(" 营养，库存 ").Append(item.Before).Append(" → ").Append(item.After);
            }
            foreach (TakenItem item in takenItems)
            {
                sb.Append("\n- ").Append(item.Def.LabelCap).Append(" ×").Append(item.Requested)
                  .Append(" 库存 ").Append(item.Before).Append(" → ").Append(item.After);
            }
            sb.Append("\n地图剩余殖民者：").Append(remaining).Append(" 人；预计抵达 ")
              .Append((distance * Math.Max(1, caravan.TicksPerMove) / 60000f).ToString("0.0", CultureInfo.InvariantCulture))
              .Append(" 天；耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string CheckConservation(Map map, Caravan caravan, List<FoodTake> foodPlan, ThingDef medDef, int medicine, int medBefore)
        {
            foreach (FoodTake item in foodPlan)
            {
                int actual = CountStock(map, item.Def) + CountCaravan(caravan, item.Def);
                if (actual != item.Before)
                {
                    return "守恒失败，缺 " + Math.Max(0, item.Before - actual) + " 份 " + item.Def.LabelCap;
                }
            }
            int medActual = CountStock(map, medDef) + CountCaravan(caravan, medDef);
            if (medActual != medBefore)
            {
                return "守恒失败，缺 " + Math.Max(0, medBefore - medActual) + " 份 " + medDef.LabelCap;
            }
            return null;
        }

        private static int CountCaravan(Caravan caravan, ThingDef def)
        {
            int count = 0;
            foreach (Thing thing in caravan.AllThings)
            {
                if (thing != null && thing.def == def)
                {
                    count += thing.stackCount;
                }
            }
            return count;
        }

        private static void RollbackCaravan(Map map, Caravan caravan, List<Pawn> pawns, Dictionary<Pawn, IntVec3> positions)
        {
            try
            {
                foreach (Thing thing in caravan.AllThings.Where(t => t != null && t.def.category == ThingCategory.Item).ToList())
                {
                    GenPlace.TryPlaceThing(thing, map.Center, map, ThingPlaceMode.Near, null, null, null, 1);
                }
            }
            catch
            {
            }
            try
            {
                caravan.RemoveAllPawns();
            }
            catch
            {
            }
            try
            {
                Find.WorldObjects.Remove(caravan);
            }
            catch
            {
            }
            foreach (Pawn pawn in pawns)
            {
                try
                {
                    if (!pawn.Spawned || pawn.Map != map)
                    {
                        GenSpawn.Spawn(pawn, positions[pawn], map, Rot4.North, WipeMode.Vanish, false, false);
                    }
                }
                catch
                {
                }
            }
        }

        private static float EstimateCaravanDays(Map map, WorldTargetInfo target)
        {
            try
            {
                int ticks = CaravanArrivalTimeEstimator.EstimatedTicksToArrive(map.Tile, target.Tile, null);
                if (ticks > 0)
                {
                    return ticks / 60000f;
                }
            }
            catch
            {
            }
            return Math.Max(1f, target.Distance / 12f);
        }

        private static float EdibleNutrition(Map map)
        {
            float total = 0f;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || !thing.Spawned || thing.Destroyed || thing.def == null ||
                    !thing.def.IsNutritionGivingIngestible || thing.def.category != ThingCategory.Item ||
                    thing.def.IsCorpse)
                {
                    continue;
                }
                var rot = thing.TryGetComp<CompRottable>();
                if (rot != null && rot.Stage != RotStage.Fresh)
                {
                    continue;
                }
                total += thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount;
            }
            return total;
        }

        private static List<FoodTake> PlanFood(Map map, float requestedNutrition)
        {
            var plan = new List<FoodTake>();
            float remaining = requestedNutrition;
            var candidates = map.listerThings.AllThings
                .Where(t => t != null && t.Spawned && !t.Destroyed && t.def != null &&
                    t.def.IsNutritionGivingIngestible && t.def.category == ThingCategory.Item &&
                    !t.def.IsCorpse)
                .Where(t =>
                {
                    var rot = t.TryGetComp<CompRottable>();
                    return rot == null || rot.Stage == RotStage.Fresh;
                })
                .OrderBy(t => FoodPriority(t.def))
                .ThenBy(t => t.def.defName)
                .ToList();
            foreach (Thing thing in candidates)
            {
                if (remaining <= 0.01f)
                {
                    break;
                }
                float per = thing.GetStatValue(StatDefOf.Nutrition);
                if (per <= 0.01f)
                {
                    continue;
                }
                int take = Math.Min(thing.stackCount, (int)Math.Ceiling(remaining / per));
                if (take <= 0)
                {
                    continue;
                }
                float nutrition = take * per;
                FoodTake line = plan.FirstOrDefault(p => p.Def == thing.def);
                if (line == null)
                {
                    line = new FoodTake
                    {
                        Def = thing.def,
                        Before = CountStock(map, thing.def)
                    };
                    plan.Add(line);
                }
                line.Count += take;
                line.Nutrition += nutrition;
                line.Mass += take * thing.GetStatValue(StatDefOf.Mass);
                remaining -= nutrition;
            }
            if (remaining > 0.01f)
            {
                throw new UserError("地图可用食物营养不足：还缺 " + remaining.ToString("0.#", CultureInfo.InvariantCulture));
            }
            return plan;
        }

        private static void TakePlannedFood(Map map, Caravan caravan, List<FoodTake> plan)
        {
            foreach (FoodTake item in plan)
            {
                int remaining = item.Count;
                foreach (Thing thing in map.listerThings.AllThings.ToList())
                {
                    if (remaining <= 0)
                    {
                        break;
                    }
                    if (thing.def != item.Def || !thing.Spawned || thing.Destroyed)
                    {
                        continue;
                    }
                    int take = Math.Min(remaining, thing.stackCount);
                    for (int i = 0; i < take; i++)
                    {
                        Thing moved = thing.SplitOff(1);
                        caravan.AddPawnOrItem(moved, true);
                    }
                    remaining -= take;
                }
                item.After = CountStock(map, item.Def);
            }
        }

        private static void TakeFoodOrMedicine(Map map, Caravan caravan, ThingDef def, int count, int before, List<TakenItem> taken)
        {
            int remaining = count;
            foreach (Thing thing in map.listerThings.AllThings.ToList())
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (thing.def != def || !thing.Spawned || thing.Destroyed)
                {
                    continue;
                }
                int take = Math.Min(remaining, thing.stackCount);
                for (int i = 0; i < take; i++)
                {
                    Thing moved = thing.SplitOff(1);
                    caravan.AddPawnOrItem(moved, true);
                }
                remaining -= take;
            }
            caravan.RecacheInventory();
            taken.Add(new TakenItem
            {
                Def = def,
                Requested = count,
                Before = before,
                After = CountStock(map, def)
            });
        }

        private static int FoodPriority(ThingDef def)
        {
            switch (def.defName)
            {
                case "MealSimple": return 0;
                case "MealSurvivalPack": return 1;
                case "Pemmican": return 2;
                default: return 3;
            }
        }
        private static List<CaravanItem> ReadCaravanItems(JsonObject args)
        {
            var result = new List<CaravanItem>();
            object value;
            if (!args.TryGetValue("items", out value) || value == null)
            {
                return result;
            }
            var list = value as List<object>;
            if (list == null)
            {
                throw new UserError("items 必须是数组");
            }
            foreach (object raw in list)
            {
                var obj = raw as JsonObject;
                if (obj == null)
                {
                    throw new UserError("items 每项必须是对象");
                }
                string name = obj.GetString("defName");
                if (string.IsNullOrEmpty(name))
                {
                    name = obj.GetString("item");
                }
                int count = obj.GetInt("count", 0);
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (def == null || count <= 0)
                {
                    throw new UserError("items 里有无效物品或数量：" + name);
                }
                result.Add(new CaravanItem { Def = def, Count = count });
            }
            return result;
        }

        private static List<int> ReadIdList(JsonObject args, string key)
        {
            var result = new List<int>();
            object value;
            if (!args.TryGetValue(key, out value) || value == null)
            {
                return result;
            }
            var list = value as List<object>;
            if (list == null)
            {
                throw new UserError(key + " 必须是 id 数组");
            }
            foreach (object item in list)
            {
                int id;
                if (item is long)
                {
                    id = checked((int)(long)item);
                }
                else if (item is double)
                {
                    id = (int)(double)item;
                }
                else if (!int.TryParse(item as string, out id))
                {
                    throw new UserError(key + " 里有非数字 id");
                }
                result.Add(id);
            }
            return result;
        }

        private static List<WorldTargetInfo> CollectWorldTargets(Map map)
        {
            var list = new List<WorldTargetInfo>();
            if (Find.WorldObjects == null)
            {
                return list;
            }
            foreach (Settlement settlement in Find.WorldObjects.Settlements)
            {
                AddWorldTarget(list, map, settlement, "settlement", "定居点");
            }
            foreach (DestroyedSettlement ruin in Find.WorldObjects.DestroyedSettlements)
            {
                AddWorldTarget(list, map, ruin, "ruin", "废墟");
            }
            foreach (Site site in Find.WorldObjects.AllWorldObjects.OfType<Site>())
            {
                AddWorldTarget(list, map, site, "site", "事件点");
            }
            return list.OrderBy(t => t.Distance).ToList();
        }

        private static void AddWorldTarget(List<WorldTargetInfo> list, Map map, WorldObject obj, string prefix, string type)
        {
            if (obj == null || obj.Destroyed || obj.Tile == null || !obj.Tile.Valid || obj.Faction == Faction.OfPlayer)
            {
                return;
            }
            if (list.Any(t => t.Id == prefix + ":" + obj.ID))
            {
                return;
            }
            list.Add(new WorldTargetInfo
            {
                Id = prefix + ":" + obj.ID,
                Name = obj.LabelCap,
                Type = type,
                Distance = Find.WorldGrid.ApproxDistanceInTiles(map.Tile, obj.Tile),
                Hostile = obj.Faction != null && obj.Faction.HostileTo(Faction.OfPlayer),
                Tile = obj.Tile,
                WorldObject = obj
            });
        }

        private static string TileLabel(PlanetTile tile)
        {
            if (tile == null || !tile.Valid)
            {
                return "无";
            }
            WorldObject obj = Find.WorldObjects.AllWorldObjects
                .FirstOrDefault(o => o.Tile == tile && !(o is Caravan));
            return obj != null ? obj.LabelCap : "tile=" + tile.tileId;
        }

        private sealed class TradeTarget
        {
            public string Id;
            public string Name;
            public string Type;
            public bool OnMap;
            public bool Waiting;
            public float Distance;
            public ITrader Trader;
        }

        private sealed class TradeLine
        {
            public string Label;
            public ThingDef Def;
            public int Count;
            public float BasePrice;
            public float Price;
            public bool CanTrade;
            public string Source;
        }

        private static void AddTradeLine(List<TradeLine> lines, Thing thing, string source, bool canTrade)
        {
            string label = thing.LabelNoCount;
            TradeLine line = lines.FirstOrDefault(l => string.Equals(l.Label, label, StringComparison.Ordinal));
            if (line == null)
            {
                line = new TradeLine
                {
                    Label = label,
                    Def = thing.def,
                    BasePrice = thing.MarketValue,
                    Price = thing.MarketValue,
                    CanTrade = canTrade,
                    Source = source
                };
                lines.Add(line);
            }
            line.Count += thing.stackCount;
            line.CanTrade = line.CanTrade && canTrade;
        }

        private static string TradeList(Map map)
        {
            var sw = Stopwatch.StartNew();
            List<TradeTarget> targets = CollectTradeTargets(map);
            if (targets.Count == 0)
            {
                sw.Stop();
                return "本图暂无交易对象。已查：本图来访商队、5 格内路过商队、轨道商船、10 格内定居点。耗时 " +
                    sw.ElapsedMilliseconds + "ms。";
            }
            var sb = new StringBuilder("交易对象 " + targets.Count + " 个：");
            foreach (TradeTarget target in targets)
            {
                sb.Append("\n- [").Append(target.Id).Append("] ").Append(target.Name)
                  .Append("（").Append(target.Type).Append("）")
                  .Append(" 本图：").Append(target.OnMap ? "是" : "否")
                  .Append(" 等待交易：").Append(target.Waiting ? "是" : "否")
                  .Append(" 距离：").Append(target.Distance.ToString("0.#", CultureInfo.InvariantCulture));
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string TradeOffer(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string traderKey = args.GetString("traderId");
            if (!string.IsNullOrEmpty(traderKey))
            {
                return TradeOfferDetailed(map, traderKey, sw);
            }
            string key = args.GetString("id");
            if (string.IsNullOrEmpty(key))
            {
                key = args.GetString("target");
            }
            if (string.IsNullOrEmpty(key))
            {
                key = args.GetString("name");
            }
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("需要 id 或 name");
            }
            List<TradeTarget> targets = CollectTradeTargets(map);
            TradeTarget target = targets.FirstOrDefault(t =>
                string.Equals(t.Id, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
            if (target == null)
            {
                throw new UserError("找不到交易对象：" + key);
            }
            if (target.Trader == null || target.Trader.TraderKind == null)
            {
                throw new UserError("该对象当前不提供交易");
            }

            var sells = new List<TradeLine>();
            var buys = new List<TradeLine>();
            List<string> buyCategories = GetBuyCategories(target.Trader.TraderKind);
            try
            {
                bool open = target.Waiting;
                foreach (Thing thing in target.Trader.Goods ?? Enumerable.Empty<Thing>())
                {
                    if (thing == null || thing.def == null || sells.Count >= 10)
                    {
                        continue;
                    }
                    AddTradeLine(sells, thing, "商队库存", open);
                }
                Pawn negotiator = map.mapPawns.FreeColonists.FirstOrDefault();
                if (negotiator != null)
                {
                    foreach (Thing thing in target.Trader.ColonyThingsWillingToBuy(negotiator) ?? Enumerable.Empty<Thing>())
                    {
                        if (thing == null || thing.def == null || buys.Count >= 10)
                        {
                            continue;
                        }
                        AddTradeLine(buys, thing, "商队收货", open);
                    }
                }
            }
            catch (Exception ex)
            {
                throw new UserError("读取交易清单失败：" + ex.GetType().Name);
            }
            ApplyActualPrices(map, target, sells, buys);

            var sb = new StringBuilder();
            sb.Append("对象 [").Append(target.Id).Append("] ").Append(target.Name)
              .Append("（").Append(target.Type).Append("），等待交易：").Append(target.Waiting ? "是" : "否").Append("。")
              .Append("\n卖 ").Append(sells.Count).Append(" 项：");
            if (sells.Count == 0)
            {
                sb.Append("无");
            }
            else
            {
                foreach (TradeLine line in sells)
                {
                    sb.Append("\n- ").Append(line.Label).Append(" ×").Append(line.Count)
                      .Append(" 基价 ").Append(line.BasePrice.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 实际成交价 ").Append(line.Price.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 白银 可买：").Append(line.CanTrade ? "是" : "否")
                      .Append(" 来源：").Append(line.Source);
                }
            }
            sb.Append("\n收货品类：");
            if (buyCategories.Count == 0)
            {
                sb.Append("未知");
            }
            else
            {
                sb.Append(string.Join("、", buyCategories.ToArray()));
            }
            sb.Append("\n当前殖民者可卖 ").Append(buys.Count).Append(" 项：");
            if (buys.Count == 0)
            {
                sb.Append("无");
            }
            else
            {
                foreach (TradeLine line in buys)
                {
                    sb.Append("\n- ").Append(line.Label).Append(" ×").Append(line.Count)
                      .Append(" 基价 ").Append(line.BasePrice.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 实际成交价 ").Append(line.Price.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append(" 白银 可卖：").Append(line.CanTrade ? "是" : "否")
                      .Append(" 来源：").Append(line.Source);
                }
            }
            sw.Stop();
            sb.Append("\n耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static void ApplyActualPrices(Map map, TradeTarget target, List<TradeLine> sells, List<TradeLine> buys)
        {
            Pawn negotiator = map.mapPawns.FreeColonists.FirstOrDefault();
            if (negotiator == null || target.Trader == null)
            {
                return;
            }
            TradeSession.SetupWith(target.Trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                foreach (TradeLine line in sells)
                {
                    Tradeable tradeable = deal.AllTradeables.FirstOrDefault(t =>
                        t.ThingDef == line.Def && t.TraderWillTrade);
                    if (tradeable != null)
                    {
                        line.Price = tradeable.GetPriceFor(TradeAction.PlayerBuys);
                    }
                }
                foreach (TradeLine line in buys)
                {
                    Tradeable tradeable = deal.AllTradeables.FirstOrDefault(t =>
                        t.ThingDef == line.Def && t.TraderWillTrade);
                    if (tradeable != null)
                    {
                        line.Price = tradeable.GetPriceFor(TradeAction.PlayerSells);
                    }
                }
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }
        }

        private static List<string> GetBuyCategories(TraderKindDef kind)
        {
            var result = new List<string>();
            if (kind == null || kind.stockGenerators == null)
            {
                return result;
            }
            foreach (StockGenerator generator in kind.stockGenerators)
            {
                string type = generator.GetType().Name;
                if (!type.StartsWith("StockGenerator_Buy", StringComparison.Ordinal))
                {
                    continue;
                }
                string desc = null;
                if (type == "StockGenerator_BuyTradeTag")
                {
                    FieldInfo tagField = generator.GetType().GetField("tag");
                    string tag = tagField == null ? null : tagField.GetValue(generator) as string;
                    if (!string.IsNullOrEmpty(tag))
                    {
                        int defs = DefDatabase<ThingDef>.AllDefsListForReading.Count(d =>
                            d.tradeTags != null && d.tradeTags.Contains(tag));
                        desc = tag + "（" + defs + " 类）";
                    }
                }
                else if (type == "StockGenerator_BuySingleDef")
                {
                    FieldInfo defField = generator.GetType().GetField("thingDef");
                    ThingDef def = defField == null ? null : defField.GetValue(generator) as ThingDef;
                    if (def != null)
                    {
                        desc = def.LabelCap.ToString();
                    }
                }
                else if (type == "StockGenerator_BuyExpensiveSimple")
                {
                    desc = "高价简单物品";
                }
                else if (type == "StockGenerator_BuySlaves")
                {
                    desc = "奴隶";
                }
                else
                {
                    desc = type.Replace("StockGenerator_Buy", "");
                }
                if (!string.IsNullOrEmpty(desc) && !result.Contains(desc))
                {
                    result.Add(desc);
                }
            }
            return result;
        }

        private static string TradeOfferDetailed(Map map, string traderKey, Stopwatch sw)
        {
            TradeTarget target = CollectTradeTargets(map).FirstOrDefault(t =>
                string.Equals(t.Id, traderKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.Name, traderKey, StringComparison.OrdinalIgnoreCase));
            if (target == null)
            {
                throw new UserError("找不到交易对象：" + traderKey);
            }
            if (target.Trader == null || !target.Trader.CanTradeNow)
            {
                throw new UserError("交易对象当前不可交易");
            }
            Pawn negotiator = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (negotiator == null)
            {
                throw new UserError("没有可谈判的殖民者");
            }
            TradeSession.SetupWith(target.Trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                var rows = deal.AllTradeables
                    .Where(t => t.ThingDef != null && t.TraderWillTrade && t.CountHeldBy(Transactor.Trader) > 0)
                    .Select(t => new
                    {
                        Tradeable = t,
                        Buy = t.GetPriceFor(TradeAction.PlayerBuys),
                        Sell = t.GetPriceFor(TradeAction.PlayerSells),
                        Stock = t.CountHeldBy(Transactor.Trader)
                    })
                    .OrderBy(r => r.Buy)
                    .ThenBy(r => r.Tradeable.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var sb = new StringBuilder();
                sb.Append("对象 [").Append(target.Id).Append("] ").Append(target.Name)
                  .Append("（").Append(target.Type).Append("），AllTradeables=").Append(deal.AllTradeables.Count)
                  .Append("（其中卖货 ").Append(rows.Count).Append(" 条），买入价升序：");
                if (rows.Count == 0)
                {
                    sb.Append("无");
                }
                else
                {
                    foreach (var row in rows.Take(15))
                    {
                        sb.Append("\n- ").Append(row.Tradeable.LabelCap)
                          .Append(" 买价 ").Append(row.Buy.ToString("0.##", CultureInfo.InvariantCulture))
                          .Append(" 卖价 ").Append(row.Sell.ToString("0.##", CultureInfo.InvariantCulture))
                          .Append(" 库存 ").Append(row.Stock);
                    }
                }
                sw.Stop();
                sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
                return sb.ToString();
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }
        }

        private static string TradeExecuteLedger(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string side = args.GetString("side");
            if (side != "buy" && side != "sell")
            {
                throw new UserError("side 只支持 buy/sell");
            }
            string item = args.GetString("item");
            if (string.IsNullOrEmpty(item))
            {
                throw new UserError("缺少 item");
            }
            int count = Math.Max(0, args.GetInt("count", 0));
            if (count <= 0)
            {
                throw new UserError("count 必须大于 0");
            }
            List<TradeTarget> targets = CollectTradeTargets(map);
            if (targets.Count == 0)
            {
                throw new UserError("没有交易对象");
            }
            string traderKey = args.GetString("traderId");
            TradeTarget target;
            if (!string.IsNullOrEmpty(traderKey))
            {
                target = targets.FirstOrDefault(t =>
                    string.Equals(t.Id, traderKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.Name, traderKey, StringComparison.OrdinalIgnoreCase));
                if (target == null)
                {
                    throw new UserError("找不到交易对象：" + traderKey);
                }
            }
            else if (targets.Count > 1)
            {
                throw new UserError("有多个交易对象，需要 traderId");
            }
            else
            {
                target = targets[0];
            }
            if (target.Trader == null || !target.Trader.CanTradeNow)
            {
                throw new UserError("交易对象当前不可交易");
            }
            Pawn negotiator = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (negotiator == null)
            {
                throw new UserError("没有可谈判的殖民者");
            }

            TradeAction action = side == "buy" ? TradeAction.PlayerBuys : TradeAction.PlayerSells;
            Tradeable tradeable;
            float unitPrice;
            TradeSession.SetupWith(target.Trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                tradeable = deal.AllTradeables.FirstOrDefault(t =>
                    t.ThingDef != null && MatchesItem(t, item) &&
                    t.CountHeldBy(action == TradeAction.PlayerBuys ? Transactor.Trader : Transactor.Colony) > 0);
                if (tradeable == null)
                {
                    if (deal.AllTradeables.Any(t => t.ThingDef != null && MatchesItem(t, item)))
                    {
                        throw new UserError("对方不收或不卖");
                    }
                    throw new UserError("物品不在本次交易清单里");
                }
                if (!tradeable.TraderWillTrade)
                {
                    throw new UserError("对方不收或不卖");
                }
                unitPrice = tradeable.GetPriceFor(action);
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }

            ThingDef def = tradeable.ThingDef;
            int total = (int)Math.Round(unitPrice * count);
            int silverBefore = CountStock(map, ThingDefOf.Silver);
            int itemBefore = CountStock(map, def);
            if (action == TradeAction.PlayerBuys)
            {
                if (silverBefore < total)
                {
                    throw new UserError("钱不够");
                }
                int removedSilver = RemoveFromMap(map, ThingDefOf.Silver, total);
                if (removedSilver != total)
                {
                    throw new UserError("扣银失败");
                }
                int added = AddToMap(map, def, tradeable.StuffDef, count, negotiator.Position);
                int silverAfter = CountStock(map, ThingDefOf.Silver);
                int itemAfter = CountStock(map, def);
                if (added != count || silverAfter != silverBefore - total || itemAfter != itemBefore + count)
                {
                    RollbackItems(map, def, added, ThingDefOf.Silver, removedSilver, negotiator.Position);
                    throw new UserError("成交后对账不符");
                }
                sw.Stop();
                return "成交（nativeTrade: false）：买 " + tradeable.LabelCap + " ×" + count +
                    "，单价 " + unitPrice.ToString("0.##", CultureInfo.InvariantCulture) +
                    "，应付 " + total + " 白银；白银 " + silverBefore + "→" + silverAfter +
                    "，物品 " + itemBefore + "→" + itemAfter +
                    "；地图实际剩余 " + CountStock(map, def) + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            else
            {
                if (itemBefore < count)
                {
                    throw new UserError("数量不足");
                }
                int removed = RemoveFromMap(map, def, count);
                if (removed != count)
                {
                    throw new UserError("扣物品失败");
                }
                int addedSilver = AddToMap(map, ThingDefOf.Silver, null, total, negotiator.Position);
                int silverAfter = CountStock(map, ThingDefOf.Silver);
                int itemAfter = CountStock(map, def);
                if (addedSilver != total || silverAfter != silverBefore + total || itemAfter != itemBefore - count)
                {
                    RollbackItems(map, ThingDefOf.Silver, addedSilver, def, removed, negotiator.Position);
                    throw new UserError("成交后对账不符");
                }
                sw.Stop();
                return "成交（nativeTrade: false）：卖 " + tradeable.LabelCap + " ×" + count +
                    "，单价 " + unitPrice.ToString("0.##", CultureInfo.InvariantCulture) +
                    "，应收 " + total + " 白银；白银 " + silverBefore + "→" + silverAfter +
                    "，物品 " + itemBefore + "→" + itemAfter +
                    "；地图实际剩余 " + CountStock(map, def) + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
        }

        private static int RemoveFromMap(Map map, ThingDef def, int count)
        {
            int removed = 0;
            foreach (Thing thing in map.listerThings.AllThings.ToList())
            {
                if (removed >= count)
                {
                    break;
                }
                if (thing.def != def || !thing.Spawned || thing.Destroyed)
                {
                    continue;
                }
                int take = Math.Min(count - removed, thing.stackCount);
                if (take == thing.stackCount)
                {
                    thing.DeSpawn();
                }
                else
                {
                    Thing split = thing.SplitOff(take);
                    split.DeSpawn();
                }
                removed += take;
            }
            return removed;
        }

        private static int AddToMap(Map map, ThingDef def, ThingDef stuff, int count, IntVec3 near)
        {
            Thing thing = ThingMaker.MakeThing(def, stuff);
            thing.stackCount = count;
            bool placed = GenPlace.TryPlaceThing(thing, near, map, ThingPlaceMode.Near, null, null, null, 1);
            if (!placed)
            {
                placed = GenPlace.TryPlaceThing(thing, map.Center, map, ThingPlaceMode.Near, null, null, null, 1);
            }
            return placed ? count : 0;
        }

        private static void RollbackItems(Map map, ThingDef addedDef, int addedCount, ThingDef removedDef, int removedCount, IntVec3 near)
        {
            if (addedCount > 0)
            {
                RemoveFromMap(map, addedDef, addedCount);
            }
            if (removedCount > 0)
            {
                AddToMap(map, removedDef, null, removedCount, near);
            }
        }

        private static bool SetTradeCount(Tradeable tradeable, TradeAction action, int count, int traderBefore, int colonyBefore)
        {
            int wantTrader = action == TradeAction.PlayerBuys ? traderBefore - count : traderBefore + count;
            int wantColony = action == TradeAction.PlayerBuys ? colonyBefore + count : colonyBefore - count;
            var setters = new List<Action>
            {
                () => tradeable.ForceTo(count),
                () => tradeable.ForceToSource(count),
                () => tradeable.ForceToDestination(count),
                () => tradeable.AdjustTo(count),
                () => tradeable.AdjustBy(count)
            };
            foreach (Action setter in setters)
            {
                try
                {
                    tradeable.ForceTo(0);
                    setter();
                    if (tradeable.CountPostDealFor(Transactor.Trader) == wantTrader &&
                        tradeable.CountPostDealFor(Transactor.Colony) == wantColony)
                    {
                        return true;
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        private static string TradeExecute(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string side = args.GetString("side");
            if (side != "buy" && side != "sell")
            {
                throw new UserError("side 只支持 buy/sell");
            }
            string item = args.GetString("item");
            if (string.IsNullOrEmpty(item))
            {
                throw new UserError("缺少 item");
            }
            int count = Math.Max(0, args.GetInt("count", 0));
            if (count <= 0)
            {
                throw new UserError("count 必须大于 0");
            }
            List<TradeTarget> targets = CollectTradeTargets(map);
            if (targets.Count == 0)
            {
                throw new UserError("没有交易对象");
            }
            string traderKey = args.GetString("traderId");
            TradeTarget target;
            if (!string.IsNullOrEmpty(traderKey))
            {
                target = targets.FirstOrDefault(t =>
                    string.Equals(t.Id, traderKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.Name, traderKey, StringComparison.OrdinalIgnoreCase));
                if (target == null)
                {
                    throw new UserError("找不到交易对象：" + traderKey);
                }
            }
            else if (targets.Count > 1)
            {
                throw new UserError("有多个交易对象，需要 traderId");
            }
            else
            {
                target = targets[0];
            }
            if (target.Trader == null || !target.Trader.CanTradeNow)
            {
                throw new UserError("交易对象当前不可交易");
            }
            Pawn negotiator = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (negotiator == null)
            {
                throw new UserError("没有可谈判的殖民者");
            }

            TradeAction action = side == "buy" ? TradeAction.PlayerBuys : TradeAction.PlayerSells;
            TradeSession.SetupWith(target.Trader, negotiator, false);
            try
            {
                TradeDeal deal = TradeSession.deal;
                Tradeable tradeable = deal.AllTradeables.FirstOrDefault(t =>
                    t.ThingDef != null && MatchesItem(t, item) &&
                    t.CountHeldBy(action == TradeAction.PlayerBuys ? Transactor.Trader : Transactor.Colony) > 0);
                if (tradeable == null)
                {
                    if (deal.AllTradeables.Any(t => t.ThingDef != null && MatchesItem(t, item)))
                    {
                        throw new UserError("对方不收或不卖");
                    }
                    throw new UserError("物品不在本次交易清单里");
                }
                if (!tradeable.TraderWillTrade)
                {
                    throw new UserError("对方不收或不卖");
                }
                int available = tradeable.CountHeldBy(action == TradeAction.PlayerBuys ? Transactor.Trader : Transactor.Colony);
                if (available < count)
                {
                    throw new UserError("数量不足");
                }
                int max = tradeable.GetMaximumToTransfer();
                if (max > 0 && count > max)
                {
                    throw new UserError("数量不足");
                }
                float unitPrice = tradeable.GetPriceFor(action);
                float totalPrice = unitPrice * count;
                int playerSilver = CountStock(map, ThingDefOf.Silver);
                int traderSilver = deal.CurrencyTradeable.CountHeldBy(Transactor.Trader);
                if (action == TradeAction.PlayerBuys && playerSilver < (int)Math.Ceiling(totalPrice))
                {
                    throw new UserError("钱不够");
                }
                if (action == TradeAction.PlayerSells && traderSilver < (int)Math.Ceiling(totalPrice))
                {
                    throw new UserError("钱不够");
                }
                if (target.Trader is Caravan caravanTrader && action == TradeAction.PlayerBuys)
                {
                    Thing sample = tradeable.AnyThing;
                    float addMass = sample == null ? 0f : sample.GetStatValue(StatDefOf.Mass) * count;
                    if (caravanTrader.MassUsage + addMass > caravanTrader.MassCapacity)
                    {
                        throw new UserError("超重");
                    }
                }

                int traderBefore = tradeable.CountHeldBy(Transactor.Trader);
                int colonyBefore = tradeable.CountHeldBy(Transactor.Colony);
                int mapBefore = CountStock(map, tradeable.ThingDef);
                int silverBefore = CountStock(map, ThingDefOf.Silver);
                if (!SetTradeCount(tradeable, action, count, traderBefore, colonyBefore))
                {
                    throw new UserError("无法设置成交方向");
                }
                bool traded;
                bool executed = deal.TryExecute(out traded);
                if (!executed || !traded)
                {
                    throw new UserError("成交失败");
                }
                int traderAfter = tradeable.CountPostDealFor(Transactor.Trader);
                int colonyAfter = tradeable.CountPostDealFor(Transactor.Colony);
                int mapAfter = CountStock(map, tradeable.ThingDef);
                int silverAfter = CountStock(map, ThingDefOf.Silver);
                int expectedMap = action == TradeAction.PlayerBuys ? mapBefore + count : mapBefore - count;
                if (mapAfter != expectedMap)
                {
                    throw new UserError("成交后对账不符：地图 " + mapBefore + "→" + mapAfter + "，期望 " + expectedMap);
                }
                int expectedSilver = action == TradeAction.PlayerBuys
                    ? silverBefore - (int)Math.Ceiling(totalPrice)
                    : silverBefore + (int)Math.Floor(totalPrice);
                if (silverAfter != expectedSilver)
                {
                    throw new UserError("成交后对账不符：白银 " + silverBefore + "→" + silverAfter + "，期望 " + expectedSilver);
                }
                sw.Stop();
                return (action == TradeAction.PlayerBuys ? "成交：买 " : "成交：卖 ") +
                    tradeable.LabelCap + " ×" + count + "，单价 " + unitPrice.ToString("0.##", CultureInfo.InvariantCulture) +
                    "，本次" + (action == TradeAction.PlayerBuys ? "支付 " : "收入 ") +
                    Math.Abs(totalPrice).ToString("0.##", CultureInfo.InvariantCulture) + " 白银；" +
                    "对方库存 " + traderBefore + "→" + traderAfter + "，我方 " + colonyBefore + "→" + colonyAfter +
                    "；地图/背包剩余 " + colonyAfter + "；白银 " + silverBefore + "→" + silverAfter +
                    "；耗时 " + sw.ElapsedMilliseconds + "ms。";
            }
            finally
            {
                if (TradeSession.Active)
                {
                    TradeSession.Close();
                }
            }
        }

        private static Tradeable ResolveCaravanTradeable(TradeDeal deal, string item, TradeAction action)
        {
            if (deal == null || string.IsNullOrEmpty(item))
            {
                return null;
            }
            string key = item.Trim();
            List<Tradeable> all = deal.AllTradeables.Where(t => t.ThingDef != null).ToList();
            IEnumerable<Tradeable> candidates = all.Where(t =>
                string.Equals(t.ThingDef.defName, key, StringComparison.OrdinalIgnoreCase));
            if (!candidates.Any())
            {
                candidates = all.Where(t =>
                    string.Equals(t.LabelCap.ToString(), key, StringComparison.OrdinalIgnoreCase) ||
                    t.LabelCap.ToString().IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            if (!candidates.Any())
            {
                ThingDef direct = DefDatabase<ThingDef>.GetNamedSilentFail(key);
                if (direct != null)
                {
                    candidates = all.Where(t => t.ThingDef == direct);
                }
            }
            return candidates
                .Where(t => t.TraderWillTrade &&
                    t.CountHeldBy(action == TradeAction.PlayerBuys ? Transactor.Trader : Transactor.Colony) > 0)
                .OrderByDescending(t => t.CountHeldBy(action == TradeAction.PlayerBuys ? Transactor.Trader : Transactor.Colony))
                .FirstOrDefault();
        }

        private static bool MatchesItem(Tradeable tradeable, string item)
        {
            string defName = tradeable.ThingDef.defName;
            string label = tradeable.LabelCap.ToString();
            string defLabel = tradeable.ThingDef.LabelCap.ToString();
            if ((item == "木材" || item == "木头") && defName == "WoodLog")
            {
                return true;
            }
            return string.Equals(defName, item, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(label, item, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(defLabel, item, StringComparison.OrdinalIgnoreCase) ||
                label.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<TradeTarget> CollectTradeTargets(Map map)
        {
            var result = new List<TradeTarget>();
            if (map.passingShipManager != null)
            {
                foreach (PassingShip ship in map.passingShipManager.passingShips)
                {
                    var tradeShip = ship as TradeShip;
                    if (tradeShip == null || tradeShip.TraderKind == null)
                    {
                        continue;
                    }
                    result.Add(new TradeTarget
                    {
                        Id = "ship:" + tradeShip.name,
                        Name = string.IsNullOrEmpty(tradeShip.TraderName) ? tradeShip.name : tradeShip.TraderName,
                        Type = "轨道商船",
                        OnMap = tradeShip.Map == map,
                        Waiting = tradeShip.CanTradeNow,
                        Distance = 0f,
                        Trader = tradeShip
                    });
                }
            }

            foreach (Pawn pawn in map.mapPawns.AllPawns)
            {
                if (pawn == null || pawn.Dead || pawn.TraderKind == null)
                {
                    continue;
                }
                result.Add(new TradeTarget
                {
                    Id = "pawn:" + pawn.thingIDNumber,
                    Name = string.IsNullOrEmpty(pawn.TraderName) ? pawn.Name.ToStringShort : pawn.TraderName,
                    Type = "来访商队",
                    OnMap = pawn.Spawned && pawn.Map == map,
                    Waiting = pawn.CanTradeNow,
                    Distance = 0f,
                    Trader = pawn
                });
            }

            if (Find.WorldObjects != null)
            {
                foreach (Caravan caravan in Find.WorldObjects.Caravans)
                {
                    if (caravan == null || caravan.TraderKind == null)
                    {
                        continue;
                    }
                    float distance = Find.WorldGrid.ApproxDistanceInTiles(map.Tile, caravan.Tile);
                    if (distance > 5f)
                    {
                        continue;
                    }
                    result.Add(new TradeTarget
                    {
                        Id = "caravan:" + caravan.ID,
                        Name = string.IsNullOrEmpty(caravan.Name) ? caravan.TraderName : caravan.Name,
                        Type = "路过商队",
                        OnMap = caravan.Tile == map.Tile,
                        Waiting = caravan.CanTradeNow,
                        Distance = distance,
                        Trader = caravan
                    });
                }
                foreach (Settlement settlement in Find.WorldObjects.Settlements)
                {
                    if (settlement == null || settlement.TraderKind == null)
                    {
                        continue;
                    }
                    float distance = Find.WorldGrid.ApproxDistanceInTiles(map.Tile, settlement.Tile);
                    if (distance > 10f)
                    {
                        continue;
                    }
                    result.Add(new TradeTarget
                    {
                        Id = "settlement:" + settlement.ID,
                        Name = string.IsNullOrEmpty(settlement.Name) ? settlement.Label : settlement.Name,
                        Type = "附近定居点",
                        OnMap = settlement.HasMap && settlement.Map == map,
                        Waiting = settlement.CanTradeNow,
                        Distance = distance,
                        Trader = settlement
                    });
                }
            }
            return result;
        }

        private static string BuildableList()
        {
            var sw = Stopwatch.StartNew();
            var defs = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d.building != null && d.BuildableByPlayer && !d.building.neverBuildable &&
                    d.category == ThingCategory.Building)
                .OrderBy(BuildStagePriority)
                .ThenBy(d => d.IsResearchFinished ? 0 : 1)
                .ThenBy(d => d.designationCategory == null ? string.Empty : d.designationCategory.defName)
                .ThenBy(d => d.uiOrder)
                .ThenBy(d => d.LabelCap.ToString())
                .ToList();
            if (defs.Count == 0)
            {
                sw.Stop();
                return "可建建筑：无。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }

            var selected = new List<ThingDef>();
            foreach (ThingDef def in defs)
            {
                if (selected.Count >= 12)
                {
                    break;
                }
                if (!selected.Contains(def))
                {
                    selected.Add(def);
                }
            }

            var sb = new StringBuilder("可建建筑（最多 12 项）：");
            var floors = DefDatabase<TerrainDef>.AllDefsListForReading
                .Where(t => t.BuildableByPlayer && t.LabelCap.ToString().Length > 0)
                .OrderBy(t => t.defName)
                .Take(3)
                .ToList();
            foreach (TerrainDef floor in floors)
            {
                string floorCost = floor.CostList == null || floor.CostList.Count == 0
                    ? "无"
                    : string.Join("、", floor.CostList.Select(c => MaterialName(c.thingDef) + " " + c.count).ToArray());
                sb.Append("\n- ").Append(floor.defName).Append("（").Append(floor.LabelCap).Append("） 地板 已解锁 材料 ")
                  .Append(floorCost);
            }
            foreach (ThingDef def in selected)
            {
                Dictionary<ThingDef, int> costs = BuildCosts(def, def.MadeFromStuff ? def.defaultStuff : null);
                int costTotal = costs.Values.Sum();
                if (def.MadeFromStuff && def.defaultStuff == null)
                {
                    costTotal += def.CostStuffCount;
                }
                string costText = CostText(costs);
                if (def.MadeFromStuff && def.defaultStuff == null && def.CostStuffCount > 0)
                {
                    costText = (costText == "无" ? string.Empty : costText + "、") + "材料可选 " + def.CostStuffCount;
                }
                sb.Append("\n- ").Append(def.defName).Append("（").Append(def.LabelCap).Append("） ")
                  .Append(BuildCategory(def)).Append(" ")
                  .Append(def.IsResearchFinished ? "已解锁" : "未解锁")
                  .Append(" 材料 ").Append(costText)
                  .Append(" 成本量级 ").Append(costTotal);
            }
            if (defs.Count > selected.Count)
            {
                sb.Append("\n- 另有 ").Append(defs.Count - selected.Count).Append(" 项未列");
            }
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string BuildAt(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string defName = args.GetString("defName");
            if (string.IsNullOrEmpty(defName))
            {
                throw new UserError("缺少 defName");
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || def.building == null)
            {
                throw new UserError("找不到可建造建筑：" + defName);
            }
            if (!def.BuildableByPlayer || def.building.neverBuildable)
            {
                throw new UserError("该建筑不可由玩家建造：" + defName);
            }
            if (!def.IsResearchFinished)
            {
                throw new UserError("该建筑尚未解锁：" + defName);
            }

            int x = args.GetInt("x", int.MinValue);
            int z = args.GetInt("z", args.GetInt("y", int.MinValue));
            if (x == int.MinValue || z == int.MinValue)
            {
                throw new UserError("需要 x 和 z（y 也可作为 z 的别名）");
            }
            int width = Math.Max(1, args.GetInt("width", 1));
            int height = Math.Max(1, args.GetInt("height", 1));
            int limit = Math.Max(1, Math.Min(25, args.GetInt("count", width * height)));
            if (width > 20 || height > 20)
            {
                throw new UserError("width/height 上限 20");
            }

            string materialName = args.GetString("material");
            ThingDef stuff = null;
            if (!string.IsNullOrEmpty(materialName))
            {
                stuff = DefDatabase<ThingDef>.GetNamedSilentFail(materialName);
                if (stuff == null || !stuff.IsStuff)
                {
                    throw new UserError("material 不是材料：" + materialName);
                }
            }
            if (def.MadeFromStuff && stuff == null)
            {
                stuff = def.defaultStuff;
            }
            if (def.MadeFromStuff && stuff == null)
            {
                throw new UserError("该建筑需要 material");
            }

            var placedPositions = new List<IntVec3>();
            string firstReason = null;
            for (int dx = 0; dx < width && placedPositions.Count < limit; dx++)
            {
                for (int dz = 0; dz < height && placedPositions.Count < limit; dz++)
                {
                    var cell = new IntVec3(x + dx, 0, z + dz);
                    if (!cell.InBounds(map))
                    {
                        firstReason = firstReason ?? "位置越界";
                        continue;
                    }
                    AcceptanceReport report = GenConstruct.CanPlaceBlueprintAt(
                        def, cell, new Rot4(0), map, false, null, null, stuff, false, false, false);
                    if (!report.Accepted)
                    {
                        firstReason = firstReason ?? report.Reason;
                        continue;
                    }
                    GenConstruct.PlaceBlueprintForBuild(
                        def, cell, map, new Rot4(0), Faction.OfPlayer, stuff, null, null, false);
                    placedPositions.Add(cell);
                }
            }
            if (placedPositions.Count == 0)
            {
                throw new UserError("没有放下蓝图：" + (firstReason ?? "位置不可用"));
            }

            Dictionary<ThingDef, int> perCost = BuildCosts(def, stuff);
            var totalCost = new Dictionary<ThingDef, int>();
            foreach (var pair in perCost)
            {
                totalCost[pair.Key] = pair.Value * placedPositions.Count;
            }
            var stock = new Dictionary<ThingDef, int>();
            foreach (var pair in totalCost)
            {
                stock[pair.Key] = CountStock(map, pair.Key);
            }
            var missing = new List<string>();
            foreach (var pair in totalCost)
            {
                int have = stock[pair.Key];
                if (have < pair.Value)
                {
                    missing.Add(MaterialName(pair.Key) + " 缺 " + (pair.Value - have));
                }
            }
            sw.Stop();
            string positions = string.Join(" ", placedPositions.Take(12)
                .Select(c => "(" + c.x + "," + c.z + ")").ToArray());
            if (placedPositions.Count > 12)
            {
                positions += " 等 " + placedPositions.Count + " 处";
            }
            string materialState = "材料需求 " + CostText(totalCost) + "，库存 " +
                string.Join("、", totalCost.Select(p => MaterialName(p.Key) + " " + stock[p.Key]).ToArray());
            if (missing.Count > 0)
            {
                materialState += "；不足：" + string.Join("、", missing.ToArray());
            }
            return "已放置 " + placedPositions.Count + " 个蓝图：" + def.defName + "（" + def.LabelCap + "）" +
                "，位置 " + positions + "，格数=" + (placedPositions.Count * def.Size.x * def.Size.z) +
                "；" + materialState + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static Dictionary<ThingDef, int> BuildCosts(ThingDef def, ThingDef stuff)
        {
            var result = new Dictionary<ThingDef, int>();
            if (def.CostList != null)
            {
                foreach (ThingDefCountClass cost in def.CostList)
                {
                    if (cost != null && cost.count > 0)
                    {
                        AddCost(result, cost.thingDef, cost.count);
                    }
                }
            }
            if (def.MadeFromStuff && def.CostStuffCount > 0 && stuff != null)
            {
                AddCost(result, stuff, def.CostStuffCount);
            }
            return result;
        }

        private static void AddCost(Dictionary<ThingDef, int> costs, ThingDef def, int count)
        {
            int current;
            costs.TryGetValue(def, out current);
            costs[def] = current + count;
        }

        private static string CostText(Dictionary<ThingDef, int> costs)
        {
            if (costs.Count == 0)
            {
                return "无";
            }
            return string.Join("、", costs.OrderByDescending(p => p.Value)
                .Select(p => MaterialName(p.Key) + " " + p.Value).ToArray());
        }

        private static int CountStock(Map map, ThingDef def)
        {
            int count = 0;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing != null && thing.Spawned && !thing.Destroyed && thing.def == def)
                {
                    count += thing.stackCount;
                }
            }
            return count;
        }

        private static int BuildStagePriority(ThingDef def)
        {
            string n = def.defName;
            if (n == "Wall" || n == "Fence")
            {
                return 0;
            }
            if (n == "Door" || n == "Autodoor" || n == "FenceGate")
            {
                return 1;
            }
            if (n.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }
            if (n == "Shelf" || n == "ShelfSmall" || n.IndexOf("Storage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }
            if (n == "Bed" || n == "Bedroll" || n == "DoubleBed" || n == "HospitalBed")
            {
                return 4;
            }
            if (IsEntertainmentBuilding(n))
            {
                return 9;
            }
            if (def.IsWorkTable)
            {
                return 5;
            }
            if (def.designationCategory != null && def.designationCategory.defName == "Furniture")
            {
                return 7;
            }
            if (def.building != null && def.building.shipPart)
            {
                return 10;
            }
            return 6;
        }

        private static bool IsEntertainmentBuilding(string defName)
        {
            switch (defName)
            {
                case "BilliardsTable":
                case "ChessTable":
                case "PokerTable":
                case "TubeTelevision":
                case "FlatscreenTelevision":
                case "Telescope":
                case "HorseshoesPin":
                case "GameOfUrBoard":
                    return true;
                default:
                    return false;
            }
        }

        private static string BuildCategory(ThingDef def)
        {
            if (def.building != null && def.building.shipPart)
            {
                return "飞船部件";
            }
            if (def.IsWorkTable)
            {
                return "工作台";
            }
            if (def.designationCategory != null && def.designationCategory.defName == "Furniture")
            {
                return "家具";
            }
            return "建筑";
        }

        private static string ResearchList()
        {
            var sw = Stopwatch.StartNew();
            var manager = Find.ResearchManager;
            ResearchProjectDef current = manager.GetProject();
            int finished = 0;
            var available = new List<ResearchProjectDef>();
            foreach (ResearchProjectDef def in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
            {
                if (def.IsFinished)
                {
                    finished++;
                    continue;
                }
                if (def.IsHidden || !def.CanStartNow)
                {
                    continue;
                }
                if (current != null && def == current)
                {
                    continue;
                }
                available.Add(def);
            }

            var sb = new StringBuilder("研究：");
            if (current == null)
            {
                sb.Append("当前无项目。");
            }
            else
            {
                sb.Append("当前 ").Append(current.defName).Append("（").Append(current.LabelCap).Append("） ")
                  .Append((current.ProgressReal * 100f).ToString("0.0", CultureInfo.InvariantCulture)).Append("%，")
                  .Append("成本 ").Append(current.Cost.ToString("0", CultureInfo.InvariantCulture))
                  .Append("，剩 ").Append(RemainingWork(current).ToString("0", CultureInfo.InvariantCulture)).Append("。");
            }

            sb.Append("\n可选 ").Append(available.Count).Append(" 项：");
            foreach (ResearchProjectDef def in available
                .OrderBy(d => d.techLevel)
                .ThenBy(d => d.Cost)
                .ThenBy(d => d.defName)
                .Take(12))
            {
                sb.Append("\n- ").Append(def.defName).Append("（").Append(def.LabelCap).Append("） ")
                  .Append(TechLevelLabel(def.techLevel)).Append(" 成本 ")
                  .Append(def.Cost.ToString("0", CultureInfo.InvariantCulture)).Append(" 剩 ")
                  .Append(RemainingWork(def).ToString("0", CultureInfo.InvariantCulture));
            }
            if (available.Count > 12)
            {
                sb.Append("\n- 等 ").Append(available.Count).Append(" 项");
            }
            sb.Append("\n已完成 ").Append(finished).Append(" 项。");
            sw.Stop();
            sb.Append(" 耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string ResearchSet(JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string defName = args.GetString("defName");
            if (string.IsNullOrEmpty(defName))
            {
                throw new UserError("缺少 defName");
            }
            ResearchProjectDef project = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(defName);
            if (project == null)
            {
                throw new UserError("找不到研究项目：" + defName);
            }
            if (project.IsFinished)
            {
                throw new UserError("研究项目已完成：" + defName);
            }
            if (!project.PrerequisitesCompleted)
            {
                var missing = project.prerequisites
                    .Where(p => p != null && !p.IsFinished)
                    .Select(p => p.defName)
                    .ToList();
                throw new UserError("前置未满足：" + defName +
                    (missing.Count > 0 ? "（缺少 " + string.Join("、", missing.ToArray()) + "）" : string.Empty));
            }
            if (!project.CanStartNow)
            {
                throw new UserError("当前不可选：" + defName + "（检查科技图纸/研究台等限制）");
            }

            ResearchProjectDef before = Find.ResearchManager.GetProject();
            string beforeName = before == null ? "无" : before.defName + "（" + before.LabelCap + "）";
            Find.ResearchManager.SetCurrentProject(project);
            ResearchProjectDef after = Find.ResearchManager.GetProject();
            string afterName = after == null ? "无" : after.defName + "（" + after.LabelCap + "）";
            sw.Stop();
            return "研究项目：" + beforeName + " → " + afterName + "；进度 "
                + (project.ProgressReal * 100f).ToString("0.0", CultureInfo.InvariantCulture)
                + "%，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static float RemainingWork(ResearchProjectDef def)
        {
            return Math.Max(0f, def.Cost - def.Cost * def.ProgressReal);
        }

        private static string TechLevelLabel(TechLevel level)
        {
            switch (level)
            {
                case TechLevel.Animal: return "动物";
                case TechLevel.Neolithic: return "新石器";
                case TechLevel.Medieval: return "中世纪";
                case TechLevel.Industrial: return "工业";
                case TechLevel.Spacer: return "太空";
                case TechLevel.Ultra: return "超凡";
                case TechLevel.Archotech: return "远古";
                default: return level.ToString();
            }
        }

        private static string GameSpeed(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string requested = (args.GetString("speed") ?? string.Empty).Trim().ToLowerInvariant();
            if (requested.Length > 0)
            {
                TimeSpeed target;
                switch (requested)
                {
                    case "pause":
                    case "paused":
                    case "0":
                        target = TimeSpeed.Paused;
                        break;
                    case "1":
                    case "normal":
                        target = TimeSpeed.Normal;
                        break;
                    case "2":
                    case "fast":
                        target = TimeSpeed.Fast;
                        break;
                    case "3":
                    case "superfast":
                        target = TimeSpeed.Superfast;
                        break;
                    default:
                        throw new UserError("speed 只支持 pause/1/2/3");
                }
                Find.TickManager.CurTimeSpeed = target;
            }
            sw.Stop();
            return "游戏速度：" + SpeedLabel(Find.TickManager.CurTimeSpeed) +
                "；时间：" + GameTimeText(map) + "；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string GameTimeText(Map map)
        {
            if (map == null || Find.TickManager == null)
            {
                return "未知";
            }
            var longLat = Find.WorldGrid.LongLatOf(map.Tile);
            long ticks = Find.TickManager.TicksAbs;
            int year = GenDate.Year(ticks, longLat.x);
            Quadrum quadrum = GenDate.Quadrum(ticks, longLat.x);
            int day = GenDate.DayOfQuadrum(ticks, longLat.x) + 1;
            int hour = GenDate.HourInteger(ticks, longLat.x);
            return year + " 年 " + QuadrumLabel(quadrum) + " 第 " + day + " 天 " + hour + " 时";
        }

        private static string SpeedLabel(TimeSpeed speed)
        {
            switch (speed)
            {
                case TimeSpeed.Paused: return "暂停（实际 0 倍）";
                case TimeSpeed.Normal: return "1 倍（实际 1 倍）";
                case TimeSpeed.Fast: return "2 倍（实际 2 倍）";
                case TimeSpeed.Superfast: return "3 倍（实际 3 倍）";
                case TimeSpeed.Ultrafast: return "4 倍（实际 4 倍）";
                default: return speed.ToString();
            }
        }

        private static string WorkPriorities(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("pawnId");
            List<Pawn> pawns;
            if (string.IsNullOrEmpty(key))
            {
                pawns = map.mapPawns.FreeColonistsSpawned.ToList();
            }
            else
            {
                pawns = new List<Pawn> { FindWorkPawn(map, key) };
            }
            if (pawns.Count == 0)
            {
                return "没有殖民者。耗时 " + sw.ElapsedMilliseconds + "ms。";
            }

            var sb = new StringBuilder("工作优先级（X=不可从事/无优先级）：");
            foreach (Pawn pawn in pawns.OrderBy(p => p.Name.ToStringShort, StringComparer.OrdinalIgnoreCase))
            {
                pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
                sb.Append("\n- ").Append(pawn.Name.ToStringShort).Append("(id=").Append(pawn.thingIDNumber).Append(")：");
                var entries = new List<string>();
                foreach (WorkTypeDef def in DefDatabase<WorkTypeDef>.AllDefsListForReading
                    .Where(d => d.VisibleCurrently)
                    .OrderByDescending(d => d.naturalPriority))
                {
                    string value = pawn.WorkTypeIsDisabled(def) ? "X" : pawn.workSettings.GetPriority(def).ToString();
                    entries.Add(def.defName + "=" + value);
                }
                sb.Append(string.Join(" ", entries.ToArray()));
            }
            sw.Stop();
            sb.Append("\n耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string PawnWorkList(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("pawnId");
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("缺少 pawnId");
            }
            Pawn pawn = FindWorkPawn(map, key);
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
            var sb = new StringBuilder();
            sb.Append("工作列表 ").Append(pawn.Name.ToStringShort).Append("(id=")
              .Append(pawn.thingIDNumber).Append(")：");
            int total = 0;
            foreach (WorkTypeDef def in DefDatabase<WorkTypeDef>.AllDefsListForReading
                .OrderByDescending(d => d.naturalPriority)
                .ThenBy(d => d.defName))
            {
                total++;
                int priority = pawn.workSettings.GetPriority(def);
                bool disabled = pawn.WorkTypeIsDisabled(def);
                bool skillOk = def.relevantSkills == null || def.relevantSkills.Count == 0 ||
                    def.relevantSkills.All(s => pawn.skills != null && pawn.skills.GetSkill(s) != null &&
                        !pawn.skills.GetSkill(s).TotallyDisabled);
                bool canDo = !disabled && skillOk;
                sb.Append("\n- ").Append(def.defName).Append("（").Append(def.LabelCap).Append("）")
                  .Append(" 优先级=").Append(priority)
                  .Append(" 状态=").Append(priority == 0 ? "禁用/不参与" : "启用")
                  .Append(" 可做=").Append(canDo ? "是" : "否")
                  .Append(disabled ? "（工作类型本身不可做）" : skillOk ? "" : "（相关技能不可用）");
            }
            sw.Stop();
            sb.Append("\n总条数 ").Append(total).Append("；耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string PawnWorkDebug(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("pawnId");
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("缺少 pawnId");
            }
            Pawn pawn = FindWorkPawn(map, key);
            Pawn_WorkSettings settings = pawn.workSettings;
            var sb = new StringBuilder();
            sb.Append("pawn ").Append(pawn.LabelShort).Append(" id=").Append(pawn.thingIDNumber)
              .Append(" loadID=").Append(pawn.GetUniqueLoadID())
              .Append(" initialized=").Append(settings.Initialized)
              .Append(" objectHash=").Append(RuntimeHelpers.GetHashCode(settings));
            string[] names = { "Mining", "Smithing", "Tailoring", "Art", "Crafting", "Construction", "Growing", "PlantCutting" };
            foreach (string name in names)
            {
                WorkTypeDef def = DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
                if (def == null)
                {
                    continue;
                }
                sb.Append("\n- ").Append(def.defName).Append(" getPriority=").Append(settings.GetPriority(def))
                  .Append(" disabled=").Append(pawn.WorkTypeIsDisabled(def));
            }
            try
            {
                object mapObj = typeof(Pawn_WorkSettings)
                    .GetField("priorities", BindingFlags.NonPublic | BindingFlags.Instance)
                    .GetValue(settings);
                object valuesObj = mapObj.GetType()
                    .GetField("values", BindingFlags.NonPublic | BindingFlags.Instance)
                    .GetValue(mapObj);
                var values = valuesObj as System.Collections.IList;
                if (values != null)
                {
                    sb.Append("\npriorities.values 前20:");
                    var defs = DefDatabase<WorkTypeDef>.AllDefsListForReading;
                    for (int i = 0; i < Math.Min(20, values.Count); i++)
                    {
                        string defName = i < defs.Count ? defs[i].defName : "?";
                        sb.Append("\n  [").Append(i).Append("] ").Append(defName).Append("=").Append(values[i]);
                    }
                }
            }
            catch (Exception ex)
            {
                sb.Append("\n数组读取失败：").Append(ex.GetType().Name);
            }
            try
            {
                WorkTypeDef mining = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Mining");
                if (mining != null)
                {
                    int before = settings.GetPriority(mining);
                    settings.SetPriority(mining, before);
                    sb.Append("\nno-op write/read Mining: before=").Append(before)
                      .Append(" after=").Append(settings.GetPriority(mining))
                      .Append(" sameObject=").Append(ReferenceEquals(settings, pawn.workSettings));
                }
            }
            catch (Exception ex)
            {
                sb.Append("\nno-op write 失败：").Append(ex.GetType().Name);
            }
            sw.Stop();
            sb.Append("\n耗时 ").Append(sw.ElapsedMilliseconds).Append("ms。");
            return sb.ToString();
        }

        private static string PawnSetWorkPriority(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("pawnId");
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("缺少 pawnId");
            }
            Pawn pawn = FindWorkPawn(map, key);
            if (Current.Game == null || Current.Game.playSettings == null ||
                !Current.Game.playSettings.useWorkPriorities)
            {
                throw new UserError("自动优先级模式下改动会被压回，请先开启自定义优先级；success:false");
            }
            string workName = args.GetString("workType");
            if (string.IsNullOrEmpty(workName))
            {
                throw new UserError("缺少 workType");
            }
            WorkTypeDef def = DefDatabase<WorkTypeDef>.GetNamedSilentFail(workName);
            if (def == null)
            {
                def = DefDatabase<WorkTypeDef>.AllDefsListForReading.FirstOrDefault(d =>
                    string.Equals(d.LabelCap.ToString(), workName, StringComparison.OrdinalIgnoreCase));
            }
            if (def == null)
            {
                var allWork = DefDatabase<WorkTypeDef>.AllDefsListForReading;
                string candidates = string.Join("、", allWork.Select(d => d.defName).Take(10).ToArray());
                throw new UserError("找不到 workType：" + workName + "；候选（前 10 个，共 " +
                    allWork.Count + " 个）：" + candidates);
            }
            int priority = args.GetInt("priority", -1);
            if (priority < 0 || priority > 4)
            {
                throw new UserError("priority 必须是 0..4");
            }
            if (pawn.WorkTypeIsDisabled(def))
            {
                throw new UserError("工作类型本身不可做：" + def.defName);
            }
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
            int before = pawn.workSettings.GetPriority(def);
            pawn.workSettings.SetPriority(def, priority);
            sw.Stop();
            return "已设置 " + pawn.Name.ToStringShort + "(id=" + pawn.thingIDNumber + ") 的 " +
                def.defName + "（" + def.LabelCap + "）优先级：before=" + before + " after=" + priority +
                "；耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static string WorkSetPriority(Map map, JsonObject args)
        {
            var sw = Stopwatch.StartNew();
            string key = args.GetString("pawnId");
            if (string.IsNullOrEmpty(key))
            {
                throw new UserError("缺少 pawnId");
            }
            Pawn pawn = FindWorkPawn(map, key);
            string workName = args.GetString("workType");
            WorkTypeDef def = DefDatabase<WorkTypeDef>.GetNamedSilentFail(workName);
            if (def == null)
            {
                throw new UserError("找不到 workType：" + workName);
            }
            int priority = args.GetInt("priority", -1);
            if (priority < 0 || priority > 4)
            {
                throw new UserError("priority 必须是 0..4");
            }
            if (pawn.WorkTypeIsDisabled(def))
            {
                throw new UserError(pawn.Name.ToStringShort + " 无法从事 " + def.defName);
            }
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
            int old = pawn.workSettings.GetPriority(def);
            pawn.workSettings.SetPriority(def, priority);
            sw.Stop();
            return "已设置 " + pawn.Name.ToStringShort + " 的 " + def.defName + "（" + def.LabelCap +
                "）优先级：" + old + " → " + priority + "，耗时 " + sw.ElapsedMilliseconds + "ms。";
        }

        private static Pawn FindWorkPawn(Map map, string key)
        {
            var pawns = map.mapPawns.FreeColonistsSpawned;
            if (key.StartsWith("d-", StringComparison.OrdinalIgnoreCase))
            {
                key = key.Substring(2);
            }
            int id;
            if (int.TryParse(key, out id))
            {
                Pawn byId = pawns.FirstOrDefault(p => p.thingIDNumber == id);
                if (byId != null)
                {
                    return byId;
                }
                throw new UserError("找不到殖民者 id=" + id);
            }
            Pawn pawn = FindColonist(pawns, key);
            if (pawn == null)
            {
                throw new UserError("找不到殖民者：" + key);
            }
            return pawn;
        }

        private static string DesignationsOf(Map map, JsonObject args)
        {
            List<IntVec3> cells = null;
            HashSet<IntVec3> filter = null;
            if (args.ContainsKey("rect") || args.ContainsKey("points"))
            {
                cells = ResolveArea(map, args);
                filter = new HashSet<IntVec3>(cells);
            }

            var groups = new Dictionary<string, List<IntVec3>>(StringComparer.Ordinal);
            foreach (Designation designation in map.designationManager.AllDesignations)
            {
                if (designation == null || designation.def == null)
                {
                    continue;
                }
                IntVec3 cell = designation.target.Cell;
                if (!cell.InBounds(map))
                {
                    continue;
                }
                if (filter != null && !filter.Contains(cell))
                {
                    continue;
                }
                string key = designation.def.defName;
                List<IntVec3> list;
                if (!groups.TryGetValue(key, out list))
                {
                    list = new List<IntVec3>();
                    groups[key] = list;
                }
                if (!list.Contains(cell))
                {
                    list.Add(cell);
                }
            }

            if (groups.Count == 0)
            {
                return "标记：无。";
            }

            var sb = new StringBuilder("标记：");
            bool first = true;
            foreach (var pair in groups.OrderByDescending(pair => pair.Value.Count))
            {
                if (!first)
                {
                    sb.Append("；");
                }
                first = false;
                sb.Append(DesignationLabel(pair.Key)).Append(" ").Append(pair.Value.Count).Append(" 处");
                if (pair.Value.Count > 0)
                {
                    sb.Append("：");
                    var shown = pair.Value.Take(10).ToList();
                    for (int i = 0; i < shown.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(" ");
                        }
                        sb.Append("(").Append(shown[i].x).Append(",").Append(shown[i].z).Append(")");
                    }
                    if (pair.Value.Count > shown.Count)
                    {
                        sb.Append(" 等 ").Append(pair.Value.Count).Append(" 处");
                    }
                }
            }
            sb.Append("。");
            return sb.ToString();
        }

        private static string DesignationLabel(string defName)
        {
            switch (defName)
            {
                case "CutPlant": return "砍伐";
                case "HarvestPlant": return "收获";
                case "Mine": return "采矿";
                case "MineVein": return "矿脉";
                case "Deconstruct": return "拆除";
                case "Hunt": return "狩猎";
                case "Haul": return "搬运";
                case "Strip": return "剥光";
                case "Slaughter": return "屠宰";
                default: return defName;
            }
        }

        private static string Designate(Map map, JsonObject args)
        {
            string action = (args.GetString("action") ?? string.Empty).Trim().ToLowerInvariant();
            if (action.Length == 0)
            {
                throw new UserError("缺少 action（build/deconstruct/chop/mine/hunt）");
            }

            List<IntVec3> cells = ResolveArea(map, args);
            if (action == "build")
            {
                return BuildArea(map, cells, args);
            }
            if (action == "grow")
            {
                return GrowArea(map, cells, args);
            }

            DesignationDef def;
            string verb;
            string unit;
            switch (action)
            {
                case "deconstruct":
                    def = DesignationDefOf.Deconstruct;
                    verb = "拆除";
                    unit = "个建筑";
                    break;
                case "chop":
                    def = DesignationDefOf.CutPlant;
                    verb = "砍伐";
                    unit = "棵树";
                    break;
                case "mine":
                    def = DesignationDefOf.Mine;
                    verb = "采矿";
                    unit = "处矿";
                    break;
                case "hunt":
                    def = DesignationDefOf.Hunt;
                    verb = "狩猎";
                    unit = "只动物";
                    break;
                case "harvest":
                    def = DesignationDefOf.HarvestPlant;
                    verb = "收获";
                    unit = "株作物";
                    break;
                default:
                    throw new UserError("未知 action：" + action);
            }

            var seen = new HashSet<Thing>();
            int affected = 0;
            foreach (IntVec3 cell in cells)
            {
                foreach (Thing thing in cell.GetThingList(map))
                {
                    if (thing == null || thing.Destroyed || !seen.Add(thing))
                    {
                        continue;
                    }
                    if (!IsDesignationTarget(thing, action))
                    {
                        continue;
                    }
                    if (map.designationManager.DesignationOn(thing, def) != null)
                    {
                        continue;
                    }
                    map.designationManager.AddDesignation(new Designation(thing, def));
                    affected++;
                }
            }

            if (affected == 0)
            {
                throw new UserError("区域内没有可" + verb + "的对象（" + cells.Count + " 格）");
            }
            return "提交成功：" + verb + "，区域 " + cells.Count + " 格，实际标记 " + affected + " " + unit + "。";
        }

        private static bool IsDesignationTarget(Thing thing, string action)
        {
            switch (action)
            {
                case "deconstruct":
                    return thing.Faction == Faction.OfPlayer && (thing.def.building != null || thing is Frame);
                case "chop":
                    var plant = thing as Plant;
                    return plant != null && plant.def.plant != null &&
                        (plant.def.plant.IsTree || (plant.def.plant.harvestedThingDef != null &&
                         plant.def.plant.harvestedThingDef.defName == "WoodLog"));
                case "mine":
                    return thing.def.mineable;
                case "hunt":
                    var animal = thing as Pawn;
                    return animal != null && animal.RaceProps.Animal && animal.Faction == null && !animal.Dead;
                case "harvest":
                    var crop = thing as Plant;
                    return crop != null && crop.HarvestableNow;
                default:
                    return false;
            }
        }

        private static string GrowArea(Map map, List<IntVec3> cells, JsonObject args)
        {
            string plantName = args.GetString("plant", "Plant_Potato");
            ThingDef plantDef = DefDatabase<ThingDef>.GetNamedSilentFail(plantName);
            if (plantDef == null || plantDef.plant == null)
            {
                throw new UserError("找不到作物 plant：" + plantName);
            }

            int affected = 0;
            int skipped = 0;
            var newCells = new List<IntVec3>();
            foreach (IntVec3 cell in cells)
            {
                Zone zone = map.zoneManager.ZoneAt(cell);
                if (zone == null)
                {
                    newCells.Add(cell);
                    continue;
                }
                var growing = zone as Zone_Growing;
                if (growing != null)
                {
                    if (!growing.ContainsCell(cell))
                    {
                        growing.AddCell(cell);
                        affected++;
                    }
                }
                else
                {
                    skipped++;
                }
            }

            if (newCells.Count > 0)
            {
                var zone = new Zone_Growing(map.zoneManager);
                foreach (IntVec3 cell in newCells)
                {
                    zone.AddCell(cell);
                }
                map.zoneManager.RegisterZone(zone);
                zone.SetPlantDefToGrow(plantDef);
                affected += newCells.Count;
            }

            if (affected == 0)
            {
                throw new UserError("没有可开垦的格子（已占用 " + skipped + " 格）");
            }
            string suffix = skipped > 0 ? "，跳过 " + skipped + " 格（已被其他区域占用）" : string.Empty;
            return "提交成功：开垦，区域 " + cells.Count + " 格，实际划入 " + affected + " 格（作物 " + plantDef.LabelCap + "）" + suffix + "。";
        }

        private static string BuildArea(Map map, List<IntVec3> cells, JsonObject args)
        {
            string thingName = args.GetString("thing");
            if (string.IsNullOrEmpty(thingName))
            {
                throw new UserError("build 需要 thing（例如 Bed）");
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(thingName);
            if (def == null || def.building == null)
            {
                throw new UserError("找不到可建造的 thing：" + thingName);
            }

            ThingDef stuff = null;
            string stuffName = args.GetString("stuff");
            if (!string.IsNullOrEmpty(stuffName))
            {
                stuff = DefDatabase<ThingDef>.GetNamedSilentFail(stuffName);
                if (stuff == null || !stuff.IsStuff)
                {
                    throw new UserError("stuff 不是材料：" + stuffName);
                }
            }
            else if (def.MadeFromStuff)
            {
                stuff = def.defaultStuff;
                if (stuff == null)
                {
                    throw new UserError("该建筑需要 stuff 材料");
                }
            }

            int rot = args.GetInt("rot", 0);
            if (rot < 0 || rot > 3)
            {
                throw new UserError("rot 必须是 0..3");
            }
            Rot4 rotation = new Rot4(rot);
            int placed = 0;
            int skipped = 0;
            string firstReason = null;
            foreach (IntVec3 cell in cells)
            {
                AcceptanceReport report = GenConstruct.CanPlaceBlueprintAt(
                    def, cell, rotation, map, false, null, null, stuff, false, false, false);
                if (!report.Accepted)
                {
                    skipped++;
                    if (firstReason == null)
                    {
                        firstReason = report.Reason;
                    }
                    continue;
                }
                GenConstruct.PlaceBlueprintForBuild(
                    def, cell, map, rotation, Faction.OfPlayer, stuff, null, null, false);
                placed++;
            }

            if (placed == 0)
            {
                throw new UserError("没有放下蓝图：" + (firstReason ?? "位置不可用"));
            }

            string label = (stuff != null ? stuff.label + " " : string.Empty) + def.LabelCap;
            string suffix = skipped > 0 ? "，跳过 " + skipped + " 格（" + (firstReason ?? "不可放置") + "）" : string.Empty;
            return "提交成功：建造，区域 " + cells.Count + " 格，放置 " + placed + " 个蓝图（" + label + "）" + suffix + "。";
        }

        private static List<IntVec3> ResolveArea(Map map, JsonObject args)
        {
            var cells = new List<IntVec3>();
            var seen = new HashSet<IntVec3>();

            object rectValue;
            var rect = args.TryGetValue("rect", out rectValue) ? rectValue as JsonObject : null;
            if (rect != null)
            {
                int x1 = rect.GetInt("x1", int.MinValue);
                int z1 = rect.GetInt("z1", int.MinValue);
                int x2 = rect.GetInt("x2", int.MinValue);
                int z2 = rect.GetInt("z2", int.MinValue);
                if (x1 == int.MinValue || z1 == int.MinValue || x2 == int.MinValue || z2 == int.MinValue)
                {
                    throw new UserError("rect 需要 x1/z1/x2/z2");
                }
                AddAreaCell(map, cells, seen, new IntVec3(x1, 0, z1));
                AddAreaCell(map, cells, seen, new IntVec3(x2, 0, z2));
                CellRect area = CellRect.FromLimits(x1, z1, x2, z2);
                foreach (IntVec3 cell in area.Cells)
                {
                    AddAreaCell(map, cells, seen, cell);
                }
            }

            object pointsValue;
            var points = args.TryGetValue("points", out pointsValue) ? pointsValue as List<object> : null;
            if (points != null)
            {
                foreach (object item in points)
                {
                    var point = item as JsonObject;
                    if (point == null)
                    {
                        throw new UserError("points 里的每一项必须是 {x,z}");
                    }
                    int x = point.GetInt("x", int.MinValue);
                    int z = point.GetInt("z", int.MinValue);
                    if (x == int.MinValue || z == int.MinValue)
                    {
                        throw new UserError("points 缺少 x/z");
                    }
                    AddAreaCell(map, cells, seen, new IntVec3(x, 0, z));
                }
            }

            if (cells.Count == 0)
            {
                throw new UserError("需要 rect 或 points");
            }
            if (cells.Count > 2500)
            {
                throw new UserError("区域过大（上限 2500 格）");
            }
            return cells;
        }

        private static void AddAreaCell(Map map, List<IntVec3> cells, HashSet<IntVec3> seen, IntVec3 cell)
        {
            if (!cell.InBounds(map))
            {
                throw new UserError("坐标超出地图范围：(" + cell.x + "," + cell.z + ")");
            }
            if (seen.Add(cell))
            {
                cells.Add(cell);
            }
        }

        private static Pawn FindColonist(List<Pawn> pawns, string key)
        {
            int index;
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out index) &&
                index >= 1 && index <= pawns.Count)
            {
                return pawns[index - 1];
            }

            var exact = pawns.Where(p =>
                string.Equals(p.Name.ToStringShort, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.Name.ToStringFull, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.ThingID, key, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count == 1)
            {
                return exact[0];
            }
            if (exact.Count > 1)
            {
                throw new UserError("「" + key + "」对应多名殖民者，请改用序号");
            }
            return null;
        }

        private static float FoodDays(Map map, List<Pawn> colonists)
        {
            if (colonists == null || colonists.Count == 0)
            {
                return -1f;
            }
            float perDay = 0f;
            foreach (Pawn pawn in colonists)
            {
                if (pawn.needs != null && pawn.needs.food != null)
                {
                    // 用“吃饱”基准速率，避免殖民者当前饥饿导致估算天数虚高。
                    perDay += Math.Max(0f, pawn.needs.food.FoodFallPerTickAssumingCategory(HungerCategory.Fed, false)) * 60000f;
                }
            }
            if (perDay <= 0.01f)
            {
                return -1f;
            }

            float stock = 0f;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || thing.Destroyed || !thing.Spawned || thing.stackCount <= 0)
                {
                    continue;
                }
                if (thing.def.category != ThingCategory.Item || !thing.def.IsNutritionGivingIngestible)
                {
                    continue;
                }
                var rot = thing.TryGetComp<CompRottable>();
                if (rot != null && rot.Stage != RotStage.Fresh)
                {
                    continue;
                }
                stock += thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount;
            }
            return stock / perDay;
        }

        private static string TopSkills(Pawn pawn)
        {
            if (pawn.skills == null)
            {
                return "未知";
            }
            var top = DefDatabase<SkillDef>.AllDefsListForReading
                .Select(def => new { Def = def, Record = pawn.skills.GetSkill(def) })
                .Where(item => item.Record != null)
                .OrderByDescending(item => item.Record.Level)
                .Take(3)
                .Where(item => item.Record.Level > 0)
                .Select(item => SkillLabel(item.Def) + item.Record.Level)
                .ToList();
            return top.Count == 0 ? "无明显技能" : string.Join("/", top.ToArray());
        }

        private static string CurrentWork(Pawn pawn)
        {
            Job job = pawn.jobs != null ? pawn.jobs.curJob : null;
            if (pawn.Drafted)
            {
                return job != null && job.def == JobDefOf.Goto ? "征召移动中" : "征召待命";
            }
            if (job == null)
            {
                return "空闲";
            }
            return JobLabel(job.def) + JobTarget(pawn, job);
        }

        private static string JobTarget(Pawn pawn, Job job)
        {
            if (job.def == JobDefOf.Wait_Wander || job.def == JobDefOf.Wait || job.def == JobDefOf.StandAndStare)
            {
                return "原地(" + pawn.Position.x + "," + pawn.Position.z + ")";
            }
            if (job.targetB.IsValid)
            {
                if (job.targetB.HasThing && job.targetB.Thing != null)
                {
                    Thing thing = job.targetB.Thing;
                    return "→" + thing.LabelShort + "(" + thing.Position.x + "," + thing.Position.z + ")";
                }
                if (job.targetB.Cell.IsValid)
                {
                    return "→(" + job.targetB.Cell.x + "," + job.targetB.Cell.z + ")";
                }
            }
            if (job.targetA.IsValid)
            {
                if (job.targetA.HasThing && job.targetA.Thing != null)
                {
                    Thing thing = job.targetA.Thing;
                    return "→" + thing.LabelShort + "(" + thing.Position.x + "," + thing.Position.z + ")";
                }
                if (job.targetA.Cell.IsValid)
                {
                    return "(" + job.targetA.Cell.x + "," + job.targetA.Cell.z + ")";
                }
            }
            return "原地(" + pawn.Position.x + "," + pawn.Position.z + ")";
        }

        private static string MoodLabel(float percent)
        {
            if (percent < 15f) return "崩溃边缘";
            if (percent < 35f) return "低落";
            if (percent < 65f) return "一般";
            if (percent < 85f) return "良好";
            return "极佳";
        }

        private static string SeasonLabel(Season season)
        {
            switch (season)
            {
                case Season.Spring: return "春";
                case Season.Summer: return "夏";
                case Season.Fall: return "秋";
                case Season.Winter: return "冬";
                default: return season.ToString();
            }
        }

        private static string QuadrumLabel(Quadrum quadrum)
        {
            switch (quadrum)
            {
                case Quadrum.Aprimay: return "翠象";
                case Quadrum.Jugust: return "暑象";
                case Quadrum.Septober: return "素象";
                case Quadrum.Decembary: return "霜象";
                default: return quadrum.ToString();
            }
        }

        private static string WeatherLabel(WeatherDef weather)
        {
            if (weather == null)
            {
                return "未知";
            }
            switch (weather.defName)
            {
                case "Clear": return "晴朗";
                case "Fog": return "雾";
                case "Rain": return "小雨";
                case "FoggyRain": return "雾雨";
                case "RainyThunderstorm": return "雷雨";
                case "DryThunderstorm": return "雷暴";
                case "SnowGentle": return "小雪";
                case "SnowHard": return "大雪";
                case "Hail": return "冰雹";
                default: return weather.LabelCap.ToString();
            }
        }

        private static string ConstructionSummary(Map map)
        {
            var groups = new Dictionary<string, ConstructionGroup>(StringComparer.Ordinal);
            int frames = 0;
            int blueprints = 0;

            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || thing.Destroyed || !thing.Spawned || thing.Faction != Faction.OfPlayer)
                {
                    continue;
                }
                var blueprint = thing as Blueprint;
                var frame = thing as Frame;
                if (blueprint == null && frame == null)
                {
                    continue;
                }

                string name = (blueprint != null ? blueprint.LabelNoCount : frame.LabelNoCount) ?? "在建建筑";
                name = name.Replace("(蓝图)", string.Empty).Replace("（蓝图）", string.Empty).Trim();
                ConstructionGroup group;
                if (!groups.TryGetValue(name, out group))
                {
                    group = new ConstructionGroup(name);
                    groups[name] = group;
                }
                group.Count++;
                group.AddPosition(thing.Position);

                List<ThingDefCountClass> costs = blueprint != null
                    ? blueprint.TotalMaterialCost()
                    : frame.TotalMaterialCost();
                if (costs == null)
                {
                    continue;
                }
                if (blueprint != null)
                {
                    blueprints++;
                    foreach (ThingDefCountClass cost in costs)
                    {
                        if (cost != null && cost.count > 0)
                        {
                            group.AddMaterial(cost.thingDef, cost.count);
                        }
                    }
                }
                else
                {
                    frames++;
                    foreach (ThingDefCountClass cost in costs)
                    {
                        if (cost == null || cost.count <= 0)
                        {
                            continue;
                        }
                        int needed = frame.ThingCountNeeded(cost.thingDef);
                        if (needed > 0)
                        {
                            group.AddMaterial(cost.thingDef, needed);
                        }
                    }
                }
            }

            if (groups.Count == 0)
            {
                return "在建：无。";
            }

            int total = 0;
            foreach (ConstructionGroup group in groups.Values)
            {
                total += group.Count;
            }

            var sb = new StringBuilder();
            sb.Append("在建 ").Append(total).Append(" 项");
            if (frames > 0 || blueprints > 0)
            {
                sb.Append("（施工 ").Append(frames).Append("，蓝图 ").Append(blueprints).Append("）");
            }
            sb.Append("：");
            var listed = groups.Values.OrderByDescending(group => group.Count).Take(4).ToList();
            for (int i = 0; i < listed.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append("；");
                }
                ConstructionGroup group = listed[i];
                sb.Append(group.Name).Append(" ×").Append(group.Count).Append("，还差").Append(group.MaterialsText());
                string positions = group.PositionsText();
                if (positions.Length > 0)
                {
                    sb.Append("，位置 ").Append(positions);
                }
            }
            if (groups.Count > listed.Count)
            {
                sb.Append("；等 ").Append(groups.Count - listed.Count).Append(" 类");
            }
            sb.Append("。");
            return sb.ToString();
        }

        private static string MaterialName(ThingDef def)
        {
            if (def == null)
            {
                return "材料";
            }
            switch (def.defName)
            {
                case "WoodLog": return "木材";
                case "Steel": return "钢铁";
                case "Cloth": return "布料";
                case "Silver": return "白银";
                case "Gold": return "黄金";
                case "Plasteel": return "玻璃钢";
                case "Uranium": return "铀";
                case "Jade": return "翡翠";
                case "ComponentIndustrial": return "零部件";
                case "ComponentSpacer": return "高级零部件";
                default: return def.LabelCap.ToString();
            }
        }

        private sealed class ConstructionGroup
        {
            public readonly string Name;
            public int Count;
            private readonly Dictionary<ThingDef, int> materials = new Dictionary<ThingDef, int>();
            private readonly List<IntVec3> positions = new List<IntVec3>();

            public ConstructionGroup(string name)
            {
                Name = name;
            }

            public void AddMaterial(ThingDef def, int count)
            {
                if (def == null || count <= 0)
                {
                    return;
                }
                int current;
                materials.TryGetValue(def, out current);
                materials[def] = current + count;
            }

            public void AddPosition(IntVec3 cell)
            {
                if (cell.IsValid && !positions.Contains(cell))
                {
                    positions.Add(cell);
                }
            }

            public string PositionsText()
            {
                if (positions.Count == 0)
                {
                    return string.Empty;
                }
                var parts = new List<string>();
                foreach (IntVec3 cell in positions.Take(8))
                {
                    parts.Add("(" + cell.x + "," + cell.z + ")");
                }
                if (positions.Count > 8)
                {
                    parts.Add("等 " + positions.Count + " 处");
                }
                return string.Join(" ", parts.ToArray());
            }

            public string MaterialsText()
            {
                if (materials.Count == 0)
                {
                    return "材料已齐";
                }
                var parts = new List<string>();
                foreach (var pair in materials.OrderByDescending(pair => pair.Value))
                {
                    parts.Add(MaterialName(pair.Key) + " " + pair.Value);
                }
                return string.Join("、", parts.ToArray());
            }
        }

        private static string PowerSummary(Map map)
        {
            if (map.powerNetManager == null)
            {
                return "电力未知";
            }
            var nets = map.powerNetManager.AllNetsListForReading;
            if (nets == null || nets.Count == 0)
            {
                return "无电网";
            }
            float gain = 0f;
            float stored = 0f;
            foreach (PowerNet net in nets)
            {
                gain += net.CurrentEnergyGainRate();
                stored += net.CurrentStoredEnergy();
            }
            float watts = gain * 60000f;
            string direction = watts >= 0f ? "盈余 " : "缺口 ";
            return "电力" + direction + Math.Abs(watts).ToString("0", CultureInfo.InvariantCulture) + "W，储电 "
                + (stored / 60000f).ToString("0.#", CultureInfo.InvariantCulture) + "Wd";
        }

        private static string Shortages(Map map)
        {
            int components = 0;
            int medicine = 0;
            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing == null || thing.Destroyed || !thing.Spawned)
                {
                    continue;
                }
                if (thing.def.defName == "ComponentIndustrial" || thing.def.defName == "ComponentSpacer")
                {
                    components += thing.stackCount;
                }
                else if (thing.def.IsMedicine)
                {
                    medicine += thing.stackCount;
                }
            }
            var list = new List<string>();
            if (components < 5) list.Add("缺零部件");
            if (medicine < 5) list.Add("缺医药");
            return string.Join("、", list.ToArray());
        }

        private static string SkillLabel(SkillDef def)
        {
            switch (def.defName)
            {
                case "Shooting": return "射击";
                case "Melee": return "格斗";
                case "Construction": return "建造";
                case "Mining": return "采矿";
                case "Cooking": return "烹饪";
                case "Plants": return "种植";
                case "Animals": return "驯兽";
                case "Medicine": return "医疗";
                case "Crafting": return "制作";
                case "Artistic": return "艺术";
                case "Intellectual": return "智识";
                case "Social": return "社交";
                default: return def.label;
            }
        }

        private static string JobLabel(JobDef def)
        {
            switch (def.defName)
            {
                case "Goto": return "移动";
                case "GotoWander": return "游荡";
                case "Wait_Wander": return "站立";
                case "StandAndStare": return "站立";
                case "Mine": return "采矿";
                case "HaulToCell": return "搬运";
                case "HaulToContainer": return "搬运";
                case "DoBill": return "制作";
                case "Research": return "研究";
                case "Construct": return "建造";
                case "Cook": return "烹饪";
                case "PlantSeed": return "播种";
                case "Harvest": return "收获";
                case "Hunt": return "狩猎";
                case "Clean": return "清洁";
                case "TendPatient": return "治疗";
                case "DoctorTendToSelf": return "自疗";
                case "Wait": return "等待";
                case "Wait_Combat": return "战斗待命";
                case "Rest": return "休息";
                case "LayDown": return "休息";
                case "Ingest": return "进食";
                case "Eat": return "进食";
                case "Repair": return "维修";
                case "Flick": return "开关";
                default: return def.label ?? def.defName;
            }
        }
    }
}
