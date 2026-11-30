using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("FarmCraftMenu", "rustkibitka", "0.2.0")]
    [Description("Native-style CUI craft menu (/craft): vanilla catalog, scroll grid, skins, queue. Optional BlockVanillaUserCraft.")]
    public class FarmCraftMenu : RustPlugin
    {
        private const string PermUse = "farmcraftmenu.use";
        private const string PermBypass = "farmcraftmenu.bypass";
        private const string FavKey = "__fav__";
        private const string LangDataFile = "FarmCraftMenu_uk";

        private const string UiRoot = "FCM.Root";
        private const string UiMain = "FCM.Main";
        private const string UiCats = "FCM.Cats";
        private const string UiGrid = "FCM.Grid";
        private const string UiGridScroll = "FCM.Grid.Scroll";
        private const string UiSearch = "FCM.Search";
        private const string UiQueue = "FCM.Queue";
        private const string UiDetail = "FCM.Detail";
        private const string UiSel = "FCM.Sel";
        private const string CellPrefix = "FCM.Cell.";
        private const string StarPrefix = "FCM.Star.";

        // Reference pixels (CUI canvas is 1280x720); all rects are measured from the top-left of their parent.
        private const float MainW = 1126f;
        private const float MainH = 554f;
        private const float LeftW = 562f;
        private const float RightX = 568f;
        private const float RightW = 558f;
        private const float CatsW = 140f;
        private const float CatsH = 474f;
        private const float GridX = 144f;
        private const float GridW = 418f;
        private const float GridH = 440f;
        private const float SearchY = 444f;
        private const float SearchH = 30f;
        private const float QueueY = 480f;
        private const float QueueH = 74f;
        private const float HeaderH = 228f;
        private const float SkinsY = 232f;
        private const float SkinsH = 118f;
        private const float IngY = 354f;
        private const float IngH = 154f;
        private const float CtrlY = 512f;
        private const float CtrlH = 42f;

        private const string ColBackdrop = "0.03 0.03 0.03 0.55";
        private const string ColFrame = "0.09 0.09 0.08 0.6";
        private const string ColSection = "0.2 0.2 0.18 0.55";
        private const string ColCell = "0.33 0.33 0.31 0.42";
        private const string ColRow = "0.32 0.32 0.3 0.3";
        private const string ColRowAlt = "0.32 0.32 0.3 0.14";
        private const string ColBlue = "0.17 0.42 0.64 0.95";
        private const string ColBlueEdge = "0.29 0.6 0.86 1";
        private const string ColBlueTint = "0.17 0.42 0.64 0.22";
        private const string ColText = "0.87 0.84 0.8 1";
        private const string ColDim = "0.62 0.6 0.56 1";
        private const string ColFaint = "0.87 0.84 0.8 0.07";
        private const string ColRed = "0.86 0.36 0.3 1";
        private const string ColWarnBox = "0.55 0.32 0.12 0.35";
        private const string ColGreen = "0.38 0.47 0.22 0.95";
        private const string ColGreenText = "0.72 0.88 0.45 1";
        private const string ColDisabled = "0.3 0.3 0.28 0.6";
        private const string ColBtn = "0.36 0.36 0.34 0.55";
        private const string ColStar = "1 0.82 0.3 1";
        private const string FontBold = "robotocondensed-bold.ttf";
        private const string FontReg = "robotocondensed-regular.ttf";
        private const string BlurMat = "assets/content/ui/uibackgroundblur-ingamemenu.mat";

        private ConfigData _config;
        private StoredData _data;
        private Dictionary<string, string[]> _uk = new Dictionary<string, string[]>();

        private readonly List<ItemBlueprint> _allBps = new List<ItemBlueprint>();
        private readonly Dictionary<int, ItemBlueprint> _bpById = new Dictionary<int, ItemBlueprint>();
        private readonly Dictionary<string, List<ItemBlueprint>> _byCategory = new Dictionary<string, List<ItemBlueprint>>();
        private readonly List<string> _categoryOrder = new List<string>();

        private readonly Dictionary<ulong, UiState> _ui = new Dictionary<ulong, UiState>();
        private readonly HashSet<ulong> _open = new HashSet<ulong>();
        private readonly Dictionary<ulong, List<CraftJob>> _queues = new Dictionary<ulong, List<CraftJob>>();
        private readonly Dictionary<ulong, Timer> _queueTimers = new Dictionary<ulong, Timer>();

        private class ConfigData
        {
            public bool Enabled = true;
            public string ChatCommand = "craft";
            public int GridColumns = 5;
            public int MaxCraftAmount = 99;
            public int SearchResultLimit = 150;
            public bool UseUkrainianNames = true;
            public bool BlockVanillaUserCraft = false;
            public float MaxQueueSeconds = 600f;
        }

        private class StoredData
        {
            public Dictionary<string, List<int>> Favorites = new Dictionary<string, List<int>>();
        }

        private class UiState
        {
            public string Category = FavKey;
            public int SelectedItemId;
            public int CraftCount = 1;
            public ulong SkinId;
            public string Search = string.Empty;
            public string QueueSig = string.Empty;
        }

        private class CraftJob
        {
            public int ItemId;
            public ulong SkinId;
            public int ProduceAmount;
            public float Remaining;
            public float Total;
            public List<ItemAmountSnapshot> Refund = new List<ItemAmountSnapshot>();
        }

        private class ItemAmountSnapshot
        {
            public int ItemId;
            public int Amount;
        }

        private struct SkinEntry
        {
            public ulong SkinId;
            public string Name;
        }

        #region Lifecycle

        protected override void LoadDefaultConfig()
        {
            _config = new ConfigData();
            SaveConfig();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try { _config = Config.ReadObject<ConfigData>() ?? new ConfigData(); }
            catch
            {
                PrintWarning("Config broken — defaults.");
                _config = new ConfigData();
            }
            _config.GridColumns = Mathf.Clamp(_config.GridColumns, 3, 8);
            if (_config.MaxCraftAmount < 1) _config.MaxCraftAmount = 99;
            if (_config.SearchResultLimit < 10) _config.SearchResultLimit = 150;
            if (string.IsNullOrEmpty(_config.ChatCommand)) _config.ChatCommand = "craft";
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermUse, this);
            permission.RegisterPermission(PermBypass, this);
            _data = Interface.Oxide.DataFileSystem.ReadObject<StoredData>(Name) ?? new StoredData();
            if (_data.Favorites == null) _data.Favorites = new Dictionary<string, List<int>>();
            LoadUkrainianNames();

            cmd.AddChatCommand(_config.ChatCommand, this, nameof(CmdCraft));
            cmd.AddChatCommand("craftmenu", this, nameof(CmdCraft));
            cmd.AddConsoleCommand("farmcraftmenu.close", this, nameof(CmdClose));
            cmd.AddConsoleCommand("farmcraftmenu.cat", this, nameof(CmdCat));
            cmd.AddConsoleCommand("farmcraftmenu.select", this, nameof(CmdSelect));
            cmd.AddConsoleCommand("farmcraftmenu.craft", this, nameof(CmdCraftConsole));
            cmd.AddConsoleCommand("farmcraftmenu.qty", this, nameof(CmdQty));
            cmd.AddConsoleCommand("farmcraftmenu.fav", this, nameof(CmdFav));
            cmd.AddConsoleCommand("farmcraftmenu.search", this, nameof(CmdSearch));
            cmd.AddConsoleCommand("farmcraftmenu.cancel", this, nameof(CmdCancel));
            cmd.AddConsoleCommand("farmcraftmenu.skin", this, nameof(CmdSkin));
        }

        private void OnServerInitialized() => RebuildCatalog();

        private void Unload()
        {
            foreach (var kv in _queueTimers)
                kv.Value?.Destroy();
            _queueTimers.Clear();

            foreach (BasePlayer player in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(player, UiRoot);
            _open.Clear();

            SaveData();
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player != null) _open.Remove(player.userID);
        }

        private void SaveData() => Interface.Oxide.DataFileSystem.WriteObject(Name, _data);

        private void LoadUkrainianNames()
        {
            try
            {
                _uk = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, string[]>>(LangDataFile)
                      ?? new Dictionary<string, string[]>();
            }
            catch (Exception ex)
            {
                PrintWarning("Cannot read " + LangDataFile + ".json: " + ex.Message);
                _uk = new Dictionary<string, string[]>();
            }
            if (_uk.Count == 0)
                PrintWarning(LangDataFile + ".json is empty or missing — English names will be used.");
        }

        #endregion

        #region Catalog

        private void RebuildCatalog()
        {
            _allBps.Clear();
            _bpById.Clear();
            _byCategory.Clear();
            _categoryOrder.Clear();

            if (ItemManager.bpList == null)
            {
                PrintWarning("ItemManager.bpList is null");
                return;
            }

            foreach (ItemBlueprint bp in ItemManager.bpList)
            {
                if (bp == null || !bp.userCraftable || bp.targetItem == null)
                    continue;
                if (bp.targetItem.hidden || _bpById.ContainsKey(bp.targetItem.itemid))
                    continue;
                _allBps.Add(bp);
                _bpById[bp.targetItem.itemid] = bp;
            }

            _allBps.Sort((a, b) => string.Compare(GetDisplayName(a.targetItem), GetDisplayName(b.targetItem), StringComparison.CurrentCultureIgnoreCase));

            foreach (ItemBlueprint bp in _allBps)
            {
                string key = CategoryKey(bp.targetItem.category);
                List<ItemBlueprint> list;
                if (!_byCategory.TryGetValue(key, out list))
                {
                    list = new List<ItemBlueprint>();
                    _byCategory[key] = list;
                }
                list.Add(bp);
            }

            foreach (string key in CategoryDisplayOrder())
            {
                if (_byCategory.ContainsKey(key) && _byCategory[key].Count > 0)
                    _categoryOrder.Add(key);
            }

            foreach (var kv in _byCategory)
            {
                if (!_categoryOrder.Contains(kv.Key) && kv.Value.Count > 0)
                    _categoryOrder.Add(kv.Key);
            }

            Puts("Catalog: " + _allBps.Count + " blueprints, " + _categoryOrder.Count + " categories, " + _uk.Count + " UA names.");
        }

        private static string CategoryKey(ItemCategory cat)
        {
            switch (cat)
            {
                case ItemCategory.Weapon: return "weapon";
                case ItemCategory.Construction: return "construction";
                case ItemCategory.Items: return "items";
                case ItemCategory.Resources: return "resources";
                case ItemCategory.Attire: return "attire";
                case ItemCategory.Tool: return "tool";
                case ItemCategory.Medical: return "medical";
                case ItemCategory.Ammunition: return "ammo";
                case ItemCategory.Traps: return "traps";
                case ItemCategory.Misc: return "misc";
                case ItemCategory.Common: return "common";
                case ItemCategory.Component: return "component";
                case ItemCategory.Electrical: return "electrical";
                case ItemCategory.Food: return "food";
                case ItemCategory.Fun: return "fun";
                default: return cat.ToString().ToLowerInvariant();
            }
        }

        private static string CategoryTitle(string key)
        {
            switch (key)
            {
                case FavKey: return "УЛЮБЛЕНЕ";
                case "common": return "ЗАГАЛЬНІ";
                case "construction": return "КОНСТРУКЦІЇ";
                case "items": return "ПРЕДМЕТИ";
                case "resources": return "РЕСУРСИ";
                case "attire": return "ОДЯГ";
                case "tool": return "ІНСТРУМЕНТИ";
                case "medical": return "МЕДИЦИНА";
                case "weapon": return "ЗБРОЯ";
                case "ammo": return "БОЄПРИПАСИ";
                case "traps": return "ПАСТКИ";
                case "electrical": return "ЕЛЕКТРИКА";
                case "food": return "ЇЖА";
                case "fun": return "РОЗВАГИ";
                case "component": return "КОМПОНЕНТИ";
                case "misc": return "РІЗНЕ";
                default: return key.ToUpperInvariant();
            }
        }

        private static string CategoryIcon(string key)
        {
            switch (key)
            {
                case FavKey: return "assets/icons/star.png";
                case "common": return "assets/icons/inventory.png";
                case "construction": return "assets/icons/construction.png";
                case "items": return "assets/icons/home.png";
                case "resources": return "assets/icons/resource.png";
                case "attire": return "assets/icons/clothing.png";
                case "tool": return "assets/icons/tools.png";
                case "medical": return "assets/icons/medical.png";
                case "weapon": return "assets/icons/weapon.png";
                case "ammo": return "assets/icons/ammunition.png";
                case "traps": return "assets/icons/traps.png";
                case "electrical": return "assets/icons/electric.png";
                case "food": return "assets/icons/fork_and_spoon.png";
                case "fun": return "assets/icons/joystick.png";
                case "component": return "assets/icons/gear.png";
                default: return "assets/icons/menu_dots.png";
            }
        }

        private static IEnumerable<string> CategoryDisplayOrder()
        {
            yield return "common";
            yield return "construction";
            yield return "items";
            yield return "resources";
            yield return "attire";
            yield return "tool";
            yield return "medical";
            yield return "weapon";
            yield return "ammo";
            yield return "traps";
            yield return "electrical";
            yield return "food";
            yield return "fun";
            yield return "component";
            yield return "misc";
        }

        private string[] GetUk(ItemDefinition def)
        {
            if (!_config.UseUkrainianNames || def == null) return null;
            string[] entry;
            return _uk.TryGetValue(def.shortname, out entry) ? entry : null;
        }

        private static string GetEnglishName(ItemDefinition def)
        {
            if (def == null) return "?";
            try
            {
                if (def.displayName != null && !string.IsNullOrEmpty(def.displayName.english))
                    return def.displayName.english;
            }
            catch { /* ignore */ }
            return def.shortname;
        }

        private string GetDisplayName(ItemDefinition def)
        {
            string[] uk = GetUk(def);
            if (uk != null && uk.Length > 0 && !string.IsNullOrEmpty(uk[0]))
                return uk[0];
            return GetEnglishName(def);
        }

        private string GetDescription(ItemDefinition def)
        {
            if (def == null) return string.Empty;
            string[] uk = GetUk(def);
            if (uk != null && uk.Length > 1 && !string.IsNullOrEmpty(uk[1]))
                return uk[1];
            try
            {
                if (def.displayDescription != null && !string.IsNullOrEmpty(def.displayDescription.english))
                    return def.displayDescription.english;
            }
            catch { /* ignore */ }
            return string.Empty;
        }

        private List<ItemBlueprint> GetCategoryList(BasePlayer player, string category)
        {
            if (category == FavKey)
            {
                HashSet<int> favs = GetFavorites(player);
                var list = new List<ItemBlueprint>();
                foreach (ItemBlueprint bp in _allBps)
                {
                    if (favs.Contains(bp.targetItem.itemid))
                        list.Add(bp);
                }
                return list;
            }

            List<ItemBlueprint> raw;
            return _byCategory.TryGetValue(category, out raw) && raw != null ? raw : new List<ItemBlueprint>();
        }

        private List<ItemBlueprint> GetVisibleList(BasePlayer player, UiState st)
        {
            if (string.IsNullOrEmpty(st.Search))
                return GetCategoryList(player, st.Category);

            string q = st.Search.Trim();
            var result = new List<ItemBlueprint>();
            foreach (ItemBlueprint bp in _allBps)
            {
                ItemDefinition def = bp.targetItem;
                if (GetDisplayName(def).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0
                    || GetEnglishName(def).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.shortname.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result.Add(bp);
                    if (result.Count >= _config.SearchResultLimit) break;
                }
            }
            return result;
        }

        private ItemBlueprint FindBp(int itemId)
        {
            ItemBlueprint bp;
            return _bpById.TryGetValue(itemId, out bp) ? bp : null;
        }

        private List<SkinEntry> GetOwnedSkins(BasePlayer player, ItemDefinition def)
        {
            var result = new List<SkinEntry>();
            if (player?.blueprints == null || def == null) return result;

            if (def.skins != null)
            {
                foreach (ItemSkinDirectory.Skin s in def.skins)
                {
                    if (s.id == 0) continue;
                    bool owned;
                    try { owned = player.blueprints.CheckSkinOwnership(s.id, player); }
                    catch { owned = false; }
                    if (!owned) continue;
                    ulong skin = ItemDefinition.FindSkin(def.itemid, s.id);
                    if (skin != 0UL) result.Add(new SkinEntry { SkinId = skin, Name = s.name });
                }
            }

            IPlayerItemDefinition[] approved = null;
            try { approved = def.skins2; } catch { /* steam inventory not ready */ }
            if (approved != null)
            {
                foreach (IPlayerItemDefinition p in approved)
                {
                    if (p == null || p.WorkshopId == 0UL) continue;
                    bool owned;
                    try { owned = player.blueprints.CheckSkinOwnership(p.DefinitionId, player); }
                    catch { owned = false; }
                    if (owned) result.Add(new SkinEntry { SkinId = p.WorkshopId, Name = p.Name });
                }
            }
            return result;
        }

        #endregion

        #region Favorites

        private HashSet<int> GetFavorites(BasePlayer player)
        {
            List<int> list;
            if (!_data.Favorites.TryGetValue(player.UserIDString, out list) || list == null)
                return new HashSet<int>();
            return new HashSet<int>(list);
        }

        private bool IsFavorite(BasePlayer player, int itemId) => GetFavorites(player).Contains(itemId);

        private bool ToggleFavorite(BasePlayer player, int itemId)
        {
            string key = player.UserIDString;
            List<int> list;
            if (!_data.Favorites.TryGetValue(key, out list) || list == null)
            {
                list = new List<int>();
                _data.Favorites[key] = list;
            }

            bool nowFav = !list.Contains(itemId);
            if (nowFav) list.Add(itemId);
            else list.Remove(itemId);
            SaveData();
            return nowFav;
        }

        #endregion

        #region Commands

        private void CmdCraft(BasePlayer player, string command, string[] args)
        {
            if (!_config.Enabled || player == null) return;
            if (!permission.UserHasPermission(player.UserIDString, PermUse) && !player.IsAdmin)
            {
                player.ChatMessage("Немає доступу до /" + _config.ChatCommand);
                return;
            }

            UiState st = GetState(player);
            if (args != null && args.Length > 0 && args[0].Equals("search", StringComparison.OrdinalIgnoreCase))
                st.Search = args.Length > 1 ? string.Join(" ", args.Skip(1).ToArray()) : string.Empty;

            OpenUi(player);
        }

        private bool IsOpen(BasePlayer player) => player != null && _open.Contains(player.userID);

        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player != null) CloseUi(player);
        }

        private void CmdCat(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            st.Category = arg.GetString(0, FavKey);
            st.Search = string.Empty;
            DrawCats(player, st);
            DrawSearch(player, st);
            DrawGrid(player, st);
        }

        private void CmdSelect(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            int itemId = arg.GetInt(0, 0);
            if (FindBp(itemId) == null) return;

            st.SelectedItemId = itemId;
            st.CraftCount = 1;
            st.SkinId = 0UL;

            CuiHelper.DestroyUi(player, UiSel);
            var ui = new CuiElementContainer();
            AddSelection(ui, CellPrefix + itemId);
            CuiHelper.AddUi(player, ui);
            DrawDetail(player, st);
        }

        private void CmdQty(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            int max = _config.MaxCraftAmount;
            string op = arg.GetString(0, "");
            if (op == "max")
            {
                ItemBlueprint bp = FindBp(st.SelectedItemId);
                st.CraftCount = bp != null ? Mathf.Clamp(MaxCraftable(player, bp), 1, max) : 1;
            }
            else if (op == "add")
                st.CraftCount = Mathf.Clamp(st.CraftCount + arg.GetInt(1, 1), 1, max);
            else if (op == "sub")
                st.CraftCount = Mathf.Clamp(st.CraftCount - arg.GetInt(1, 1), 1, max);
            else if (op == "set")
                st.CraftCount = Mathf.Clamp(arg.GetInt(1, st.CraftCount), 1, max);
            DrawDetail(player, st);
        }

        private void CmdSkin(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            ulong skin = arg.GetULong(0, 0UL);
            if (skin != 0UL)
            {
                ItemBlueprint bp = FindBp(st.SelectedItemId);
                if (bp == null || !GetOwnedSkins(player, bp.targetItem).Any(s => s.SkinId == skin))
                    skin = 0UL;
            }
            st.SkinId = skin;
            DrawDetail(player, st);
        }

        private void CmdFav(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            int itemId = arg.GetInt(0, 0);
            if (FindBp(itemId) == null) return;

            UiState st = GetState(player);
            bool nowFav = ToggleFavorite(player, itemId);
            DrawCats(player, st);
            DrawDetail(player, st);

            if (st.Category == FavKey && string.IsNullOrEmpty(st.Search))
            {
                DrawGrid(player, st);
                return;
            }

            CuiHelper.DestroyUi(player, StarPrefix + itemId);
            if (nowFav)
            {
                var ui = new CuiElementContainer();
                AddStar(ui, CellPrefix + itemId, itemId);
                CuiHelper.AddUi(player, ui);
            }
        }

        private void CmdSearch(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            string q = arg.Args != null && arg.Args.Length > 0 ? string.Join(" ", arg.Args).Trim() : string.Empty;
            if (q.Length > 32) q = q.Substring(0, 32);
            st.Search = q;
            DrawSearch(player, st);
            DrawGrid(player, st);
        }

        private void CmdCraftConsole(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            ItemBlueprint bp = FindBp(st.SelectedItemId);
            if (bp == null)
            {
                player.ChatMessage("[Craft] Предмет не вибрано.");
                return;
            }
            if (TryEnqueueCraft(player, bp, st.CraftCount, st.SkinId))
            {
                DrawQueue(player, st);
                DrawDetail(player, st);
            }
        }

        private void CmdCancel(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            CancelJob(player, arg.GetInt(0, 0));
            UiState st = GetState(player);
            DrawQueue(player, st);
            DrawDetail(player, st);
        }

        private UiState GetState(BasePlayer player)
        {
            UiState st;
            if (!_ui.TryGetValue(player.userID, out st) || st == null)
            {
                st = new UiState { Category = _categoryOrder.Count > 0 ? _categoryOrder[0] : FavKey };
                _ui[player.userID] = st;
            }
            return st;
        }

        #endregion

        #region Craft / queue

        private int GetWorkbenchLevel(BasePlayer player)
        {
            if (player == null) return 0;
            try { return Mathf.RoundToInt(player.currentCraftLevel); }
            catch { return 0; }
        }

        private bool HasBlueprint(BasePlayer player, ItemDefinition def)
        {
            if (player?.blueprints == null || def == null) return false;
            try { return player.blueprints.HasUnlocked(def); }
            catch { return true; }
        }

        private int CountHave(BasePlayer player, ItemDefinition def)
        {
            if (player?.inventory == null || def == null) return 0;
            return player.inventory.GetAmount(def.itemid);
        }

        private int MaxCraftable(BasePlayer player, ItemBlueprint bp)
        {
            int max = _config.MaxCraftAmount;
            if (bp?.ingredients == null || bp.ingredients.Count == 0) return max;
            foreach (ItemAmount ia in bp.ingredients)
            {
                if (ia?.itemDef == null || ia.amount <= 0) continue;
                int can = Mathf.FloorToInt(CountHave(player, ia.itemDef) / ia.amount);
                if (can < max) max = can;
            }
            return Mathf.Max(0, max);
        }

        private bool TryEnqueueCraft(BasePlayer player, ItemBlueprint bp, int count, ulong skinId)
        {
            if (!_config.Enabled || player == null || bp?.targetItem == null) return false;
            count = Mathf.Clamp(count, 1, _config.MaxCraftAmount);

            if (!HasBlueprint(player, bp.targetItem))
            {
                player.ChatMessage("[Craft] Немає креслення: " + GetDisplayName(bp.targetItem));
                return false;
            }

            int wbNeed = bp.workbenchLevelRequired;
            int wbHave = GetWorkbenchLevel(player);
            if (wbNeed > 0 && wbHave < wbNeed)
            {
                player.ChatMessage("[Craft] Потрібен верстак рівня " + wbNeed + " (зараз " + wbHave + ").");
                return false;
            }

            if (MaxCraftable(player, bp) < count)
            {
                player.ChatMessage("[Craft] Недостатньо ресурсів.");
                return false;
            }

            float timeEach = Mathf.Max(0.1f, bp.time);
            List<CraftJob> queue = GetQueue(player);
            float queued = queue.Sum(j => j.Remaining);
            if (_config.MaxQueueSeconds > 0f && queued + timeEach * count > _config.MaxQueueSeconds)
            {
                player.ChatMessage("[Craft] Черга заповнена.");
                return false;
            }

            var refund = new List<ItemAmountSnapshot>();
            foreach (ItemAmount ia in bp.ingredients)
            {
                if (ia?.itemDef == null) continue;
                int need = Mathf.CeilToInt(ia.amount) * count;
                int taken = player.inventory.Take(null, ia.itemDef.itemid, need);
                if (taken < need)
                {
                    foreach (var snap in refund)
                        GiveOrDrop(player, snap.ItemId, snap.Amount, 0UL);
                    if (taken > 0) GiveOrDrop(player, ia.itemDef.itemid, taken, 0UL);
                    player.ChatMessage("[Craft] Не вдалося забрати інгредієнти.");
                    return false;
                }
                refund.Add(new ItemAmountSnapshot { ItemId = ia.itemDef.itemid, Amount = need });
            }

            int produceEach = bp.amountToCreate > 0 ? bp.amountToCreate : 1;
            queue.Add(new CraftJob
            {
                ItemId = bp.targetItem.itemid,
                SkinId = skinId,
                ProduceAmount = produceEach * count,
                Remaining = timeEach * count,
                Total = timeEach * count,
                Refund = refund
            });
            EnsureQueueTicker(player);
            return true;
        }

        private List<CraftJob> GetQueue(BasePlayer player)
        {
            List<CraftJob> q;
            if (!_queues.TryGetValue(player.userID, out q) || q == null)
            {
                q = new List<CraftJob>();
                _queues[player.userID] = q;
            }
            return q;
        }

        private void EnsureQueueTicker(BasePlayer player)
        {
            Timer existing;
            if (_queueTimers.TryGetValue(player.userID, out existing) && existing != null && !existing.Destroyed)
                return;

            ulong id = player.userID;
            _queueTimers[id] = timer.Every(0.5f, () =>
            {
                BasePlayer p = BasePlayer.FindByID(id);
                if (p == null || p.IsDestroyed)
                {
                    StopTicker(id);
                    return;
                }
                TickQueue(p);
            });
        }

        private void StopTicker(ulong id)
        {
            Timer t;
            if (_queueTimers.TryGetValue(id, out t))
            {
                t?.Destroy();
                _queueTimers.Remove(id);
            }
        }

        private void TickQueue(BasePlayer player)
        {
            List<CraftJob> q = GetQueue(player);
            if (q.Count == 0)
            {
                StopTicker(player.userID);
                return;
            }

            CraftJob job = q[0];
            job.Remaining -= 0.5f;
            if (job.Remaining > 0f)
            {
                if (IsOpen(player))
                {
                    UiState st = GetState(player);
                    if (QueueSignature(q) != st.QueueSig)
                        DrawQueue(player, st);
                }
                return;
            }

            GiveOrDrop(player, job.ItemId, job.ProduceAmount, job.SkinId);
            q.RemoveAt(0);
            if (IsOpen(player))
            {
                UiState st = GetState(player);
                DrawQueue(player, st);
                DrawDetail(player, st);
            }

            if (q.Count == 0)
                StopTicker(player.userID);
        }

        private static string QueueSignature(List<CraftJob> q)
        {
            if (q.Count == 0) return string.Empty;
            return q.Count + ":" + q[0].ItemId + ":" + Mathf.CeilToInt(q[0].Remaining);
        }

        private void CancelJob(BasePlayer player, int index)
        {
            List<CraftJob> q = GetQueue(player);
            if (index < 0 || index >= q.Count) return;
            CraftJob job = q[index];
            float frac = job.Total > 0.01f ? Mathf.Clamp01(job.Remaining / job.Total) : 1f;
            foreach (var snap in job.Refund)
            {
                int give = Mathf.FloorToInt(snap.Amount * frac);
                if (give > 0) GiveOrDrop(player, snap.ItemId, give, 0UL);
            }
            q.RemoveAt(index);
        }

        private void GiveOrDrop(BasePlayer player, int itemId, int amount, ulong skinId)
        {
            Item item = ItemManager.CreateByItemID(itemId, amount, skinId);
            if (item == null)
            {
                player.ChatMessage("[Craft] Помилка видачі предмета.");
                return;
            }
            if (!player.inventory.GiveItem(item))
                item.Drop(player.GetDropPosition(), player.GetDropVelocity());
        }

        #endregion

        #region Vanilla Q kill-switch

        private object CanCraft(ItemCrafter itemCrafter, ItemBlueprint bp, int amount, bool free)
        {
            if (!_config.Enabled || !_config.BlockVanillaUserCraft)
                return null;
            BasePlayer player = itemCrafter?.owner;
            if (player == null) return null;
            if (permission.UserHasPermission(player.UserIDString, PermBypass) || player.IsAdmin)
                return null;
            player.ChatMessage("[Craft] Ванільний Q вимкнено — використай /" + _config.ChatCommand);
            return false;
        }

        private object OnItemCraft(ItemCraftTask task, BasePlayer owner, Item fromTempBlueprint)
        {
            if (!_config.Enabled || !_config.BlockVanillaUserCraft)
                return null;
            if (owner == null) return null;
            if (permission.UserHasPermission(owner.UserIDString, PermBypass) || owner.IsAdmin)
                return null;
            return false;
        }

        #endregion

        #region UI primitives

        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static CuiRectTransformComponent TL(float x, float y, float w, float h)
        {
            return new CuiRectTransformComponent
            {
                AnchorMin = "0 1",
                AnchorMax = "0 1",
                OffsetMin = F(x) + " " + F(-(y + h)),
                OffsetMax = F(x + w) + " " + F(-y)
            };
        }

        private static CuiRectTransformComponent Inset(float pad)
        {
            return new CuiRectTransformComponent
            {
                AnchorMin = "0 0",
                AnchorMax = "1 1",
                OffsetMin = F(pad) + " " + F(pad),
                OffsetMax = F(-pad) + " " + F(-pad)
            };
        }

        private static CuiRectTransformComponent Corner(float x, float y, float size, bool right, bool top)
        {
            string ax = right ? "1" : "0";
            string ay = top ? "1" : "0";
            float x0 = right ? -(x + size) : x;
            float y0 = top ? -(y + size) : y;
            return new CuiRectTransformComponent
            {
                AnchorMin = ax + " " + ay,
                AnchorMax = ax + " " + ay,
                OffsetMin = F(x0) + " " + F(y0),
                OffsetMax = F(x0 + size) + " " + F(y0 + size)
            };
        }

        private static string Panel(CuiElementContainer ui, string parent, string name, string color, CuiRectTransformComponent rt, string material = null)
        {
            var img = new CuiImageComponent { Color = color };
            if (material != null) img.Material = material;
            name = name ?? CuiHelper.GetGuid();
            ui.Add(new CuiElement { Parent = parent, Name = name, Components = { img, rt } });
            return name;
        }

        private static void Sprite(CuiElementContainer ui, string parent, string sprite, string color, CuiRectTransformComponent rt)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = CuiHelper.GetGuid(),
                Components = { new CuiImageComponent { Sprite = sprite, Color = color }, rt }
            });
        }

        private static void Icon(CuiElementContainer ui, string parent, int itemId, ulong skin, CuiRectTransformComponent rt, string color = "1 1 1 1")
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = CuiHelper.GetGuid(),
                Components = { new CuiImageComponent { ItemId = itemId, SkinId = skin, Color = color }, rt }
            });
        }

        private static void Label(CuiElementContainer ui, string parent, string text, int size, string font, TextAnchor align, string color, CuiRectTransformComponent rt, string name = null)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = name ?? CuiHelper.GetGuid(),
                Components =
                {
                    new CuiTextComponent { Text = text ?? string.Empty, FontSize = size, Font = font, Align = align, Color = color },
                    rt
                }
            });
        }

        private static string Button(CuiElementContainer ui, string parent, string name, string color, string command, CuiRectTransformComponent rt)
        {
            name = name ?? CuiHelper.GetGuid();
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = name,
                Components = { new CuiButtonComponent { Color = color, Command = command }, rt }
            });
            return name;
        }

        private static void Outline(CuiElementContainer ui, string parent, string color, float t)
        {
            string tt = F(t);
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 0", OffsetMin = "0 0", OffsetMax = "0 " + tt });
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 1", AnchorMax = "1 1", OffsetMin = "0 -" + tt, OffsetMax = "0 0" });
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "0 1", OffsetMin = "0 0", OffsetMax = tt + " 0" });
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "1 0", AnchorMax = "1 1", OffsetMin = "-" + tt + " 0", OffsetMax = "0 0" });
        }

        private static CuiScrollbar Scrollbar()
        {
            return new CuiScrollbar
            {
                Size = 5f,
                AutoHide = true,
                HandleColor = "0.6 0.58 0.55 0.6",
                HighlightColor = "0.75 0.73 0.7 0.8",
                PressedColor = "0.85 0.83 0.8 0.9",
                TrackColor = "0 0 0 0.15"
            };
        }

        private static void AddSelection(CuiElementContainer ui, string cellName)
        {
            Panel(ui, cellName, UiSel, ColBlueTint, Inset(0));
            Outline(ui, UiSel, ColBlueEdge, 2f);
        }

        private static void AddStar(CuiElementContainer ui, string cellName, int itemId)
        {
            ui.Add(new CuiElement
            {
                Parent = cellName,
                Name = StarPrefix + itemId,
                Components = { new CuiImageComponent { Sprite = "assets/icons/star.png", Color = ColStar }, Corner(4f, 4f, 13f, false, true) }
            });
        }

        private static string Seconds(float s)
        {
            return (s >= 10f || Mathf.Approximately(s, Mathf.Round(s)) ? Mathf.RoundToInt(s).ToString() : s.ToString("0.#", CultureInfo.InvariantCulture));
        }

        #endregion

        #region UI

        private void CloseUi(BasePlayer player)
        {
            if (player == null) return;
            CuiHelper.DestroyUi(player, UiRoot);
            _open.Remove(player.userID);
        }

        private void OpenUi(BasePlayer player)
        {
            if (player == null || !_config.Enabled) return;
            UiState st = GetState(player);

            if (st.SelectedItemId == 0 || FindBp(st.SelectedItemId) == null)
            {
                List<ItemBlueprint> list = GetVisibleList(player, st);
                st.SelectedItemId = list.Count > 0 ? list[0].targetItem.itemid : 0;
                st.SkinId = 0UL;
            }

            CuiHelper.DestroyUi(player, UiRoot);
            var ui = new CuiElementContainer();

            ui.Add(new CuiElement
            {
                Parent = "Overlay",
                Name = UiRoot,
                Components =
                {
                    new CuiImageComponent { Color = ColBackdrop, Material = BlurMat },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" },
                    new CuiNeedsCursorComponent()
                }
            });

            ui.Add(new CuiElement
            {
                Parent = UiRoot,
                Name = UiMain,
                Components =
                {
                    new CuiImageComponent { Color = "0 0 0 0" },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0.5 0.5",
                        AnchorMax = "0.5 0.5",
                        OffsetMin = F(-MainW / 2f) + " -244",
                        OffsetMax = F(MainW / 2f) + " 310"
                    }
                }
            });

            Panel(ui, UiMain, null, ColFrame, new CuiRectTransformComponent
            {
                AnchorMin = "0 0",
                AnchorMax = "1 1",
                OffsetMin = "-8 -8",
                OffsetMax = "8 8"
            });

            CuiHelper.AddUi(player, ui);
            _open.Add(player.userID);

            DrawCats(player, st);
            DrawGrid(player, st);
            DrawSearch(player, st);
            DrawQueue(player, st);
            DrawDetail(player, st);
        }

        private void DrawCats(BasePlayer player, UiState st)
        {
            CuiHelper.DestroyUi(player, UiCats);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, UiCats, ColSection, TL(0f, 0f, CatsW, CatsH));

            var keys = new List<string> { FavKey };
            keys.AddRange(_categoryOrder);
            const float pad = 4f;
            const float gap = 2f;
            float rowH = Mathf.Min(30f, (CatsH - pad * 2f - gap * (keys.Count - 1)) / keys.Count);
            bool searching = !string.IsNullOrEmpty(st.Search);

            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                int count = key == FavKey ? GetFavorites(player).Count : _byCategory[key].Count;
                bool sel = !searching && st.Category == key;
                string row = Button(ui, UiCats, UiCats + "." + i, sel ? ColBlue : "0 0 0 0", "farmcraftmenu.cat " + key,
                    TL(pad, pad + i * (rowH + gap), CatsW - pad * 2f, rowH));
                float iconSize = Mathf.Min(16f, rowH - 8f);
                Sprite(ui, row, CategoryIcon(key), sel ? ColText : ColDim, TL(6f, (rowH - iconSize) / 2f, iconSize, iconSize));
                Label(ui, row, CategoryTitle(key), 11, FontBold, TextAnchor.MiddleLeft, sel ? ColText : ColDim, TL(28f, 0f, 80f, rowH));
                Label(ui, row, count.ToString(), 11, FontReg, TextAnchor.MiddleRight, sel ? ColText : ColDim, TL(96f, 0f, 30f, rowH));
            }

            CuiHelper.AddUi(player, ui);
        }

        private void DrawGrid(BasePlayer player, UiState st)
        {
            CuiHelper.DestroyUi(player, UiGrid);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, UiGrid, ColSection, TL(GridX, 0f, GridW, GridH));

            List<ItemBlueprint> list = GetVisibleList(player, st);
            int cols = _config.GridColumns;
            const float pad = 6f;
            const float gap = 6f;
            const float bar = 10f;
            float viewW = GridW - pad * 2f;
            float viewH = GridH - pad * 2f;
            float cell = (viewW - bar - gap * (cols - 1)) / cols;
            int rows = Mathf.CeilToInt(list.Count / (float)cols);
            float contentH = Mathf.Max(viewH, rows * (cell + gap) - gap);

            ui.Add(new CuiElement
            {
                Parent = UiGrid,
                Name = UiGridScroll,
                Components =
                {
                    new CuiScrollViewComponent
                    {
                        Vertical = true,
                        Horizontal = false,
                        MovementType = UnityEngine.UI.ScrollRect.MovementType.Clamped,
                        Inertia = true,
                        DecelerationRate = 0.15f,
                        ScrollSensitivity = 30f,
                        ContentTransform = new CuiRectTransform
                        {
                            AnchorMin = "0 1",
                            AnchorMax = "1 1",
                            OffsetMin = "0 " + F(-contentH),
                            OffsetMax = "0 0"
                        },
                        VerticalScrollbar = Scrollbar()
                    },
                    Inset(pad)
                }
            });

            if (list.Count == 0)
            {
                string empty = string.IsNullOrEmpty(st.Search)
                    ? (st.Category == FavKey ? "Немає улюблених предметів" : "Порожньо")
                    : "Нічого не знайдено";
                Label(ui, UiGrid, empty, 14, FontReg, TextAnchor.MiddleCenter, ColDim, Inset(0f));
            }

            HashSet<int> favs = GetFavorites(player);
            for (int i = 0; i < list.Count; i++)
            {
                ItemDefinition def = list[i].targetItem;
                int id = def.itemid;
                float x = (i % cols) * (cell + gap);
                float y = (i / cols) * (cell + gap);
                bool locked = !HasBlueprint(player, def);

                string name = Button(ui, UiGridScroll, CellPrefix + id, ColCell, "farmcraftmenu.select " + id, TL(x, y, cell, cell));
                Icon(ui, name, id, 0UL, Inset(cell * 0.1f), locked ? "1 1 1 0.3" : "1 1 1 1");
                if (locked)
                    Sprite(ui, name, "assets/icons/bp-lock.png", ColDim, Corner(4f, 4f, 14f, true, true));
                if (list[i].amountToCreate > 1)
                    Label(ui, name, "x" + list[i].amountToCreate, 10, FontBold, TextAnchor.LowerRight, ColDim, Inset(4f));
                if (favs.Contains(id))
                    AddStar(ui, name, id);
                if (id == st.SelectedItemId)
                    AddSelection(ui, name);
            }

            CuiHelper.AddUi(player, ui);
        }

        private void DrawSearch(BasePlayer player, UiState st)
        {
            CuiHelper.DestroyUi(player, UiSearch);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, UiSearch, ColSection, TL(GridX, SearchY, GridW, SearchH));
            Sprite(ui, UiSearch, "assets/icons/examine.png", ColDim, TL(8f, 7f, 16f, 16f));

            bool has = !string.IsNullOrEmpty(st.Search);
            if (!has)
                Label(ui, UiSearch, "ПОШУК", 12, FontBold, TextAnchor.MiddleRight, ColDim, TL(GridW - 130f, 0f, 120f, SearchH));

            ui.Add(new CuiElement
            {
                Parent = UiSearch,
                Name = UiSearch + ".In",
                Components =
                {
                    new CuiInputFieldComponent
                    {
                        Text = st.Search ?? string.Empty,
                        FontSize = 13,
                        Font = FontReg,
                        Align = TextAnchor.MiddleLeft,
                        Color = ColText,
                        CharsLimit = 32,
                        Command = "farmcraftmenu.search",
                        NeedsKeyboard = true
                    },
                    TL(30f, 0f, GridW - 30f - (has ? 34f : 140f), SearchH)
                }
            });

            if (has)
            {
                string clear = Button(ui, UiSearch, null, ColBtn, "farmcraftmenu.search", TL(GridW - 28f, 4f, 22f, 22f));
                Sprite(ui, clear, "assets/icons/close.png", ColText, Inset(5f));
            }

            CuiHelper.AddUi(player, ui);
        }

        private void DrawQueue(BasePlayer player, UiState st)
        {
            CuiHelper.DestroyUi(player, UiQueue);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, UiQueue, ColSection, TL(0f, QueueY, LeftW, QueueH));
            Label(ui, UiQueue, "ЧЕРГА ВИГОТОВЛЕННЯ", 30, FontBold, TextAnchor.MiddleCenter, ColFaint, Inset(0f));

            List<CraftJob> q = GetQueue(player);
            const float tile = 60f;
            const float gap = 6f;
            int maxTiles = Mathf.FloorToInt((LeftW - gap) / (tile + gap));
            for (int i = 0; i < q.Count && i < maxTiles; i++)
            {
                CraftJob job = q[i];
                string t = Button(ui, UiQueue, null, ColCell, "farmcraftmenu.cancel " + i, TL(gap + i * (tile + gap), 7f, tile, tile));
                Icon(ui, t, job.ItemId, job.SkinId, Inset(7f));
                Label(ui, t, Seconds(Mathf.Max(0f, job.Remaining)) + "с", 11, FontBold, TextAnchor.UpperLeft, ColText, Inset(3f));
                Label(ui, t, "x" + job.ProduceAmount, 11, FontBold, TextAnchor.LowerRight, ColText, Inset(3f));
                if (i == 0 && job.Total > 0.01f)
                {
                    float done = Mathf.Clamp01(1f - job.Remaining / job.Total);
                    Panel(ui, t, null, ColBlueEdge, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = F(done) + " 0", OffsetMin = "0 0", OffsetMax = "0 3" });
                }
            }
            if (q.Count > maxTiles)
                Label(ui, UiQueue, "+" + (q.Count - maxTiles), 14, FontBold, TextAnchor.MiddleRight, ColDim, TL(LeftW - 40f, 0f, 34f, QueueH));

            st.QueueSig = QueueSignature(q);
            CuiHelper.AddUi(player, ui);
        }

        private void DrawDetail(BasePlayer player, UiState st)
        {
            CuiHelper.DestroyUi(player, UiDetail);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, UiDetail, "0 0 0 0", TL(RightX, 0f, RightW, MainH));

            ItemBlueprint bp = FindBp(st.SelectedItemId);
            if (bp?.targetItem == null)
            {
                Panel(ui, UiDetail, null, ColSection, Inset(0f));
                Label(ui, UiDetail, "Обери предмет", 18, FontBold, TextAnchor.MiddleCenter, ColDim, Inset(0f));
                CloseButton(ui, UiDetail);
                CuiHelper.AddUi(player, ui);
                return;
            }

            ItemDefinition def = bp.targetItem;
            DrawHeader(ui, player, st, bp);
            DrawSkins(ui, player, st, def);
            DrawIngredients(ui, player, st, bp);
            DrawControls(ui, player, st, bp);
            CuiHelper.AddUi(player, ui);
        }

        private void CloseButton(CuiElementContainer ui, string parent)
        {
            string close = Button(ui, parent, null, ColBtn, "farmcraftmenu.close", TL(RightW - 36f, 10f, 26f, 26f));
            Sprite(ui, close, "assets/icons/close.png", ColText, Inset(6f));
        }

        private void DrawHeader(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp)
        {
            ItemDefinition def = bp.targetItem;
            string h = Panel(ui, UiDetail, UiDetail + ".H", ColSection, TL(0f, 0f, RightW, HeaderH));

            string iconBox = Panel(ui, h, null, ColCell, TL(12f, 12f, 104f, 104f));
            Icon(ui, iconBox, def.itemid, st.SkinId, Inset(8f));

            Label(ui, h, GetDisplayName(def).ToUpper(), 22, FontBold, TextAnchor.MiddleLeft, ColText, TL(128f, 10f, RightW - 280f, 36f));

            bool fav = IsFavorite(player, def.itemid);
            string favBtn = Button(ui, h, null, fav ? "0.45 0.38 0.14 0.7" : ColBtn, "farmcraftmenu.fav " + def.itemid, TL(RightW - 146f, 10f, 104f, 26f));
            Sprite(ui, favBtn, "assets/icons/star.png", fav ? ColStar : ColDim, TL(6f, 5f, 16f, 16f));
            Label(ui, favBtn, "УЛЮБЛЕНЕ", 11, FontBold, TextAnchor.MiddleLeft, fav ? ColText : ColDim, TL(26f, 0f, 76f, 26f));
            CloseButton(ui, h);

            string timeBox = Panel(ui, h, null, ColRow, TL(128f, 52f, 100f, 26f));
            Sprite(ui, timeBox, "assets/icons/stopwatch.png", ColDim, TL(6f, 5f, 16f, 16f));
            Label(ui, timeBox, Seconds(bp.time) + " СЕК", 13, FontBold, TextAnchor.MiddleLeft, ColText, TL(28f, 0f, 70f, 26f));

            string amountBox = Panel(ui, h, null, ColRow, TL(234f, 52f, 64f, 26f));
            Label(ui, amountBox, "+" + (bp.amountToCreate > 0 ? bp.amountToCreate : 1), 13, FontBold, TextAnchor.MiddleCenter, ColText, Inset(0f));

            int wbNeed = bp.workbenchLevelRequired;
            int wbHave = GetWorkbenchLevel(player);
            if (wbNeed > 0)
            {
                string wbBox = Panel(ui, h, null, ColRow, TL(304f, 52f, 120f, 26f));
                Label(ui, wbBox, "ВЕРСТАК " + wbNeed, 13, FontBold, TextAnchor.MiddleCenter, wbHave >= wbNeed ? ColText : ColRed, Inset(0f));
            }

            string desc = GetDescription(def);
            if (desc.Length > 260) desc = desc.Substring(0, 257) + "...";
            Label(ui, h, desc, 12, FontReg, TextAnchor.UpperLeft, ColDim, TL(128f, 86f, RightW - 140f, 66f));

            bool locked = !HasBlueprint(player, def);
            bool wbLow = wbNeed > 0 && wbHave < wbNeed;
            string info;
            if (locked)
                info = "Креслення не вивчено. Вивчи його через стіл досліджень або верстак.";
            else if (wbLow)
                info = "Потрібен верстак " + wbNeed + " рівня поруч (зараз " + wbHave + ").";
            else
                info = "Креслення вивчено." + (wbNeed > 0 ? " Верстак " + wbNeed + " рівня поруч." : " Верстак не потрібен.");

            string infoBox = Panel(ui, h, null, locked || wbLow ? ColWarnBox : ColRow, TL(12f, 158f, RightW - 24f, 58f));
            Sprite(ui, infoBox, "assets/icons/info.png", ColDim, TL(10f, 6f, 14f, 14f));
            Label(ui, infoBox, "ІНФОРМАЦІЯ", 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(30f, 4f, 200f, 18f));
            Label(ui, infoBox, info, 12, FontReg, TextAnchor.UpperLeft, ColText, TL(10f, 24f, RightW - 44f, 32f));
        }

        private void DrawSkins(CuiElementContainer ui, BasePlayer player, UiState st, ItemDefinition def)
        {
            string s = Panel(ui, UiDetail, UiDetail + ".S", ColSection, TL(0f, SkinsY, RightW, SkinsH));
            Label(ui, s, "SKINS", 12, FontBold, TextAnchor.MiddleLeft, ColDim, TL(12f, 4f, 200f, 20f));

            var skins = new List<SkinEntry> { new SkinEntry { SkinId = 0UL, Name = "ЗА ЗАМОВЧУВАННЯМ" } };
            skins.AddRange(GetOwnedSkins(player, def));

            const float tile = 66f;
            const float gap = 10f;
            float viewW = RightW - 24f;
            float contentW = Mathf.Max(viewW, skins.Count * (tile + gap) - gap);
            string scroll = UiDetail + ".S.Scroll";
            ui.Add(new CuiElement
            {
                Parent = s,
                Name = scroll,
                Components =
                {
                    new CuiScrollViewComponent
                    {
                        Vertical = false,
                        Horizontal = true,
                        MovementType = UnityEngine.UI.ScrollRect.MovementType.Clamped,
                        ScrollSensitivity = 30f,
                        ContentTransform = new CuiRectTransform
                        {
                            AnchorMin = "0 0",
                            AnchorMax = "0 1",
                            OffsetMin = "0 0",
                            OffsetMax = F(contentW) + " 0"
                        },
                        HorizontalScrollbar = Scrollbar()
                    },
                    TL(12f, 26f, viewW, SkinsH - 30f)
                }
            });

            for (int i = 0; i < skins.Count; i++)
            {
                SkinEntry sk = skins[i];
                float x = i * (tile + gap);
                bool sel = sk.SkinId == st.SkinId;
                string t = Button(ui, scroll, null, ColCell, "farmcraftmenu.skin " + sk.SkinId, TL(x, 0f, tile, tile));
                Icon(ui, t, def.itemid, sk.SkinId, Inset(6f));
                if (sel)
                {
                    Panel(ui, t, null, ColBlueTint, Inset(0f));
                    Outline(ui, t, ColBlueEdge, 2f);
                }
                string caption = sk.Name ?? string.Empty;
                if (caption.Length > 18) caption = caption.Substring(0, 17) + "…";
                Label(ui, scroll, caption, 8, FontBold, TextAnchor.UpperCenter, sel ? ColText : ColDim, TL(x - 6f, tile + 3f, tile + 12f, 14f));
            }
        }

        private void DrawIngredients(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp)
        {
            string p = Panel(ui, UiDetail, UiDetail + ".I", ColSection, TL(0f, IngY, RightW, IngH));
            const float cQty = 12f, wQty = 86f;
            const float cName = 104f, wName = 250f;
            const float cTotal = 360f, wTotal = 86f;
            const float cHave = 452f, wHave = 94f;

            Label(ui, p, "КІЛЬКІСТЬ", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(cQty, 6f, wQty, 20f));
            Label(ui, p, "ТИП ПРЕДМЕТУ", 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(cName, 6f, wName, 20f));
            Label(ui, p, "ВСЬОГО", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(cTotal, 6f, wTotal, 20f));
            Label(ui, p, "Є", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(cHave, 6f, wHave, 20f));

            if (bp.ingredients == null) return;
            int row = 0;
            foreach (ItemAmount ia in bp.ingredients)
            {
                if (ia?.itemDef == null) continue;
                int per = Mathf.CeilToInt(ia.amount);
                int total = per * st.CraftCount;
                int have = CountHave(player, ia.itemDef);
                string col = have >= total ? ColText : ColRed;

                string r = Panel(ui, p, null, row % 2 == 0 ? ColRow : ColRowAlt, TL(8f, 30f + row * 24f, RightW - 16f, 22f));
                Label(ui, r, per.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(cQty - 8f, 0f, wQty, 22f));
                Icon(ui, r, ia.itemDef.itemid, 0UL, TL(cName - 8f, 2f, 18f, 18f));
                Label(ui, r, GetDisplayName(ia.itemDef), 12, FontReg, TextAnchor.MiddleLeft, col, TL(cName + 16f, 0f, wName - 24f, 22f));
                Label(ui, r, total.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(cTotal - 8f, 0f, wTotal, 22f));
                Label(ui, r, have.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(cHave - 8f, 0f, wHave, 22f));

                row++;
                if (row >= 5) break;
            }
        }

        private void DrawControls(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp)
        {
            string c = Panel(ui, UiDetail, UiDetail + ".C", ColSection, TL(0f, CtrlY, RightW, CtrlH));
            int max = MaxCraftable(player, bp);

            string minus = Button(ui, c, null, ColBtn, "farmcraftmenu.qty sub 1", TL(6f, 6f, 30f, 30f));
            Sprite(ui, minus, "assets/icons/subtract.png", ColText, Inset(8f));

            string qtyBox = Panel(ui, c, null, ColRow, TL(40f, 6f, 64f, 30f));
            ui.Add(new CuiElement
            {
                Parent = qtyBox,
                Name = UiDetail + ".Qty",
                Components =
                {
                    new CuiInputFieldComponent
                    {
                        Text = st.CraftCount.ToString(),
                        FontSize = 15,
                        Font = FontBold,
                        Align = TextAnchor.MiddleCenter,
                        Color = ColText,
                        CharsLimit = 3,
                        Command = "farmcraftmenu.qty set",
                        NeedsKeyboard = true
                    },
                    Inset(0f)
                }
            });

            string plus = Button(ui, c, null, ColBtn, "farmcraftmenu.qty add 1", TL(108f, 6f, 30f, 30f));
            Sprite(ui, plus, "assets/icons/add.png", ColText, Inset(8f));

            string maxBtn = Button(ui, c, null, ColBtn, "farmcraftmenu.qty max", TL(142f, 6f, 30f, 30f));
            Sprite(ui, maxBtn, "assets/icons/maximum.png", ColText, Inset(7f));

            Label(ui, c, "МАКС: " + max, 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(182f, 0f, 100f, CtrlH));

            bool canCraft = HasBlueprint(player, bp.targetItem)
                            && (bp.workbenchLevelRequired <= 0 || GetWorkbenchLevel(player) >= bp.workbenchLevelRequired)
                            && max >= st.CraftCount;
            string craft = Button(ui, c, null, canCraft ? ColGreen : ColDisabled, "farmcraftmenu.craft", TL(RightW - 206f, 4f, 200f, 34f));
            Label(ui, craft, "СТВОРИТИ", 18, FontBold, TextAnchor.MiddleCenter, canCraft ? ColGreenText : ColDim, Inset(0f));
        }

        #endregion
    }
}
