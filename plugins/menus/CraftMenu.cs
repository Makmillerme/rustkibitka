using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("CraftMenu", "rustkibitka", "0.4.38")]
    [Description("Native-style CUI craft menu (/craft): default client items, owned DLC, stats, top tabs.")]
    public class CraftMenu : RustPlugin
    {
        [PluginReference] private Plugin AdmCreative;

        private const string PermUse = "craftmenu.use";
        private const string PermBypass = "craftmenu.bypass";
        private const string PermDiag = "craftmenu.diag";
        private const string FavKey = "__fav__";
        private const string LangDataFile = "CraftMenu_uk";

        private const string UiRoot = "FCM.Root";
        private const string UiShield = "FCM.Shield";
        private const string UiMain = "FCM.Main";
        private const string UiCats = "FCM.Cats";
        private const string UiGrid = "FCM.Grid";
        private const string UiSearch = "FCM.Search";
        private const string UiQueue = "FCM.Queue";
        private const string UiDetail = "FCM.Detail";
        private const string UiSel = "FCM.Sel";
        private const string CellPrefix = "FCM.Cell.";
        private const string StarPrefix = "FCM.Star.";
        private const string CustomCellPrefix = "FCM.Custom.";
        private const float WorkbenchScanRadius = 4.5f;
        private const float WorkbenchUseRadius = 3.2f;

        // Reference pixels (CUI canvas is 1280x720); all rects are measured from the top-left of their parent.
        private const float MainW = 1126f;
        private const float MainH = 554f;
        // Vertical nudge of the main panel inside the Crafting-layer root (root is clipped so native top tabs + belt stay free).
        private const float TopShift = 10f;
        // Slight left nudge of the whole UiMain (both OffsetMin/Max). Keep small — 70 was too far.
        private const float LeftShift = 16f;
        private const float FramePad = 8f;
        // Root sits between the native top tabs and the hotbar (CUI canvas 720px). Tune with a screenshot if needed.
        private const float RootMinY = 0.14f;
        private const float RootMaxY = 0.895f;
        // Parent center is above screen center; shift content down so it still covers the native craft body.
        private static readonly float RootCenterShiftY = ((RootMinY + RootMaxY) * 0.5f - 0.5f) * 720f;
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

        private const string ColBackdrop = "0 0 0 0";
        // Opaque panels so the native craft UI does not show through; belt stays free below the menu bounds.
        private const string ColFrame = "0.07 0.07 0.065 1";
        private const string ColSection = "0.12 0.12 0.11 1";
        private const string ColCell = "0.2 0.2 0.18 1";
        private const string ColRow = "0.16 0.16 0.15 1";
        private const string ColRowAlt = "0.16 0.16 0.15 0.85";
        private const string ColBlue = "0.17 0.42 0.64 0.95";
        private const string ColBlueEdge = "0.29 0.6 0.86 1";
        private const string ColBlueTint = "0.17 0.42 0.64 0.22";
        private const string ColText = "0.87 0.84 0.8 1";
        private const string ColDim = "0.62 0.6 0.56 1";
        private const string ColFaint = "0.87 0.84 0.8 0.07";
        private const string ColRed = "0.86 0.36 0.3 1";
        private const string ColWarnBox = "0.42 0.24 0.1 0.62";
        private const string ColGreen = "0.38 0.47 0.22 0.95";
        private const string ColGreenText = "0.72 0.88 0.45 1";
        private const string ColDisabled = "0.18 0.18 0.16 0.78";
        private const string ColBtn = "0.22 0.22 0.2 0.78";
        private const string ColVeil = "0.5 0.5 0.5 0.55";
        private const string ColStar = "1 0.82 0.3 1";
        private const string FontBold = "robotocondensed-bold.ttf";
        private const string FontReg = "robotocondensed-regular.ttf";
        private const string BlurMat = "assets/content/ui/uibackgroundblur-ingamemenu.mat";

        private ConfigData _config;
        private StoredData _data;
        private Dictionary<string, string[]> _uk = new Dictionary<string, string[]>();

        private readonly List<ItemBlueprint> _allBps = new List<ItemBlueprint>();
        /// <summary>Paid unlock crafts: steamDlc apps + steamItem store packs (Jungle etc.); filtered per-player.</summary>
        private readonly List<ItemBlueprint> _dlcBps = new List<ItemBlueprint>();
        private readonly HashSet<int> _dlcItemIds = new HashSet<int>();
        private readonly Dictionary<int, ItemBlueprint> _bpById = new Dictionary<int, ItemBlueprint>();
        private readonly Dictionary<string, List<ItemBlueprint>> _byCategory = new Dictionary<string, List<ItemBlueprint>>();
        private readonly Dictionary<string, List<ItemBlueprint>> _dlcByCategory = new Dictionary<string, List<ItemBlueprint>>();
        private readonly List<string> _categoryOrder = new List<string>();

        private readonly Dictionary<ulong, UiState> _ui = new Dictionary<ulong, UiState>();
        private readonly HashSet<ulong> _open = new HashSet<ulong>();
        /// <summary>First craft open this session gets a late rebuild (Crafting-layer race).</summary>
        private readonly HashSet<ulong> _craftLayoutPass = new HashSet<ulong>();
        private readonly Dictionary<ulong, List<CraftJob>> _queues = new Dictionary<ulong, List<CraftJob>>();
        private readonly Dictionary<ulong, Timer> _queueTimers = new Dictionary<ulong, Timer>();
        private readonly Dictionary<ulong, Timer> _benchTimers = new Dictionary<ulong, Timer>();
        private readonly Dictionary<ulong, Timer> _refreshDebounce = new Dictionary<ulong, Timer>();
        private readonly Dictionary<ulong, ShieldWatch> _look = new Dictionary<ulong, ShieldWatch>();
        private readonly HashSet<ulong> _tipShown = new HashSet<ulong>();
        private readonly HashSet<ulong> _gridRelayoutBusy = new HashSet<ulong>();

        private class ShieldWatch
        {
            public Quaternion Eyes = Quaternion.identity;
            public bool Still;
            /// <summary>True after grid relayout for this look-freeze session.</summary>
            public bool GridRelayoutDone;
        }

        private class ConfigData
        {
            public bool Enabled = true;
            public string ChatCommand = "craft";
            public int GridColumns = 5;
            public int MaxCraftAmount = 99;
            public int SearchResultLimit = 150;
            public bool UseUkrainianNames = true;
            public bool BlockVanillaUserCraft = true;
            public float MaxQueueSeconds = 600f;
            // Facepunch blocks remote keybinds. Q = client-only inventory.togglecrafting (never hits OnClientCommand).
            // Parent to Crafting CUI: appears with that screen, covers vanilla body; clipped hole keeps tabs/belt.
            public string UiLayer = "Crafting";
            public bool BindCraftKey = false;
            public string CraftKey = "q";
            public string VanillaCraftKeyBind = "inventory.togglecrafting";
            public bool ShowBindTip = true;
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
            public string QueueStruct = string.Empty; // queue layout without timers: only the front tile is redrawn while it is unchanged
            public bool QueueScroll;
            public string QueueFront;
            public int FrontGen;
            public string GridSig = string.Empty;
            /// <summary>Learned + can/grey + detail resources + free-craft; open-menu live sync.</summary>
            public string LiveSig = string.Empty;
            public string LastClickKey;
            public float LastClickAt;
            public int TrackedWorkbench = -1;
            /// <summary>Workbench level candidate awaiting 2 identical samples (anti-flicker).</summary>
            public int BenchPending = -1;
            public int BenchPendingHits;
            public string CustomKey;
            public int PanelGen;
            public string CatsName;
            public string GridName;
            public string SearchName;
            public string QueueName;
            public string DetailName;
        }

        private class CustomIngredient
        {
            public int ItemId;
            public ulong SkinId;
            public string Name;
            public int Amount;
            public bool StrictSkin;
        }

        private class CustomRecipe
        {
            public string Key;
            public int ItemId;
            public ulong SkinId;
            public string Name;
            public string Description;
            public string Info;
            public string Category = "resources";
            public bool ReplacesVanilla;
            public string ApiPlugin;
            public int Workbench;
            public float Time = 1f;
            public int Amount = 1;
            public readonly List<string> ExtraStats = new List<string>();
            public readonly List<CustomIngredient> Ingredients = new List<CustomIngredient>();
        }

        private readonly List<CustomRecipe> _custom = new List<CustomRecipe>();

        private class CraftJob
        {
            public int ItemId;
            public ulong SkinId;
            public string CustomKey;
            public int ProduceAmount;
            public float Remaining;
            public float Total;
            public List<ItemAmountSnapshot> Refund = new List<ItemAmountSnapshot>();
        }

        private class ItemAmountSnapshot
        {
            public int ItemId;
            public ulong SkinId;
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
            if (string.IsNullOrWhiteSpace(_config.CraftKey)) _config.CraftKey = "q";
            _config.CraftKey = _config.CraftKey.Trim().ToLowerInvariant();
            // 0.4.36: Overall+OnClientCommand cannot see Q (client-only). Stay on Crafting layer.
            if (string.IsNullOrWhiteSpace(_config.UiLayer)
                || string.Equals(_config.UiLayer, "Overall", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_config.UiLayer, "Overlay", StringComparison.OrdinalIgnoreCase))
                _config.UiLayer = "Crafting";
            _config.BindCraftKey = false;
            if (string.IsNullOrWhiteSpace(_config.VanillaCraftKeyBind)) _config.VanillaCraftKeyBind = "inventory.togglecrafting";
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermUse, this);
            permission.RegisterPermission(PermBypass, this);
            permission.RegisterPermission(PermDiag, this);
            if (!permission.GroupHasPermission("default", PermUse))
                permission.GrantGroupPermission("default", PermUse, this);
            _data = Interface.Oxide.DataFileSystem.ReadObject<StoredData>(Name) ?? new StoredData();
            if (_data.Favorites == null) _data.Favorites = new Dictionary<string, List<int>>();
            LoadUkrainianNames();

            cmd.AddChatCommand(_config.ChatCommand, this, nameof(CmdCraft));
            cmd.AddChatCommand("craftmenu", this, nameof(CmdCraft));
            cmd.AddConsoleCommand("craftmenu.cat", this, nameof(CmdCat));
            cmd.AddConsoleCommand("craftmenu.select", this, nameof(CmdSelect));
            cmd.AddConsoleCommand("craftmenu.custom", this, nameof(CmdCustom));
            cmd.AddConsoleCommand("craftmenu.craft", this, nameof(CmdCraftConsole));
            cmd.AddConsoleCommand("craftmenu.qty", this, nameof(CmdQty));
            cmd.AddConsoleCommand("craftmenu.fav", this, nameof(CmdFav));
            cmd.AddConsoleCommand("craftmenu.search", this, nameof(CmdSearch));
            cmd.AddConsoleCommand("craftmenu.searchclear", this, nameof(CmdSearchClear));
            cmd.AddConsoleCommand("craftmenu.cancel", this, nameof(CmdCancel));
            cmd.AddConsoleCommand("craftmenu.skin", this, nameof(CmdSkin));
            cmd.AddConsoleCommand("craftmenu.toggle", this, nameof(CmdToggle));
            cmd.AddConsoleCommand("craftmenu.open", this, nameof(CmdOpenConsole));
            cmd.AddConsoleCommand("craftmenu.diag", this, nameof(CmdDiag));
        }

        private void OnServerInitialized()
        {
            RebuildCatalog();
            timer.Once(1f, () =>
            {
                RefreshCustomRecipes();
                foreach (BasePlayer player in BasePlayer.activePlayerList)
                    ArmPlayer(player);
            });
            // Client deletes Crafting-layer CUI when that screen closes — reinstall so the next Q works.
            timer.Every(0.25f, ReArmClosedMenus);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (player == null) return;
            ulong id = player.userID;
            ArmPlayer(player);
            float[] delays = { 0.5f, 2f, 5f, 12f };
            for (int i = 0; i < delays.Length; i++)
            {
                float delay = delays[i];
                timer.Once(delay, () =>
                {
                    BasePlayer p = BasePlayer.FindByID(id);
                    ArmPlayer(p);
                });
            }
        }

        private void OnPlayerSleepEnded(BasePlayer player) => ArmPlayer(player);

        /// <summary>Backup relayout on input (covers Q while already look-frozen / AFK).</summary>
        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (player == null || input == null || !IsOpen(player)) return;
            if (!input.WasJustPressed(BUTTON.FIRE_PRIMARY)
                && !input.WasJustPressed(BUTTON.FIRE_SECONDARY)
                && !input.WasJustPressed(BUTTON.RELOAD)
                && !input.WasJustPressed(BUTTON.USE)
                && !input.WasJustPressed(BUTTON.JUMP))
                return;
            ScheduleGridRelayout(player);
        }

        /// <summary>Pre-install menu on Crafting layer. Q (client-only) creates that layer and our CUI shows with it.</summary>
        private void ArmPlayer(BasePlayer player)
        {
            if (player == null || !player.IsConnected || !CanUseMenu(player)) return;
            CuiHelper.DestroyUi(player, "FCM.Launch");
            CuiHelper.DestroyUi(player, "FCM.LaunchInv");
            OpenUi(player);
            MaybeTip(player);
        }

        private void MaybeTip(BasePlayer player)
        {
            if (!_config.ShowBindTip || player == null || !_tipShown.Add(player.userID)) return;
            player.ChatMessage("[Craft] Q відкриває наше меню крафту. Закрити — знову Q. Також /" + _config.ChatCommand);
        }

        private void OnPluginLoaded(Plugin plugin)
        {
            if (plugin != null && (plugin.Name == "Saltpeter" || plugin.Name == "AntiradSyringe"))
                RefreshCustomRecipes();
        }

        private void Unload()
        {
            foreach (var kv in _queueTimers)
                kv.Value?.Destroy();
            _queueTimers.Clear();
            foreach (var kv in _benchTimers)
                kv.Value?.Destroy();
            _benchTimers.Clear();
            foreach (var kv in _refreshDebounce)
                kv.Value?.Destroy();
            _refreshDebounce.Clear();

            foreach (BasePlayer player in BasePlayer.activePlayerList)
                DestroyPlayerUi(player);
            _open.Clear();
            _craftLayoutPass.Clear();

            SaveData();
        }

        private void OnPlayerDeath(BasePlayer player, HitInfo info)
        {
            if (player != null)
                CloseUi(player);
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player == null) return;
            CloseUi(player);
            _look.Remove(player.userID);
            _tipShown.Remove(player.userID);
            _craftLayoutPass.Remove(player.userID);
            Timer deb;
            if (_refreshDebounce.TryGetValue(player.userID, out deb))
            {
                deb?.Destroy();
                _refreshDebounce.Remove(player.userID);
            }
        }

        private void DestroyPlayerUi(BasePlayer player)
        {
            if (player == null) return;
            CuiHelper.DestroyUi(player, UiRoot);
            CuiHelper.DestroyUi(player, UiShield);
        }

        private bool CanUseMenu(BasePlayer player)
        {
            if (player == null) return false;
            return permission.UserHasPermission(player.UserIDString, PermUse) || player.IsAdmin;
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
            _dlcBps.Clear();
            _dlcItemIds.Clear();
            _bpById.Clear();
            _byCategory.Clear();
            _dlcByCategory.Clear();
            _categoryOrder.Clear();

            if (ItemManager.bpList == null)
            {
                PrintWarning("ItemManager.bpList is null");
                return;
            }

            int skipped = 0;
            foreach (ItemBlueprint bp in ItemManager.bpList)
            {
                if (bp == null || bp.targetItem == null || !bp.userCraftable)
                    continue;
                if (_bpById.ContainsKey(bp.targetItem.itemid))
                {
                    skipped++;
                    continue;
                }
                if (IsDefaultClientCraft(bp))
                {
                    _allBps.Add(bp);
                    _bpById[bp.targetItem.itemid] = bp;
                    continue;
                }
                if (IsSteamDlcCraft(bp))
                {
                    _dlcBps.Add(bp);
                    _dlcItemIds.Add(bp.targetItem.itemid);
                    _bpById[bp.targetItem.itemid] = bp;
                    continue;
                }
                skipped++;
            }

            Comparison<ItemBlueprint> byName = (a, b) => string.Compare(
                GetDisplayName(a.targetItem), GetDisplayName(b.targetItem), StringComparison.CurrentCultureIgnoreCase);
            _allBps.Sort(byName);
            _dlcBps.Sort(byName);

            FillCategoryMap(_allBps, _byCategory);
            FillCategoryMap(_dlcBps, _dlcByCategory);

            var catKeys = new HashSet<string>(_byCategory.Keys);
            foreach (string k in _dlcByCategory.Keys)
                catKeys.Add(k);

            foreach (string key in CategoryDisplayOrder())
            {
                if (catKeys.Contains(key))
                    _categoryOrder.Add(key);
            }
            foreach (string key in catKeys)
            {
                if (!_categoryOrder.Contains(key))
                    _categoryOrder.Add(key);
            }

            Puts("Catalog: base=" + _allBps.Count + ", paidUnlockPool=" + _dlcBps.Count
                + ", categories=" + _categoryOrder.Count + ", UA=" + _uk.Count
                + ", skippedOther=" + skipped);
        }

        private static void FillCategoryMap(List<ItemBlueprint> source, Dictionary<string, List<ItemBlueprint>> map)
        {
            for (int i = 0; i < source.Count; i++)
            {
                ItemBlueprint bp = source[i];
                if (bp?.targetItem == null) continue;
                string key = CategoryKey(bp.targetItem.category);
                List<ItemBlueprint> list;
                if (!map.TryGetValue(key, out list))
                {
                    list = new List<ItemBlueprint>();
                    map[key] = list;
                }
                list.Add(bp);
            }
        }

        private static bool IsDefaultClientCraft(ItemBlueprint bp)
        {
            ItemDefinition def = bp.targetItem;
            if (def == null || def.hidden || !bp.userCraftable)
                return false;
            if (def.isRedirectOf != null)
                return false;
            if (bp.NeedsSteamItem || bp.NeedsSteamDLC)
                return false;
            if (def.steamItem != null || def.steamDlc != null)
                return false;
            return true;
        }

        /// <summary>
        /// Paid unlock crafts: Steam App DLC (steamDlc) and Item Store packs (steamItem),
        /// e.g. Jungle Pack bamboo.barrel — often NeedsSteamItem + isRedirectOf.
        /// </summary>
        private static bool IsSteamDlcCraft(ItemBlueprint bp)
        {
            ItemDefinition def = bp.targetItem;
            if (def == null || def.hidden || !bp.userCraftable)
                return false;

            if (def.steamDlc != null)
            {
                try
                {
                    if (def.steamDlc.bypassLicenseCheck)
                        return false;
                }
                catch { /* older builds */ }
                return true;
            }

            if (bp.NeedsSteamDLC)
                return true;

            // Item Store packs (Jungle, Furniture, …) — NOT the same as steamDlc app IDs.
            if (bp.NeedsSteamItem || def.steamItem != null)
                return true;

            return false;
        }

        private bool IsDlcItem(int itemId) => _dlcItemIds.Contains(itemId);

        private bool OwnsDlcFor(BasePlayer player, ItemDefinition def)
        {
            if (player == null || def == null) return false;

            if (def.steamDlc != null)
            {
                try
                {
                    if (def.steamDlc.bypassLicenseCheck)
                        return true;
                }
                catch { /* ignore */ }
                try
                {
                    if (def.steamDlc.HasLicense(player))
                        return true;
                }
                catch { /* ignore */ }
                try
                {
                    ulong uid = (ulong)player.userID;
                    if (PlatformService.Instance != null && PlatformService.Instance.IsValid
                        && PlatformService.Instance.PlayerOwnsDownloadableContent(uid, def.steamDlc.dlcAppID))
                        return true;
                }
                catch { /* ignore */ }
                return false;
            }

            if (def.steamItem != null)
            {
                try
                {
                    if (player.blueprints != null
                        && player.blueprints.CheckSkinOwnership(def.steamItem.id, player))
                        return true;
                }
                catch { /* ignore */ }
                return false;
            }

            // NeedsSteamDLC / NeedsSteamItem flag without steam object — defer to HasUnlocked.
            return true;
        }

        private bool PlayerCanSeeBp(BasePlayer player, ItemBlueprint bp)
        {
            if (bp?.targetItem == null || player == null) return false;
            if (IsDlcItem(bp.targetItem.itemid))
            {
                // Store packs / app DLC appear with ownership (often no tech-tree research).
                if (!OwnsDlcFor(player, bp.targetItem))
                    return false;
                return true;
            }
            return HasBlueprint(player, bp.targetItem);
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
                    if (bp?.targetItem != null && favs.Contains(bp.targetItem.itemid))
                        list.Add(bp);
                }
                for (int i = 0; i < _dlcBps.Count; i++)
                {
                    ItemBlueprint bp = _dlcBps[i];
                    if (bp?.targetItem == null || !favs.Contains(bp.targetItem.itemid))
                        continue;
                    if (OwnsDlcFor(player, bp.targetItem))
                        list.Add(bp);
                }
                return list;
            }

            var result = new List<ItemBlueprint>();
            List<ItemBlueprint> raw;
            if (_byCategory.TryGetValue(category, out raw) && raw != null)
                result.AddRange(raw);

            List<ItemBlueprint> dlcRaw;
            if (_dlcByCategory.TryGetValue(category, out dlcRaw) && dlcRaw != null)
            {
                for (int i = 0; i < dlcRaw.Count; i++)
                {
                    ItemBlueprint bp = dlcRaw[i];
                    if (bp?.targetItem != null && OwnsDlcFor(player, bp.targetItem))
                        result.Add(bp);
                }
            }
            return result;
        }

        /// <summary>Only learned blueprints are listed; craftable (resources available) ones come first.</summary>
        private List<ItemBlueprint> GetVisibleList(BasePlayer player, UiState st)
        {
            var result = new List<ItemBlueprint>();

            if (string.IsNullOrEmpty(st.Search))
            {
                foreach (ItemBlueprint bp in WithoutReplaced(GetCategoryList(player, st.Category)))
                {
                    if (PlayerCanSeeBp(player, bp))
                        result.Add(bp);
                }
            }
            else
            {
                string q = st.Search.Trim();
                AppendSearchHits(player, _allBps, q, result);
                if (result.Count < _config.SearchResultLimit)
                    AppendSearchHits(player, _dlcBps, q, result);
            }

            return SortCraftableFirst(player, result);
        }

        private void AppendSearchHits(BasePlayer player, List<ItemBlueprint> source, string q, List<ItemBlueprint> result)
        {
            for (int i = 0; i < source.Count; i++)
            {
                if (result.Count >= _config.SearchResultLimit) break;
                ItemBlueprint bp = source[i];
                ItemDefinition def = bp?.targetItem;
                if (def == null || IsReplaced(def.itemid) || !PlayerCanSeeBp(player, bp))
                    continue;
                if (GetDisplayName(def).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0
                    || GetEnglishName(def).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.shortname.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                    result.Add(bp);
            }
        }

        /// <summary>Stable partition: craftable now (resources + workbench) first.</summary>
        private List<ItemBlueprint> SortCraftableFirst(BasePlayer player, List<ItemBlueprint> list)
        {
            UiState st = player != null ? GetState(player) : null;
            var can = new List<ItemBlueprint>(list.Count);
            var rest = new List<ItemBlueprint>();
            for (int i = 0; i < list.Count; i++)
            {
                if (CanCraftBp(player, st, list[i])) can.Add(list[i]);
                else rest.Add(list[i]);
            }
            can.AddRange(rest);
            return can;
        }

        private int CountLearned(BasePlayer player, string key)
        {
            int n = 0;
            if (key == FavKey)
            {
                foreach (ItemBlueprint bp in GetCategoryList(player, key))
                {
                    if (bp?.targetItem != null && !IsReplaced(bp.targetItem.itemid) && PlayerCanSeeBp(player, bp))
                        n++;
                }
                HashSet<int> favs = GetFavorites(player);
                for (int i = 0; i < _custom.Count; i++)
                {
                    if (_custom[i].ReplacesVanilla && favs.Contains(_custom[i].ItemId))
                        n++;
                }
                return n;
            }

            foreach (ItemBlueprint bp in GetCategoryList(player, key))
            {
                ItemDefinition def = bp?.targetItem;
                if (def != null && !IsReplaced(def.itemid) && PlayerCanSeeBp(player, bp))
                    n++;
            }
            return n + CountCustom(key);
        }

        private List<ItemBlueprint> WithoutReplaced(List<ItemBlueprint> raw)
        {
            if (raw == null || raw.Count == 0) return raw ?? new List<ItemBlueprint>();
            bool any = false;
            for (int i = 0; i < _custom.Count; i++)
            {
                if (_custom[i].ReplacesVanilla) { any = true; break; }
            }
            if (!any) return raw;

            var list = new List<ItemBlueprint>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                ItemBlueprint bp = raw[i];
                if (bp?.targetItem != null && IsReplaced(bp.targetItem.itemid))
                    continue;
                list.Add(bp);
            }
            return list;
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
            if (!CanUseMenu(player))
            {
                player.ChatMessage("Немає доступу до /" + _config.ChatCommand);
                return;
            }

            UiState st = GetState(player);
            if (args != null && args.Length > 0 && args[0].Equals("search", StringComparison.OrdinalIgnoreCase))
            {
                st.Search = args.Length > 1 ? string.Join(" ", args.Skip(1).ToArray()) : string.Empty;
                player.ChatMessage("CraftMenu: пошук → відкриваю.");
                ShowCraftScreen(player);
                return;
            }

            bool wasOpen = IsOpen(player);
            ToggleCraftScreen(player);
            player.ChatMessage(wasOpen ? "CraftMenu: закрито." : "CraftMenu: відкриваю.");
        }

        private void CmdToggle(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!_config.Enabled || player == null || !CanUseMenu(player)) return;
            ToggleCraftScreen(player);
        }

        private void CmdOpenConsole(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!_config.Enabled || player == null || !CanUseMenu(player)) return;
            ShowCraftScreen(player);
        }

        private void CmdDiag(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null)
            {
                arg.ReplyWith("craftmenu.diag: run as player");
                return;
            }
            if (!player.IsAdmin && !permission.UserHasPermission(player.UserIDString, PermDiag))
            {
                arg.ReplyWith("craftmenu.diag: denied (need admin or craftmenu.diag)");
                return;
            }

            UiState st = GetState(player);
            List<ItemBlueprint> visible = GetVisibleList(player, st);
            int ownedDlc = 0;
            var appIds = new HashSet<string>();
            for (int i = 0; i < _dlcBps.Count; i++)
            {
                ItemDefinition def = _dlcBps[i]?.targetItem;
                if (def == null || !OwnsDlcFor(player, def)) continue;
                ownedDlc++;
                try
                {
                    if (def.steamDlc != null)
                        appIds.Add(def.steamDlc.dlcAppID.ToString());
                }
                catch { /* ignore */ }
            }

            string apps = appIds.Count == 0 ? "-" : string.Join(",", appIds.ToArray());
            string msg = string.Format(
                CultureInfo.InvariantCulture,
                "[CraftMenu diag] v{0} open={1} cat={2} visible={3} wb={4} (pending={5}x{6}) base={7} dlcPool={8} dlcOwnedItems={9} dlcAppIds={10} queue={11} rearm=skipIfOpen",
                Version,
                IsOpen(player),
                st.Category,
                visible.Count,
                GetWorkbenchLevel(player),
                st.BenchPending,
                st.BenchPendingHits,
                _allBps.Count,
                _dlcBps.Count,
                ownedDlc,
                apps,
                GetQueue(player).Count);
            Puts(msg);
            arg.ReplyWith(msg);
            player.ChatMessage(msg);
        }

        /// <summary>Toggle craft screen (Q). Close if our menu is up; otherwise open native first, then mount CUI.</summary>
        private void ToggleCraftScreen(BasePlayer player)
        {
            if (player == null) return;
            if (IsOpen(player))
            {
                CloseUi(player);
                player.SendConsoleCommand("inventory.togglecrafting");
                return;
            }
            ShowCraftScreen(player);
        }

        /// <summary>
        /// Open native Crafting layer first, then mount FCM after a short delay.
        /// Parenting CUI to Crafting before the client creates that layer breaks layout (clipped cats / empty grid).
        /// </summary>
        private void ShowCraftScreen(BasePlayer player)
        {
            if (player == null) return;
            player.SendConsoleCommand("inventory.togglecrafting");
            // Mount after Crafting layer exists; force a second full OpenUi on first open (client race).
            ScheduleOpenUi(player, 0.25f);
            ulong id = player.userID;
            timer.Once(0.55f, () =>
            {
                BasePlayer p = BasePlayer.FindByID(id);
                if (p == null || !p.IsConnected || !CanUseMenu(p))
                    return;
                if (!IsOpen(p))
                {
                    OpenUi(p, scheduleRelayout: true);
                    _craftLayoutPass.Add(id);
                    return;
                }
                if (_craftLayoutPass.Add(id))
                    OpenUi(p, scheduleRelayout: true);
            });
        }

        private void ScheduleOpenUi(BasePlayer player, float delay)
        {
            if (player == null) return;
            ulong id = player.userID;
            timer.Once(delay, () =>
            {
                BasePlayer p = BasePlayer.FindByID(id);
                if (p != null && p.IsConnected && CanUseMenu(p))
                    OpenUi(p, scheduleRelayout: true);
            });
        }

        private void ScheduleRearm(BasePlayer player)
        {
            ScheduleOpenUi(player, 0.6f);
        }

        private bool IsOpen(BasePlayer player) => player != null && _open.Contains(player.userID);

        /// <summary>Skip empty Favorites on first open so players land on a real category.</summary>
        private void PreferUsefulCategory(BasePlayer player, UiState st)
        {
            if (st == null || player == null) return;
            if (st.Category != FavKey) return;
            if (CountLearned(player, FavKey) > 0) return;
            for (int i = 0; i < _categoryOrder.Count; i++)
            {
                string key = _categoryOrder[i];
                if (CountLearned(player, key) > 0)
                {
                    st.Category = key;
                    return;
                }
            }
        }

        private bool SelectionVisibleInGrid(BasePlayer player, UiState st)
        {
            if (!string.IsNullOrEmpty(st.CustomKey))
            {
                foreach (CustomRecipe recipe in VisibleCustom(player, st))
                {
                    if (recipe != null && recipe.Key == st.CustomKey)
                        return true;
                }
                return false;
            }

            if (st.SelectedItemId == 0)
                return false;

            foreach (ItemBlueprint bp in GetVisibleList(player, st))
            {
                if (bp?.targetItem != null && bp.targetItem.itemid == st.SelectedItemId)
                    return true;
            }
            return false;
        }

        /// <summary>Keep detail panel in sync with the current category/search grid.</summary>
        private void SyncSelectionToVisible(BasePlayer player, UiState st)
        {
            if (st == null || player == null) return;
            if (SelectionVisibleInGrid(player, st))
                return;

            st.CustomKey = null;
            st.SkinId = 0UL;
            st.CraftCount = 1;
            List<GridEntry> entries = BuildGridEntries(player, st);
            if (entries.Count == 0)
            {
                st.SelectedItemId = 0;
                return;
            }

            GridEntry first = entries[0];
            if (first.Custom != null)
            {
                st.CustomKey = first.Custom.Key;
                st.SelectedItemId = first.Custom.ItemId;
            }
            else if (first.Bp?.targetItem != null)
            {
                st.SelectedItemId = first.Bp.targetItem.itemid;
            }
            else
            {
                st.SelectedItemId = 0;
            }
        }

        private void CmdCat(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            st.Category = arg.GetString(0, FavKey);
            st.Search = string.Empty;
            SyncSelectionToVisible(player, st);
            DrawCats(player, st);
            DrawSearch(player, st);
            DrawGrid(player, st);
            DrawDetail(player, st);
        }

        private void CmdSelect(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            int itemId = arg.GetInt(0, 0);
            if (FindBp(itemId) == null) return;

            // Craft only on a real double-click: item already selected + second click within DoubleClickSeconds.
            bool same = string.IsNullOrEmpty(st.CustomKey) && st.SelectedItemId == itemId;
            if (same && RegisterClick(st, "i" + itemId))
            {
                CraftSelected(player, st);
                return;
            }
            if (!same)
                RegisterClick(st, "i" + itemId); // start / retarget the double-click window

            st.CustomKey = null;
            st.SelectedItemId = itemId;
            st.CraftCount = 1;
            st.SkinId = 0UL;

            CuiHelper.DestroyUi(player, UiSel);
            var ui = new CuiElementContainer();
            AddSelection(ui, CellPrefix + itemId);
            CuiHelper.AddUi(player, ui);
            DrawDetail(player, st);
        }

        /// <summary>Max gap for craft-on-double-click (was 0.7 — felt like two slow taps).</summary>
        private const float DoubleClickSeconds = 0.35f;

        /// <summary>CUI has no native double-click — two clicks on the same key within DoubleClickSeconds.</summary>
        private static bool RegisterClick(UiState st, string key)
        {
            float now = Time.realtimeSinceStartup;
            bool dbl = st.LastClickKey == key && (now - st.LastClickAt) <= DoubleClickSeconds;
            st.LastClickKey = dbl ? null : key;
            st.LastClickAt = now;
            return dbl;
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
                CustomRecipe custom = ResolveCustom(st);
                if (custom != null)
                    st.CraftCount = Mathf.Clamp(MaxCraftableCustom(player, custom), 1, max);
                else
                {
                    ItemBlueprint bp = FindBp(st.SelectedItemId);
                    st.CraftCount = bp != null ? Mathf.Clamp(MaxCraftable(player, bp), 1, max) : 1;
                }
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
            if (!string.IsNullOrEmpty(st.CustomKey)) return;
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
            var starUi = new CuiElementContainer();
            AddFavStar(starUi, CellPrefix + itemId, itemId, nowFav);
            CuiHelper.AddUi(player, starUi);
        }

        private void CmdSearch(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            string q = arg.Args != null && arg.Args.Length > 0 ? string.Join(" ", arg.Args).Trim() : string.Empty;
            if (q.Length > 32) q = q.Substring(0, 32);
            if (q == st.Search) return;
            st.Search = q;
            // The field stays mounted: rebuilding it here drops keyboard focus after the first character.
            SyncSelectionToVisible(player, st);
            DrawGrid(player, st);
            DrawDetail(player, st);
        }

        private void CmdSearchClear(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            UiState st = GetState(player);
            if (st.Search.Length == 0) return;
            st.Search = string.Empty;
            SyncSelectionToVisible(player, st);
            DrawSearch(player, st);
            DrawGrid(player, st);
            DrawDetail(player, st);
        }

        private void CmdCraftConsole(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            CraftSelected(player, GetState(player));
        }

        /// <summary>Queue the currently selected recipe (button "СТВОРИТИ" and double click on a cell).</summary>
        private void CraftSelected(BasePlayer player, UiState st)
        {
            CustomRecipe custom = ResolveCustom(st);
            if (custom != null)
            {
                if (TryEnqueueCustom(player, custom, st.CraftCount))
                    AfterCraft(player, st);
                return;
            }

            ItemBlueprint bp = FindBp(st.SelectedItemId);
            if (bp == null)
            {
                player.ChatMessage("[Craft] Предмет не вибрано.");
                return;
            }
            if (TryEnqueueCraft(player, bp, st.CraftCount, st.SkinId))
                AfterCraft(player, st);
        }

        private void AfterCraft(BasePlayer player, UiState st)
        {
            DrawQueue(player, st);
            RefreshOpenMenu(player, st);
        }

        /// <summary>Ctrl + left click on a queue tile moves it one step forward (called from CmdCancel).</summary>
        private void CmdQueueForward(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            int idx = arg.GetInt(0, 0);
            List<CraftJob> q = GetQueue(player);
            if (idx > 0 && idx < q.Count)
            {
                CraftJob tmp = q[idx - 1];
                q[idx - 1] = q[idx];
                q[idx] = tmp;
            }
            DrawQueue(player, GetState(player));
        }

        private void CmdCancel(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            int cancelIdx = arg.GetInt(0, 0);
            // CUI buttons see only the left mouse button; held Ctrl (BUTTON.DUCK) is the modifier for move-forward.
            bool ctrl = player.serverInput != null && player.serverInput.IsDown(BUTTON.DUCK);
            if (ctrl)
            {
                CmdQueueForward(arg);
                return;
            }
            CancelJob(player, cancelIdx);
            UiState st = GetState(player);
            AfterCraft(player, st);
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
            if (player == null || player.IsDestroyed) return 0;

            int vanilla = 0;
            try
            {
                player.InvalidateWorkbenchCache();
                vanilla = Mathf.FloorToInt(player.currentCraftLevel);
            }
            catch { /* physical scan below still applies */ }

            int physical = 0;
            List<Workbench> list = Facepunch.Pool.Get<List<Workbench>>();
            try
            {
                Vis.Entities(player.transform.position, WorkbenchScanRadius, list, -1);
                for (int i = 0; i < list.Count; i++)
                {
                    Workbench wb = list[i];
                    if (wb == null || wb.IsDestroyed || !PlayerInCraftZone(player, wb)) continue;
                    if (wb.Workbenchlevel > physical) physical = wb.Workbenchlevel;
                }
            }
            finally
            {
                Facepunch.Pool.FreeUnmanaged(ref list);
            }

            return Mathf.Max(0, Mathf.Max(vanilla, physical));
        }

        private static bool PlayerInCraftZone(BasePlayer player, Workbench wb)
        {
            Vector3 feet = player.transform.position;
            Vector3 chest = feet + new Vector3(0f, 0.9f, 0f);
            Collider col = null;
            try
            {
                if (wb.WorkbenchTrigger != null)
                    col = wb.WorkbenchTrigger.GetComponent<Collider>();
            }
            catch { col = null; }

            if (col != null && col.enabled && (ZoneContains(col, feet) || ZoneContains(col, chest)))
                return true;

            return (wb.transform.position - feet).sqrMagnitude <= WorkbenchUseRadius * WorkbenchUseRadius;
        }

        private static bool ZoneContains(Collider col, Vector3 point)
        {
            if (col.bounds.Contains(point)) return true;
            return (col.ClosestPoint(point) - point).sqrMagnitude <= 0.09f;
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
            if (FreeCraftOn(player)) return max;
            if (bp?.ingredients == null || bp.ingredients.Count == 0) return max;
            foreach (ItemAmount ia in bp.ingredients)
            {
                if (ia?.itemDef == null || ia.amount <= 0) continue;
                int can = Mathf.FloorToInt(CountHave(player, ia.itemDef) / ia.amount);
                if (can < max) max = can;
            }
            return Mathf.Max(0, max);
        }

        /// <summary>
        /// Vanilla craft time of ONE item for this player: ItemBlueprint.GetCraftTime() (era overrides, cap by item type)
        /// scaled by the workbench level above the required one (x0.5 for +1, x0.25 for +2) via ItemCrafter.GetScaledDuration.
        /// The raw 'bp.time' field is NOT what the game uses.
        /// </summary>
        /// <summary>Free craft is ADMIN-ONLY. CraftMenu itself is for everyone; costs/workbench stay for normal players.
        /// Only when AdmCreative says yes (AdmTool /at ON + panel «Безкоштовний крафт») do we skip ingredients and workbench.</summary>
        private bool FreeCraftOn(BasePlayer player)
        {
            if (player == null || AdmCreative == null || !AdmCreative.IsLoaded)
                return false;
            object r = AdmCreative.Call("IsFreeCraft", (ulong)player.userID);
            return r is bool b && b;
        }

        private float CraftSeconds(BasePlayer player, ItemBlueprint bp)
        {
            if (bp == null) return 0f;
            if (FreeCraftOn(player)) return 0f;
            try
            {
                return ItemCrafter.GetScaledDuration(bp, (float)GetWorkbenchLevel(player), false);
            }
            catch
            {
                return bp.GetCraftTime();
            }
        }

        private bool TryEnqueueCraft(BasePlayer player, ItemBlueprint bp, int count, ulong skinId)
        {
            if (!_config.Enabled || player == null || bp?.targetItem == null) return false;
            count = Mathf.Clamp(count, 1, _config.MaxCraftAmount);

            if (IsDlcItem(bp.targetItem.itemid))
            {
                if (!OwnsDlcFor(player, bp.targetItem))
                {
                    player.ChatMessage("[Craft] Потрібен Steam DLC / pack: " + GetDisplayName(bp.targetItem));
                    return false;
                }
            }
            else if (!HasBlueprint(player, bp.targetItem))
            {
                player.ChatMessage("[Craft] Немає креслення: " + GetDisplayName(bp.targetItem));
                return false;
            }

            bool free = FreeCraftOn(player);
            if (!free)
            {
                int wbNeed = bp.workbenchLevelRequired;
                int wbHave = GetWorkbenchLevel(player);
                if (wbNeed > 0 && wbHave < wbNeed)
                {
                    player.ChatMessage("[Craft] Потрібен верстак рівня " + wbNeed + " (зараз " + wbHave + ").");
                    return false;
                }
            }
            if (!free && MaxCraftable(player, bp) < count)
            {
                player.ChatMessage("[Craft] Недостатньо ресурсів.");
                return false;
            }

            int produceEach = bp.amountToCreate > 0 ? bp.amountToCreate : 1;

            // AdmCreative free craft: instant — no queue / craft time.
            if (free)
            {
                GiveOrDrop(player, bp.targetItem.itemid, produceEach * count, skinId);
                return true;
            }

            float timeEach = Mathf.Max(0.1f, CraftSeconds(player, bp));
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
                        GiveOrDrop(player, snap.ItemId, snap.Amount, snap.SkinId);
                    if (taken > 0) GiveOrDrop(player, ia.itemDef.itemid, taken, 0UL);
                    player.ChatMessage("[Craft] Не вдалося забрати інгредієнти.");
                    return false;
                }
                refund.Add(new ItemAmountSnapshot { ItemId = ia.itemDef.itemid, Amount = need });
            }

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
                    string sig = QueueSignature(q);
                    if (sig != st.QueueSig)
                    {
                        if (!string.IsNullOrEmpty(st.QueueName) && QueueStructure(q) == st.QueueStruct)
                            UpdateQueueFront(player, st); // keeps the scroll position of a long queue
                        else
                            DrawQueue(player, st);
                    }
                }
                return;
            }

            if (!string.IsNullOrEmpty(job.CustomKey))
                GiveCustom(player, job);
            else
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

        private static string QueueStructure(List<CraftJob> q)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < q.Count; i++)
                sb.Append(q[i].ItemId).Append(':').Append(q[i].ProduceAmount).Append(';');
            return sb.ToString();
        }

        private static string QueueSignature(List<CraftJob> q)
        {
            if (q.Count == 0) return string.Empty;
            return q.Count + ":" + q[0].ItemId + ":" + q[0].ProduceAmount + ":" + Mathf.CeilToInt(q[0].Remaining);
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
                if (give > 0) GiveOrDrop(player, snap.ItemId, give, snap.SkinId);
            }
            q.RemoveAt(index);
        }

        /// <summary>Give crafted/refund items in vanilla-sized stacks (def.stackable), not one oversized stack.</summary>
        private void GiveOrDrop(BasePlayer player, int itemId, int amount, ulong skinId)
        {
            if (player == null || amount <= 0) return;

            ItemDefinition def = ItemManager.FindItemDefinition(itemId);
            int maxStack = def != null && def.stackable > 0 ? def.stackable : amount;
            int left = amount;
            int guard = 0;
            while (left > 0 && guard++ < 256)
            {
                int take = left > maxStack ? maxStack : left;
                Item item = ItemManager.CreateByItemID(itemId, take, skinId);
                if (item == null)
                {
                    player.ChatMessage("[Craft] Помилка видачі предмета.");
                    return;
                }
                // Clamp if CreateByItemID ignored stackable on some builds.
                if (item.amount > maxStack)
                    item.amount = maxStack;
                left -= item.amount;
                if (!player.inventory.GiveItem(item))
                    item.Drop(player.GetDropPosition(), player.GetDropVelocity());
            }
        }

        #endregion

        #region Vanilla Q kill-switch

        private object CanCraft(ItemCrafter itemCrafter, ItemBlueprint bp, int amount, bool free)
        {
            if (!_config.Enabled || !_config.BlockVanillaUserCraft)
                return null;
            BasePlayer player = itemCrafter?.owner;
            if (player == null) return null;
            if (permission.UserHasPermission(player.UserIDString, PermBypass))
                return null;
            // Vanilla queue is blocked; our Crafting-layer menu handles crafts.
            return false;
        }

        private object OnItemCraft(ItemCraftTask task, BasePlayer owner, Item fromTempBlueprint)
        {
            if (!_config.Enabled || !_config.BlockVanillaUserCraft)
                return null;
            if (owner == null) return null;
            if (permission.UserHasPermission(owner.UserIDString, PermBypass))
                return null;
            return false;
        }

        private void OnTechTreeNodeUnlocked(Workbench workbench, TechTreeData.NodeInstance node, BasePlayer player, object unlocked)
        {
            ScheduleOpenRefresh(player, 0.05f);
        }

        private object OnPlayerStudyBlueprint(BasePlayer player, Item item)
        {
            // Hook runs before unlock — refresh shortly after the study completes.
            if (player != null)
            {
                ulong id = player.userID;
                timer.Once(0.2f, () =>
                {
                    BasePlayer p = BasePlayer.FindByID(id);
                    ScheduleOpenRefresh(p, 0.05f);
                });
            }
            return null;
        }

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            NotifyInventoryChanged(container);
        }

        private void OnItemRemovedFromContainer(ItemContainer container, Item item)
        {
            NotifyInventoryChanged(container);
        }

        private void NotifyInventoryChanged(ItemContainer container)
        {
            if (container == null) return;
            BasePlayer player = container.playerOwner;
            if (player == null) return;
            ScheduleOpenRefresh(player, 0.15f);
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

        private static string Panel(CuiElementContainer ui, string parent, string name, string color, CuiRectTransformComponent rt, string material = null, bool blocksRaycast = true)
        {
            var img = new CuiImageComponent { Color = color, BlocksRaycast = blocksRaycast };
            if (material != null) img.Material = material;
            name = name ?? CuiHelper.GetGuid();
            ui.Add(new CuiElement { Parent = parent, Name = name, Components = { img, rt } });
            return name;
        }

        private static void Sprite(CuiElementContainer ui, string parent, string sprite, string color, CuiRectTransformComponent rt, bool blocksRaycast = true)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = CuiHelper.GetGuid(),
                Components = { new CuiImageComponent { Sprite = sprite, Color = color, BlocksRaycast = blocksRaycast }, rt }
            });
        }

        private static void Icon(CuiElementContainer ui, string parent, int itemId, ulong skin, CuiRectTransformComponent rt, string color = "1 1 1 1", bool blocksRaycast = false)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = CuiHelper.GetGuid(),
                Components = { new CuiImageComponent { ItemId = itemId, SkinId = skin, Color = color, BlocksRaycast = blocksRaycast }, rt }
            });
        }

        private static void RecipeIcon(CuiElementContainer ui, string parent, CustomRecipe recipe, CuiRectTransformComponent rt)
        {
            Icon(ui, parent, recipe != null ? recipe.ItemId : 0, recipe != null ? recipe.SkinId : 0UL, rt);
        }

        private static string NextPanel(UiState st, string prefix)
        {
            st.PanelGen++;
            return prefix + "." + st.PanelGen;
        }

        private static void CommitPanel(BasePlayer player, CuiElementContainer ui, ref string storedName, string newName)
        {
            string old = storedName;
            storedName = newName;
            CuiHelper.AddUi(player, ui);
            if (!string.IsNullOrEmpty(old) && old != newName)
                CuiHelper.DestroyUi(player, old);
        }

        private static void Label(CuiElementContainer ui, string parent, string text, int size, string font, TextAnchor align, string color, CuiRectTransformComponent rt, string name = null)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = name ?? CuiHelper.GetGuid(),
                Components =
                {
                    new CuiTextComponent
                    {
                        Text = text ?? string.Empty,
                        FontSize = size,
                        Font = font,
                        Align = align,
                        Color = color,
                        BlocksRaycast = false
                    },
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
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 0", OffsetMin = "0 0", OffsetMax = "0 " + tt }, blocksRaycast: false);
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 1", AnchorMax = "1 1", OffsetMin = "0 -" + tt, OffsetMax = "0 0" }, blocksRaycast: false);
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "0 1", OffsetMin = "0 0", OffsetMax = tt + " 0" }, blocksRaycast: false);
            Panel(ui, parent, null, color, new CuiRectTransformComponent { AnchorMin = "1 0", AnchorMax = "1 1", OffsetMin = "-" + tt + " 0", OffsetMax = "0 0" }, blocksRaycast: false);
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
            Panel(ui, cellName, UiSel, ColBlueTint, Inset(0), blocksRaycast: false);
            Outline(ui, UiSel, ColBlueEdge, 2f);
        }

        /// <summary>
        /// Full-cell select hit ABOVE the icon. Fully transparent — no hover graphic.
        /// </summary>
        private static void AddCardHit(CuiElementContainer ui, string cellName, int itemId)
        {
            ui.Add(new CuiElement
            {
                Parent = cellName,
                Name = CellPrefix + itemId + ".Hit",
                Components =
                {
                    new CuiButtonComponent
                    {
                        Command = "craftmenu.select " + itemId,
                        NormalColor = "0 0 0 0",
                        HighlightedColor = "0 0 0 0",
                        PressedColor = "0 0 0 0",
                        SelectedColor = "0 0 0 0",
                        FadeDuration = 0.06f
                    },
                    Inset(0f)
                }
            });
        }

        /// <summary>
        /// Corner fav star: appears only when the cursor is over this control (ColorBlock).
        /// Yellow when favorited; otherwise Normal α0 / Highlighted visible. Click toggles fav.
        /// </summary>
        private static void AddFavStar(CuiElementContainer ui, string cellName, int itemId, bool isFav)
        {
            string normal = isFav ? ColStar : "1 1 1 0";
            string hover = isFav ? "1 0.92 0.45 1" : "1 1 1 0.95";
            ui.Add(new CuiElement
            {
                Parent = cellName,
                Name = StarPrefix + itemId,
                Components =
                {
                    new CuiButtonComponent
                    {
                        Command = "craftmenu.fav " + itemId,
                        Sprite = "assets/icons/star.png",
                        Material = "assets/icons/iconmaterial.mat",
                        NormalColor = normal,
                        HighlightedColor = hover,
                        PressedColor = ColStar,
                        SelectedColor = isFav ? ColStar : "1 1 1 0",
                        FadeDuration = 0.08f,
                        ImageType = UnityEngine.UI.Image.Type.Simple
                    },
                    Corner(3f, 3f, 16f, false, true)
                }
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
            StopBenchWatch(player.userID);
            UiState st;
            if (_ui.TryGetValue(player.userID, out st) && st != null)
            {
                st.CatsName = st.GridName = st.SearchName = st.QueueName = st.DetailName = null;
            }
        }

        private void EnsureBenchWatch(BasePlayer player)
        {
            ulong id = player.userID;
            Timer existing;
            if (_benchTimers.TryGetValue(id, out existing) && existing != null && !existing.Destroyed)
                return;

            // While craft is open: sync workbench, learned BPs, active/grey cards, detail resources.
            _benchTimers[id] = timer.Every(0.35f, () =>
            {
                BasePlayer p = BasePlayer.FindByID(id);
                if (!IsOpen(p))
                {
                    StopBenchWatch(id);
                    return;
                }

                UiState st = GetState(p);
                bool wbChanged = false;
                int level = GetWorkbenchLevel(p);
                if (level == st.TrackedWorkbench)
                {
                    st.BenchPending = level;
                    st.BenchPendingHits = 0;
                }
                else
                {
                    // Two identical samples — kills 0↔N flicker at zone edge.
                    if (level == st.BenchPending)
                        st.BenchPendingHits++;
                    else
                    {
                        st.BenchPending = level;
                        st.BenchPendingHits = 1;
                    }
                    if (st.BenchPendingHits >= 2)
                    {
                        st.TrackedWorkbench = level;
                        st.BenchPendingHits = 0;
                        wbChanged = true;
                    }
                }

                string live = BuildLiveSignature(p, st);
                if (!wbChanged && live == st.LiveSig)
                    return;

                RefreshOpenMenu(p, st, live);
            });
        }

        private string BuildLiveSignature(BasePlayer player, UiState st)
        {
            int learned = CountLearned(player, FavKey);
            for (int i = 0; i < _categoryOrder.Count; i++)
                learned += CountLearned(player, _categoryOrder[i]);

            string grid = GridSignature(BuildGridEntries(player, st));
            string detail = DetailResourceSig(player, st);
            char free = FreeCraftOn(player) ? 'F' : 'N';
            return learned + "|" + grid + "|" + detail + "|wb" + st.TrackedWorkbench + "|" + free;
        }

        private string DetailResourceSig(BasePlayer player, UiState st)
        {
            CustomRecipe custom = ResolveCustom(st);
            if (custom != null)
            {
                var sb = new System.Text.StringBuilder(64);
                sb.Append('c').Append(custom.Key).Append(':');
                for (int i = 0; i < custom.Ingredients.Count; i++)
                {
                    CustomIngredient ing = custom.Ingredients[i];
                    if (ing == null) continue;
                    sb.Append(ing.ItemId).Append('=')
                        .Append(CountHaveSkinned(player, ing.ItemId, ing.SkinId, ing.StrictSkin))
                        .Append(';');
                }
                sb.Append("w").Append(custom.Workbench);
                return sb.ToString();
            }

            ItemBlueprint bp = FindBp(st.SelectedItemId);
            if (bp?.ingredients == null)
                return "0";

            var s = new System.Text.StringBuilder(64);
            for (int i = 0; i < bp.ingredients.Count; i++)
            {
                ItemAmount ia = bp.ingredients[i];
                if (ia?.itemDef == null) continue;
                s.Append(ia.itemid).Append('=').Append(CountHave(player, ia.itemDef)).Append(';');
            }
            s.Append("w").Append(bp.workbenchLevelRequired);
            return s.ToString();
        }

        private void RefreshOpenMenu(BasePlayer player, UiState st = null, string liveSig = null)
        {
            if (!IsOpen(player)) return;
            if (st == null) st = GetState(player);
            int prevId = st.SelectedItemId;
            string prevCustom = st.CustomKey;
            SyncSelectionToVisible(player, st);
            bool selChanged = prevId != st.SelectedItemId
                || !string.Equals(prevCustom, st.CustomKey, StringComparison.Ordinal);
            st.LiveSig = liveSig ?? BuildLiveSignature(player, st);
            DrawCats(player, st);
            if (selChanged)
                DrawGrid(player, st);
            else
                RefreshGridIfNeeded(player, st);
            DrawDetail(player, st);
        }

        private void ScheduleOpenRefresh(BasePlayer player, float delay = 0.12f)
        {
            if (player == null || !IsOpen(player)) return;
            ulong id = player.userID;
            Timer prev;
            if (_refreshDebounce.TryGetValue(id, out prev) && prev != null && !prev.Destroyed)
                prev.Destroy();

            _refreshDebounce[id] = timer.Once(delay, () =>
            {
                _refreshDebounce.Remove(id);
                BasePlayer p = BasePlayer.FindByID(id);
                if (IsOpen(p))
                    RefreshOpenMenu(p);
            });
        }

        private void StopBenchWatch(ulong id)
        {
            Timer t;
            if (!_benchTimers.TryGetValue(id, out t)) return;
            t?.Destroy();
            _benchTimers.Remove(id);
        }

        /// <summary>
        /// When the craft screen closes the client wipes Crafting-layer CUI. After the view unlocks, install the menu again for the next Q.
        /// </summary>
        private void ReArmClosedMenus()
        {
            if (!_config.Enabled) return;
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                if (player == null || !player.IsConnected || !CanUseMenu(player)) continue;
                ShieldWatch watch;
                if (!_look.TryGetValue(player.userID, out watch))
                {
                    watch = new ShieldWatch { Eyes = player.eyes.rotation };
                    _look[player.userID] = watch;
                }

                float ang = Quaternion.Angle(player.eyes.rotation, watch.Eyes);
                bool wasStill = watch.Still;
                bool still = ang < 6f;
                watch.Still = still;
                watch.Eyes = player.eyes.rotation;

                // Entered look-freeze ≈ craft/inventory UI up: remount on live Crafting layer + ScrollView relayout.
                // ArmPlayer OpenUi alone is too early (no Crafting yet) — that is why Q showed a shifted grid.
                if (!wasStill && still && !watch.GridRelayoutDone)
                {
                    watch.GridRelayoutDone = true;
                    OpenUi(player, scheduleRelayout: true);
                }

                // Leaving look-freeze: client wiped Crafting CUI — soft-clear and pre-arm for next Q (no early relayout).
                if (wasStill && !still)
                {
                    watch.GridRelayoutDone = false;
                    if (IsOpen(player))
                        _open.Remove(player.userID);
                    OpenUi(player, scheduleRelayout: false);
                }
            }
        }

        private void OpenUi(BasePlayer player, bool scheduleRelayout = false)
        {
            if (player == null || !_config.Enabled) return;
            UiState st = GetState(player);
            PreferUsefulCategory(player, st);
            SyncSelectionToVisible(player, st);

            CuiHelper.DestroyUi(player, UiRoot);
            CuiHelper.DestroyUi(player, UiShield);
            var ui = new CuiElementContainer();

            // Leave native top tabs (Clan/Contacts/Inventory) and belt uncovered so they stay clickable.
            // Opaque ColFrame covers the native craft body. Parent MUST be Crafting — Q is client-only.
            string layer = string.IsNullOrWhiteSpace(_config.UiLayer) ? "Crafting" : _config.UiLayer;
            ui.Add(new CuiElement
            {
                Parent = layer,
                Name = UiRoot,
                Components =
                {
                    new CuiImageComponent { Color = "0 0 0 0" },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0 " + F(RootMinY),
                        AnchorMax = "1 " + F(RootMaxY)
                    }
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
                        OffsetMin = F(-MainW / 2f - LeftShift) + " " + F(-244f - TopShift - RootCenterShiftY),
                        OffsetMax = F(MainW / 2f - LeftShift) + " " + F(310f - TopShift - RootCenterShiftY)
                    },
                    new CuiNeedsCursorComponent()
                }
            });

            Panel(ui, UiMain, null, ColFrame, new CuiRectTransformComponent
            {
                AnchorMin = "0 0",
                AnchorMax = "1 1",
                OffsetMin = F(-FramePad) + " " + F(-FramePad),
                OffsetMax = F(FramePad) + " " + F(FramePad)
            });

            CuiHelper.AddUi(player, ui);
            _open.Add(player.userID);

            st.CatsName = st.GridName = st.SearchName = st.QueueName = st.DetailName = null;
            DrawCats(player, st);
            DrawGrid(player, st);
            DrawSearch(player, st);
            DrawQueue(player, st);
            DrawDetail(player, st);
            st.TrackedWorkbench = GetWorkbenchLevel(player);
            st.LiveSig = BuildLiveSignature(player, st);
            EnsureBenchWatch(player);
            // Only when Crafting layer is already up (/craft delayed OpenUi). Q path uses look-freeze → ScheduleGridRelayout.
            if (scheduleRelayout)
                ScheduleGridRelayout(player);
        }

        /// <summary>
        /// Rust CUI ScrollView: first paint on Crafting shifts ContentTransform until interaction.
        /// Must run AFTER the craft screen exists (look-freeze or delayed /craft mount).
        /// </summary>
        private void ScheduleGridRelayout(BasePlayer player)
        {
            if (player == null) return;
            ulong id = player.userID;
            if (!_gridRelayoutBusy.Add(id)) return;
            timer.Once(0.7f, () => _gridRelayoutBusy.Remove(id));

            float[] delays = { 0.05f, 0.12f, 0.28f, 0.5f };
            for (int i = 0; i < delays.Length; i++)
            {
                float delay = delays[i];
                timer.Once(delay, () =>
                {
                    BasePlayer p = BasePlayer.FindByID(id);
                    if (!IsOpen(p)) return;
                    UiState st = GetState(p);
                    st.GridSig = null;
                    DrawGrid(p, st);
                });
            }
        }

        private void DrawCats(BasePlayer player, UiState st)
        {
            string name = NextPanel(st, UiCats);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, name, ColSection, TL(0f, 0f, CatsW, CatsH));

            var keys = new List<string> { FavKey };
            keys.AddRange(_categoryOrder);
            const float pad = 4f;
            const float gap = 2f;
            float rowH = Mathf.Min(30f, (CatsH - pad * 2f - gap * (keys.Count - 1)) / keys.Count);
            bool searching = !string.IsNullOrEmpty(st.Search);

            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                int count = CountLearned(player, key);
                bool sel = !searching && st.Category == key;
                string row = Button(ui, name, name + "." + i, sel ? ColBlue : "0 0 0 0", "craftmenu.cat " + key,
                    TL(pad, pad + i * (rowH + gap), CatsW - pad * 2f, rowH));
                float iconSize = Mathf.Min(16f, rowH - 8f);
                Sprite(ui, row, CategoryIcon(key), sel ? ColText : ColDim, TL(6f, (rowH - iconSize) / 2f, iconSize, iconSize));
                Label(ui, row, CategoryTitle(key), 11, FontBold, TextAnchor.MiddleLeft, sel ? ColText : ColDim, TL(28f, 0f, 80f, rowH));
                Label(ui, row, count.ToString(), 11, FontReg, TextAnchor.MiddleRight, sel ? ColText : ColDim, TL(96f, 0f, 30f, rowH));
            }

            CommitPanel(player, ui, ref st.CatsName, name);
        }

        private class GridEntry
        {
            public ItemBlueprint Bp;
            public CustomRecipe Custom;
            public bool Can;
        }

        /// <summary>Learned items only; craftable (resources + workbench) first, then grey.</summary>
        private List<GridEntry> BuildGridEntries(BasePlayer player, UiState st)
        {
            var can = new List<GridEntry>();
            var rest = new List<GridEntry>();

            foreach (ItemBlueprint bp in GetVisibleList(player, st))
            {
                bool ok = CanCraftBp(player, st, bp);
                (ok ? can : rest).Add(new GridEntry { Bp = bp, Can = ok });
            }

            foreach (CustomRecipe recipe in VisibleCustom(player, st))
            {
                bool ok = CanCraftCustom(player, st, recipe);
                (ok ? can : rest).Add(new GridEntry { Custom = recipe, Can = ok });
            }

            can.AddRange(rest);
            return can;
        }

        private int EffectiveWorkbench(UiState st, BasePlayer player)
        {
            if (st != null && st.TrackedWorkbench >= 0)
                return st.TrackedWorkbench;
            return GetWorkbenchLevel(player);
        }

        /// <summary>Active card = ingredients OK and workbench level OK (vanilla craft list behaviour).</summary>
        private bool CanCraftBp(BasePlayer player, UiState st, ItemBlueprint bp)
        {
            if (player == null || bp?.targetItem == null) return false;
            if (FreeCraftOn(player)) return true;
            if (MaxCraftable(player, bp) <= 0) return false;
            int need = bp.workbenchLevelRequired;
            if (need > 0 && EffectiveWorkbench(st, player) < need)
                return false;
            return true;
        }

        private bool CanCraftCustom(BasePlayer player, UiState st, CustomRecipe recipe)
        {
            if (player == null || recipe == null) return false;
            if (FreeCraftOn(player)) return true;
            if (MaxCraftableCustom(player, recipe) <= 0) return false;
            if (recipe.Workbench > 0 && EffectiveWorkbench(st, player) < recipe.Workbench)
                return false;
            return true;
        }

        private static string GridSignature(List<GridEntry> entries)
        {
            var sb = new System.Text.StringBuilder(entries.Count * 2);
            for (int i = 0; i < entries.Count; i++)
                sb.Append(entries[i].Can ? '1' : '0');
            return entries.Count + ":" + sb;
        }

        /// <summary>Redraw the grid only when the craftable/grey split changed (keeps the scroll position otherwise).</summary>
        private void RefreshGridIfNeeded(BasePlayer player, UiState st)
        {
            string sig = GridSignature(BuildGridEntries(player, st));
            if (sig != st.GridSig)
                DrawGrid(player, st);
        }

        private void DrawGrid(BasePlayer player, UiState st)
        {
            string name = NextPanel(st, UiGrid);
            string scroll = name + ".Scroll";
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, name, ColSection, TL(GridX, 0f, GridW, GridH));

            List<GridEntry> entries = BuildGridEntries(player, st);
            st.GridSig = GridSignature(entries);
            int total = entries.Count;
            int cols = _config.GridColumns;
            const float pad = 6f;
            const float gap = 6f;
            const float bar = 10f;
            float viewW = GridW - pad * 2f;
            float viewH = GridH - pad * 2f;
            float cell = (viewW - bar - gap * (cols - 1)) / cols;
            int rows = Mathf.Max(0, Mathf.CeilToInt(total / (float)cols));
            // contentH must be >= viewH: short content is vertically centered by the client ScrollRect.
            float needed = rows <= 0 ? viewH : Mathf.Max(1f, rows * (cell + gap) - gap);
            float contentH = Mathf.Max(viewH, needed);

            // Oxide docs ScrollView: top-anchored content + Pivot + VerticalNormalizedPosition=1.
            // Stretch Anchors (0–1 width) on first Crafting-layer frame often shift cells left until click.
            ui.Add(new CuiElement
            {
                Parent = name,
                Name = scroll,
                Components =
                {
                    new CuiScrollViewComponent
                    {
                        Vertical = true,
                        Horizontal = false,
                        MovementType = UnityEngine.UI.ScrollRect.MovementType.Clamped,
                        Inertia = true,
                        Elasticity = 0.25f,
                        DecelerationRate = 0.15f,
                        ScrollSensitivity = 30f,
                        VerticalNormalizedPosition = 1f,
                        HorizontalNormalizedPosition = 0f,
                        ContentTransform = new CuiRectTransform
                        {
                            AnchorMin = "0 1",
                            AnchorMax = "0 1",
                            Pivot = "0 1",
                            OffsetMin = "0 " + F(-contentH),
                            OffsetMax = F(viewW) + " 0"
                        },
                        VerticalScrollbar = Scrollbar()
                    },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0 0",
                        AnchorMax = "1 1",
                        OffsetMin = F(pad) + " " + F(pad),
                        OffsetMax = F(-pad) + " " + F(-pad),
                        Pivot = "0.5 1"
                    }
                }
            });

            if (total == 0)
            {
                string empty = string.IsNullOrEmpty(st.Search)
                    ? (st.Category == FavKey ? "Немає улюблених предметів" : "Порожньо")
                    : "Нічого не знайдено";
                Label(ui, name, empty, 14, FontReg, TextAnchor.MiddleCenter, ColDim, Inset(0f));
            }

            HashSet<int> favs = GetFavorites(player);
            for (int i = 0; i < entries.Count; i++)
            {
                GridEntry entry = entries[i];
                float x = (i % cols) * (cell + gap);
                float y = (i / cols) * (cell + gap);

                if (entry.Custom != null)
                {
                    CustomRecipe recipe = entry.Custom;
                    string customCell = Button(ui, scroll, CustomCellPrefix + recipe.Key, ColCell, "craftmenu.custom " + recipe.Key, TL(x, y, cell, cell));
                    RecipeIcon(ui, customCell, recipe, Inset(cell * 0.1f));
                    if (!entry.Can)
                        Panel(ui, customCell, null, ColVeil, Inset(0f));
                    if (recipe.Amount > 1)
                        Label(ui, customCell, "x" + recipe.Amount, 10, FontBold, TextAnchor.LowerRight, ColDim, Inset(4f));
                    if (st.CustomKey == recipe.Key)
                        AddSelection(ui, customCell);
                    continue;
                }

                ItemBlueprint bp = entry.Bp;
                int id = bp.targetItem.itemid;
                bool isFav = favs.Contains(id);
                string cellName = Panel(ui, scroll, CellPrefix + id, ColCell, TL(x, y, cell, cell));
                // Decor under the hit layer (item icons ignore BlocksRaycast on some clients).
                Icon(ui, cellName, id, 0UL, Inset(cell * 0.1f), blocksRaycast: false);
                if (!entry.Can)
                    Panel(ui, cellName, null, ColVeil, Inset(0f), blocksRaycast: false);
                if (bp.amountToCreate > 1)
                    Label(ui, cellName, "x" + bp.amountToCreate, 10, FontBold, TextAnchor.LowerRight, ColDim, Inset(4f));
                if (string.IsNullOrEmpty(st.CustomKey) && id == st.SelectedItemId)
                    AddSelection(ui, cellName);

                // Transparent select hit; fav star appears only when hovering the corner control.
                AddCardHit(ui, cellName, id);
                AddFavStar(ui, cellName, id, isFav);
            }

            CommitPanel(player, ui, ref st.GridName, name);
        }

        private void DrawSearch(BasePlayer player, UiState st)
        {
            string name = NextPanel(st, UiSearch);
            string ph = name + ".Ph";
            string input = name + ".In";
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, name, ColSection, TL(GridX, SearchY, GridW, SearchH));
            Sprite(ui, name, "assets/icons/examine.png", ColDim, TL(8f, 7f, 16f, 16f));

            Label(ui, name, "Пошук", 13, FontReg, TextAnchor.MiddleLeft, "0.55 0.53 0.5 0.8", TL(30f, 0f, GridW - 70f, SearchH), ph);

            ui.Add(new CuiElement
            {
                Parent = name,
                Name = input,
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
                        Command = "craftmenu.search",
                        NeedsKeyboard = true,
                        PlaceholderId = ph,
                        PlaceholderParentId = name
                    },
                    TL(30f, 0f, GridW - 64f, SearchH)
                }
            });

            string clear = Button(ui, name, null, ColBtn, "craftmenu.searchclear", TL(GridW - 28f, 4f, 22f, 22f));
            Sprite(ui, clear, "assets/icons/close.png", ColText, Inset(5f));

            CommitPanel(player, ui, ref st.SearchName, name);
        }

        private const float QTile = 60f;
        private const float QGap = 6f;

        /// <summary>One queue tile: left click cancels (orange cross marker), Ctrl + left click moves it one step forward.</summary>
        private static void AddQueueTile(CuiElementContainer ui, string parent, CraftJob job, int index, float x, string name)
        {
            string t = Button(ui, parent, name, ColCell, "craftmenu.cancel " + index, TL(x, 7f, QTile, QTile));
            Icon(ui, t, job.ItemId, job.SkinId, Inset(7f));
            Label(ui, t, Seconds(Mathf.Max(0f, job.Remaining)) + "с", 11, FontBold, TextAnchor.UpperLeft, ColText, Inset(3f));
            Label(ui, t, "x" + job.ProduceAmount, 11, FontBold, TextAnchor.LowerRight, ColText, Inset(3f));
            Sprite(ui, t, "assets/icons/close.png", "0.93 0.45 0.10 0.95", Corner(3f, 3f, 13f, true, true));
            if (index == 0 && job.Total > 0.01f)
            {
                float done = Mathf.Clamp01(1f - job.Remaining / job.Total);
                Panel(ui, t, null, ColBlueEdge, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = F(done) + " 0", OffsetMin = "0 0", OffsetMax = "0 3" });
            }
        }

        private static float QueueTileX(int count, bool scroll)
        {
            // index 0 (the item being crafted) is the right-most tile
            float contentW = count * (QTile + QGap) + QGap;
            return (scroll ? contentW : LeftW) - QGap - QTile;
        }

        private void DrawQueue(BasePlayer player, UiState st)
        {
            string name = NextPanel(st, UiQueue);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, name, ColSection, TL(0f, QueueY, LeftW, QueueH));
            Label(ui, name, "ЧЕРГА ВИГОТОВЛЕННЯ", 30, FontBold, TextAnchor.MiddleCenter, ColFaint, Inset(0f));

            List<CraftJob> q = GetQueue(player);
            float pitch = QTile + QGap;
            int fit = Mathf.FloorToInt((LeftW - QGap) / pitch);
            bool scroll = q.Count > fit;
            string parent = name;
            if (scroll)
            {
                float contentW = q.Count * pitch + QGap;
                parent = name + ".Scroll";
                ui.Add(new CuiElement
                {
                    Parent = name,
                    Name = parent,
                    Components =
                    {
                        new CuiScrollViewComponent
                        {
                            Vertical = false,
                            Horizontal = true,
                            MovementType = UnityEngine.UI.ScrollRect.MovementType.Clamped,
                            Inertia = true,
                            DecelerationRate = 0.15f,
                            ScrollSensitivity = 30f,
                            // content is anchored to the RIGHT edge, so the first item is visible and the rest is scrolled in from the left
                            ContentTransform = new CuiRectTransform
                            {
                                AnchorMin = "1 0",
                                AnchorMax = "1 1",
                                OffsetMin = F(-contentW) + " 0",
                                OffsetMax = "0 0"
                            },
                            HorizontalScrollbar = Scrollbar()
                        },
                        Inset(0f)
                    }
                });
            }

            for (int i = 0; i < q.Count; i++)
            {
                float x = QueueTileX(q.Count, scroll) - i * pitch;
                string tileName = null;
                if (i == 0)
                {
                    tileName = name + ".f" + (++st.FrontGen);
                    st.QueueFront = tileName;
                }
                AddQueueTile(ui, parent, q[i], i, x, tileName);
            }

            st.QueueScroll = scroll;
            st.QueueSig = QueueSignature(q);
            st.QueueStruct = QueueStructure(q);
            CommitPanel(player, ui, ref st.QueueName, name);
        }

        /// <summary>Only the timer / progress of the front tile changed: redraw just that tile (the scroll position stays).</summary>
        private void UpdateQueueFront(BasePlayer player, UiState st)
        {
            List<CraftJob> q = GetQueue(player);
            if (q.Count == 0 || string.IsNullOrEmpty(st.QueueName))
            {
                DrawQueue(player, st);
                return;
            }

            string old = st.QueueFront;
            string fresh = st.QueueName + ".f" + (++st.FrontGen);
            string parent = st.QueueScroll ? st.QueueName + ".Scroll" : st.QueueName;
            var ui = new CuiElementContainer();
            AddQueueTile(ui, parent, q[0], 0, QueueTileX(q.Count, st.QueueScroll), fresh);
            st.QueueFront = fresh;
            st.QueueSig = QueueSignature(q);
            CuiHelper.AddUi(player, ui);
            if (!string.IsNullOrEmpty(old))
                CuiHelper.DestroyUi(player, old);
        }

        private void CmdCustom(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (!IsOpen(player)) return;
            CustomRecipe recipe = FindCustom(arg.GetString(0, ""));
            if (recipe == null) return;

            UiState st = GetState(player);
            bool same = st.CustomKey == recipe.Key;
            if (same && RegisterClick(st, "c" + recipe.Key))
            {
                CraftSelected(player, st);
                return;
            }
            if (!same)
                RegisterClick(st, "c" + recipe.Key);

            st.CustomKey = recipe.Key;
            st.SelectedItemId = 0;
            st.SkinId = recipe.SkinId;
            st.CraftCount = 1;

            CuiHelper.DestroyUi(player, UiSel);
            var ui = new CuiElementContainer();
            AddSelection(ui, CustomCellPrefix + recipe.Key);
            CuiHelper.AddUi(player, ui);
            DrawDetail(player, st);
        }

        private void RefreshCustomRecipes()
        {
            _custom.Clear();
            CollectRecipes("Saltpeter");
            CollectRecipes("AntiradSyringe");
            Puts("Custom crafts: " + _custom.Count);
        }

        private void CollectRecipes(string pluginName)
        {
            Plugin host = plugins.Find(pluginName);
            if (host == null) return;
            var list = host.Call("API_Recipes") as System.Collections.IEnumerable;
            if (list == null) return;

            foreach (object entry in list)
            {
                var data = entry as Dictionary<string, object>;
                if (data == null || !data.ContainsKey("itemid")) continue;

                var recipe = new CustomRecipe
                {
                    Key = data.ContainsKey("key") ? data["key"] as string : "custom",
                    ItemId = Convert.ToInt32(data["itemid"]),
                    SkinId = data.ContainsKey("skin") ? Convert.ToUInt64(data["skin"]) : 0UL,
                    Name = data.ContainsKey("name") ? data["name"] as string : "?",
                    Description = data.ContainsKey("description") ? data["description"] as string : string.Empty,
                    Info = data.ContainsKey("info") ? data["info"] as string : "Креслення не потрібне.",
                    Category = data.ContainsKey("category") ? data["category"] as string : "resources",
                    ReplacesVanilla = data.ContainsKey("replaces") && Convert.ToBoolean(data["replaces"]),
                    Workbench = data.ContainsKey("workbench") ? Math.Max(0, Convert.ToInt32(data["workbench"])) : 0,
                    Time = data.ContainsKey("time") ? Convert.ToSingle(data["time"]) : 1f,
                    Amount = data.ContainsKey("amount") ? Math.Max(1, Convert.ToInt32(data["amount"])) : 1
                };
                string create = data.ContainsKey("create") ? data["create"] as string : null;
                if (string.Equals(create, "saltpeter", StringComparison.Ordinal))
                    recipe.ApiPlugin = "Saltpeter";
                else if (!string.IsNullOrEmpty(create) && !string.Equals(create, "item", StringComparison.Ordinal))
                    recipe.ApiPlugin = create;
                var extraStats = data.ContainsKey("stats") ? data["stats"] as System.Collections.IEnumerable : null;
                if (extraStats != null)
                {
                    foreach (object line in extraStats)
                    {
                        string text = line as string;
                        if (!string.IsNullOrEmpty(text))
                            recipe.ExtraStats.Add(text);
                    }
                }
                if (string.IsNullOrEmpty(recipe.Category)) recipe.Category = "resources";
                if (recipe.ReplacesVanilla)
                {
                    ItemDefinition replaced = ItemManager.FindItemDefinition(recipe.ItemId);
                    if (replaced != null)
                        recipe.Category = CategoryKey(replaced.category);
                }

                var ingredients = data.ContainsKey("ingredients") ? data["ingredients"] as System.Collections.IEnumerable : null;
                if (ingredients != null)
                {
                    foreach (object ingEntry in ingredients)
                    {
                        var row = ingEntry as Dictionary<string, object>;
                        if (row == null) continue;
                        string shortname = row.ContainsKey("shortname") ? row["shortname"] as string : null;
                        ItemDefinition def = ItemManager.FindItemDefinition(shortname);
                        if (def == null) continue;
                        string named = row.ContainsKey("name") ? row["name"] as string : null;
                        recipe.Ingredients.Add(new CustomIngredient
                        {
                            ItemId = def.itemid,
                            SkinId = row.ContainsKey("skin") ? Convert.ToUInt64(row["skin"]) : 0UL,
                            Name = string.IsNullOrEmpty(named) ? GetDisplayName(def) : named,
                            Amount = Math.Max(1, Convert.ToInt32(row["amount"])),
                            StrictSkin = row.ContainsKey("strict") && Convert.ToBoolean(row["strict"])
                        });
                    }
                }

                if (recipe.ItemId != 0 && !string.IsNullOrEmpty(recipe.Key))
                    _custom.Add(recipe);
            }
        }

        private CustomRecipe ResolveCustom(UiState st)
        {
            CustomRecipe custom = FindCustom(st.CustomKey);
            if (custom != null) return custom;
            if (!IsReplaced(st.SelectedItemId)) return null;
            custom = FindReplacing(st.SelectedItemId);
            if (custom != null) st.CustomKey = custom.Key;
            return custom;
        }

        private CustomRecipe FindCustom(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < _custom.Count; i++)
            {
                if (_custom[i].Key == key)
                    return _custom[i];
            }
            return null;
        }

        private List<CustomRecipe> VisibleCustom(BasePlayer player, UiState st)
        {
            var result = new List<CustomRecipe>();
            if (_custom.Count == 0) return result;
            for (int i = 0; i < _custom.Count; i++)
            {
                if (ShowsCustom(_custom[i], player, st))
                    result.Add(_custom[i]);
            }
            return result;
        }

        private bool ShowsCustom(CustomRecipe recipe, BasePlayer player, UiState st)
        {
            if (recipe == null) return false;
            if (!string.IsNullOrEmpty(st.Search))
            {
                string q = st.Search.Trim();
                if (recipe.Name != null && recipe.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    return true;
                if (recipe.Description != null && recipe.Description.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    return true;
                return recipe.Key != null && recipe.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            if (st.Category == FavKey)
                return recipe.ReplacesVanilla && GetFavorites(player).Contains(recipe.ItemId);

            string cat = string.IsNullOrEmpty(recipe.Category) ? "resources" : recipe.Category;
            return st.Category == cat;
        }

        private bool IsReplaced(int itemId)
        {
            for (int i = 0; i < _custom.Count; i++)
            {
                if (_custom[i].ReplacesVanilla && _custom[i].ItemId == itemId)
                    return true;
            }
            return false;
        }

        private CustomRecipe FindReplacing(int itemId)
        {
            for (int i = 0; i < _custom.Count; i++)
            {
                if (_custom[i].ReplacesVanilla && _custom[i].ItemId == itemId)
                    return _custom[i];
            }
            return null;
        }

        private int CountReplaced(string category)
        {
            List<ItemBlueprint> list;
            if (!_byCategory.TryGetValue(category, out list) || list == null) return 0;
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i]?.targetItem != null && IsReplaced(list[i].targetItem.itemid))
                    n++;
            }
            return n;
        }

        private int CountCustom(string category)
        {
            int n = 0;
            for (int i = 0; i < _custom.Count; i++)
            {
                string cat = string.IsNullOrEmpty(_custom[i].Category) ? "resources" : _custom[i].Category;
                if (cat == category) n++;
            }
            return n;
        }

        private int MaxCraftableCustom(BasePlayer player, CustomRecipe recipe)
        {
            int max = _config.MaxCraftAmount;
            if (FreeCraftOn(player)) return max;
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                CustomIngredient ing = recipe.Ingredients[i];
                if (ing.Amount <= 0) continue;
                int can = ing.Amount <= 0 ? 0 : Mathf.FloorToInt(CountHaveSkinned(player, ing.ItemId, ing.SkinId, ing.StrictSkin) / (float)ing.Amount);
                if (can < max) max = can;
            }
            return Mathf.Max(0, max);
        }

        private bool TryEnqueueCustom(BasePlayer player, CustomRecipe recipe, int count)
        {
            if (!_config.Enabled || player == null || recipe == null) return false;
            count = Mathf.Clamp(count, 1, _config.MaxCraftAmount);
            bool free = FreeCraftOn(player);
            if (!free && recipe.Workbench > 0)
            {
                int wbHave = GetWorkbenchLevel(player);
                if (wbHave < recipe.Workbench)
                {
                    player.ChatMessage("[Craft] Потрібен верстак рівня " + recipe.Workbench + " (зараз " + wbHave + ").");
                    return false;
                }
            }
            if (!free && MaxCraftableCustom(player, recipe) < count)
            {
                player.ChatMessage("[Craft] Недостатньо ресурсів.");
                return false;
            }

            int produce = Math.Max(1, recipe.Amount) * count;

            // AdmCreative free craft: instant — no queue / craft time.
            if (free)
            {
                GiveCustom(player, new CraftJob
                {
                    ItemId = recipe.ItemId,
                    SkinId = recipe.SkinId,
                    CustomKey = recipe.Key,
                    ProduceAmount = produce
                });
                return true;
            }

            float timeEach = Mathf.Max(0.1f, recipe.Time);
            List<CraftJob> queue = GetQueue(player);
            float queued = queue.Sum(j => j.Remaining);
            if (_config.MaxQueueSeconds > 0f && queued + timeEach * count > _config.MaxQueueSeconds)
            {
                player.ChatMessage("[Craft] Черга заповнена.");
                return false;
            }

            var refund = new List<ItemAmountSnapshot>();
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                CustomIngredient ing = recipe.Ingredients[i];
                int need = ing.Amount * count;
                int taken = TakeSkinned(player, ing.ItemId, ing.SkinId, need, ing.StrictSkin);
                if (taken < need)
                {
                    foreach (var snap in refund)
                        GiveOrDrop(player, snap.ItemId, snap.Amount, snap.SkinId);
                    if (taken > 0) GiveOrDrop(player, ing.ItemId, taken, ing.SkinId);
                    player.ChatMessage("[Craft] Не вдалося забрати інгредієнти.");
                    return false;
                }
                refund.Add(new ItemAmountSnapshot { ItemId = ing.ItemId, SkinId = ing.SkinId, Amount = need });
            }

            queue.Add(new CraftJob
            {
                ItemId = recipe.ItemId,
                SkinId = recipe.SkinId,
                CustomKey = recipe.Key,
                ProduceAmount = produce,
                Remaining = timeEach * count,
                Total = timeEach * count,
                Refund = refund
            });
            EnsureQueueTicker(player);
            return true;
        }

        private void GiveCustom(BasePlayer player, CraftJob job)
        {
            CustomRecipe recipe = FindCustom(job.CustomKey);
            int left = Math.Max(1, job.ProduceAmount);

            // API_Create may return one Item; still split by stackable when handing out.
            if (recipe != null && !string.IsNullOrEmpty(recipe.ApiPlugin))
            {
                for (int guard = 0; left > 0 && guard < 64; guard++)
                {
                    ItemDefinition def = ItemManager.FindItemDefinition(job.ItemId);
                    int maxStack = def != null && def.stackable > 0 ? def.stackable : left;
                    int take = left > maxStack ? maxStack : left;
                    Item item = CreateCraftResult(recipe, job, take);
                    if (item == null)
                    {
                        player.ChatMessage("[Craft] Помилка видачі предмета.");
                        return;
                    }
                    if (item.amount > maxStack)
                        item.amount = maxStack;
                    left -= Mathf.Max(1, item.amount);
                    if (!player.inventory.GiveItem(item))
                        item.Drop(player.GetDropPosition(), player.GetDropVelocity());
                }
                return;
            }

            GiveOrDrop(player, job.ItemId, left, job.SkinId);
        }

        private Item CreateCraftResult(CustomRecipe recipe, CraftJob job, int amount)
        {
            if (recipe != null && !string.IsNullOrEmpty(recipe.ApiPlugin))
            {
                Plugin host = plugins.Find(recipe.ApiPlugin);
                Item created = host?.Call("API_Create", amount) as Item;
                if (created != null)
                    return created;

                created = ItemManager.CreateByItemID(job.ItemId, amount, job.SkinId);
                if (created != null)
                {
                    created.name = recipe.Name;
                    created.MarkDirty();
                }
                return created;
            }

            return ItemManager.CreateByItemID(job.ItemId, amount, job.SkinId);
        }

        private int CountHaveSkinned(BasePlayer player, int itemId, ulong skin, bool strict)
        {
            if (player?.inventory == null) return 0;
            if (skin == 0UL && !strict) return player.inventory.GetAmount(itemId);
            return CountContainer(player.inventory.containerMain, itemId, skin)
                   + CountContainer(player.inventory.containerBelt, itemId, skin)
                   + CountContainer(player.inventory.containerWear, itemId, skin);
        }

        private static int CountContainer(ItemContainer container, int itemId, ulong skin)
        {
            if (container?.itemList == null) return 0;
            int total = 0;
            for (int i = 0; i < container.itemList.Count; i++)
            {
                Item it = container.itemList[i];
                if (it?.info == null || it.info.itemid != itemId || it.skin != skin) continue;
                total += it.amount;
            }
            return total;
        }

        private static int TakeSkinned(BasePlayer player, int itemId, ulong skin, int amount, bool strict)
        {
            if (player?.inventory == null || amount <= 0) return 0;
            if (skin == 0UL && !strict) return player.inventory.Take(null, itemId, amount);

            int left = amount;
            ItemContainer[] boxes =
            {
                player.inventory.containerMain,
                player.inventory.containerBelt,
                player.inventory.containerWear
            };
            for (int b = 0; b < boxes.Length && left > 0; b++)
            {
                ItemContainer container = boxes[b];
                if (container?.itemList == null) continue;
                for (int i = container.itemList.Count - 1; i >= 0 && left > 0; i--)
                {
                    Item it = container.itemList[i];
                    if (it?.info == null || it.info.itemid != itemId || it.skin != skin) continue;
                    int take = Mathf.Min(left, it.amount);
                    if (take >= it.amount)
                    {
                        it.RemoveFromContainer();
                        it.Remove();
                    }
                    else
                    {
                        it.amount -= take;
                        it.MarkDirty();
                    }
                    left -= take;
                }
            }
            return amount - left;
        }

        private void DrawCustomDetail(CuiElementContainer ui, BasePlayer player, UiState st, CustomRecipe recipe, string detail)
        {
            string h = Panel(ui, detail, detail + ".H", ColSection, TL(0f, 0f, RightW, HeaderH));
            string iconBox = Panel(ui, h, null, ColCell, TL(12f, 12f, 104f, 104f));
            RecipeIcon(ui, iconBox, recipe, Inset(8f));
            Label(ui, h, (recipe.Name ?? "Селітра").ToUpper(), 22, FontBold, TextAnchor.MiddleLeft, ColText, TL(128f, 10f, RightW - 140f, 36f));

            bool free = FreeCraftOn(player);
            string timeBox = Panel(ui, h, null, ColRow, TL(128f, 52f, 100f, 26f));
            Sprite(ui, timeBox, "assets/icons/stopwatch.png", ColDim, TL(6f, 5f, 16f, 16f));
            Label(ui, timeBox, Seconds(free ? 0f : recipe.Time) + " СЕК", 13, FontBold, TextAnchor.MiddleLeft, ColText, TL(28f, 0f, 70f, 26f));
            string amountBox = Panel(ui, h, null, ColRow, TL(234f, 52f, 64f, 26f));
            Label(ui, amountBox, "+" + Math.Max(1, recipe.Amount), 13, FontBold, TextAnchor.MiddleCenter, ColText, Inset(0f));

            int wbNeed = recipe.Workbench;
            int wbHave = GetWorkbenchLevel(player);
            bool wbLow = !free && wbNeed > 0 && wbHave < wbNeed;
            if (wbNeed > 0)
            {
                string wbBox = Panel(ui, h, null, ColRow, TL(304f, 52f, 120f, 26f));
                Label(ui, wbBox, "ВЕРСТАК " + wbNeed, 13, FontBold, TextAnchor.MiddleCenter, wbLow ? ColRed : ColText, Inset(0f));
            }

            ItemDefinition made = ItemManager.FindItemDefinition(recipe.ItemId);
            List<InfoStat> stats = CollectInfoStats(made);
            for (int s = 0; s < recipe.ExtraStats.Count; s++)
                AddStat(stats, recipe.ExtraStats[s], false);
            bool hasStats = stats.Count > 0;
            string desc = recipe.Description ?? string.Empty;
            if (hasStats && desc.Length > 110) desc = desc.Substring(0, 107) + "...";
            Label(ui, h, desc, 12, FontReg, TextAnchor.UpperLeft, ColDim, TL(128f, 86f, RightW - 140f, hasStats ? 28f : 66f));
            if (hasStats)
                DrawStatBox(ui, h, stats, wbLow, wbLow ? "Потрібен верстак " + wbNeed + " рівня." : null);

            string ingredients = Panel(ui, detail, detail + ".I", ColSection, TL(0f, IngY, RightW, IngH));
            Label(ui, ingredients, "КІЛЬКІСТЬ", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(12f, 6f, 86f, 20f));
            Label(ui, ingredients, "ТИП ПРЕДМЕТУ", 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(104f, 6f, 250f, 20f));
            Label(ui, ingredients, "ВСЬОГО", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(360f, 6f, 86f, 20f));
            Label(ui, ingredients, "Є", 11, FontBold, TextAnchor.MiddleCenter, ColDim, TL(452f, 6f, 94f, 20f));
            for (int i = 0; i < recipe.Ingredients.Count && i < 5; i++)
            {
                CustomIngredient ing = recipe.Ingredients[i];
                int total = ing.Amount * st.CraftCount;
                int have = CountHaveSkinned(player, ing.ItemId, ing.SkinId, ing.StrictSkin);
                string col = have >= total ? ColText : ColRed;
                string row = Panel(ui, ingredients, null, i % 2 == 0 ? ColRow : ColRowAlt, TL(8f, 30f + i * 24f, RightW - 16f, 22f));
                Label(ui, row, ing.Amount.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(4f, 0f, 86f, 22f));
                Icon(ui, row, ing.ItemId, ing.SkinId, TL(96f, 2f, 18f, 18f));
                Label(ui, row, ing.Name ?? "?", 12, FontReg, TextAnchor.MiddleLeft, col, TL(120f, 0f, 220f, 22f));
                Label(ui, row, total.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(352f, 0f, 86f, 22f));
                Label(ui, row, have.ToString(), 12, FontBold, TextAnchor.MiddleCenter, col, TL(444f, 0f, 94f, 22f));
            }

            string controls = Panel(ui, detail, detail + ".C", ColSection, TL(0f, CtrlY, RightW, CtrlH));
            int max = MaxCraftableCustom(player, recipe);
            string minus = Button(ui, controls, null, ColBtn, "craftmenu.qty sub 1", TL(6f, 6f, 30f, 30f));
            Sprite(ui, minus, "assets/icons/subtract.png", ColText, Inset(8f));
            string qtyBox = Panel(ui, controls, null, ColRow, TL(40f, 6f, 64f, 30f));
            ui.Add(new CuiElement
            {
                Parent = qtyBox,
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
                        Command = "craftmenu.qty set",
                        NeedsKeyboard = true
                    },
                    Inset(0f)
                }
            });
            string plus = Button(ui, controls, null, ColBtn, "craftmenu.qty add 1", TL(108f, 6f, 30f, 30f));
            Sprite(ui, plus, "assets/icons/add.png", ColText, Inset(8f));
            string maxBtn = Button(ui, controls, null, ColBtn, "craftmenu.qty max", TL(142f, 6f, 30f, 30f));
            Sprite(ui, maxBtn, "assets/icons/maximum.png", ColText, Inset(7f));
            Label(ui, controls, "МАКС: " + max, 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(182f, 0f, 100f, CtrlH));
            bool canCraft = max >= st.CraftCount && (FreeCraftOn(player) || recipe.Workbench <= GetWorkbenchLevel(player));
            string craft = Button(ui, controls, null, canCraft ? ColGreen : ColDisabled, "craftmenu.craft", TL(RightW - 206f, 4f, 200f, 34f));
            Label(ui, craft, "СТВОРИТИ", 18, FontBold, TextAnchor.MiddleCenter, canCraft ? ColGreenText : ColDim, Inset(0f));
        }

        private void DrawDetail(BasePlayer player, UiState st)
        {
            string detail = NextPanel(st, UiDetail);
            var ui = new CuiElementContainer();
            Panel(ui, UiMain, detail, "0 0 0 0", TL(RightX, 0f, RightW, MainH));

            CustomRecipe custom = ResolveCustom(st);
            if (custom != null)
            {
                DrawCustomDetail(ui, player, st, custom, detail);
                CommitPanel(player, ui, ref st.DetailName, detail);
                return;
            }

            ItemBlueprint bp = FindBp(st.SelectedItemId);
            if (bp?.targetItem == null)
            {
                Panel(ui, detail, null, ColSection, Inset(0f));
                Label(ui, detail, "Обери предмет", 18, FontBold, TextAnchor.MiddleCenter, ColDim, Inset(0f));
                CommitPanel(player, ui, ref st.DetailName, detail);
                return;
            }

            ItemDefinition def = bp.targetItem;
            DrawHeader(ui, player, st, bp, detail);
            DrawSkins(ui, player, st, def, detail);
            DrawIngredients(ui, player, st, bp, detail);
            DrawControls(ui, player, st, bp, detail);
            CommitPanel(player, ui, ref st.DetailName, detail);
        }

        private void DrawHeader(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp, string detail)
        {
            ItemDefinition def = bp.targetItem;
            string h = Panel(ui, detail, detail + ".H", ColSection, TL(0f, 0f, RightW, HeaderH));

            string iconBox = Panel(ui, h, null, ColCell, TL(12f, 12f, 104f, 104f));
            Icon(ui, iconBox, def.itemid, st.SkinId, Inset(8f));

            // Match left content inset (12). Height like other header chips; width hugs star+text.
            const float favPad = 12f;
            const float favW = 98f;
            const float favH = 30f;
            Label(ui, h, GetDisplayName(def).ToUpper(), 22, FontBold, TextAnchor.MiddleLeft, ColText,
                TL(128f, 10f, RightW - favPad - favW - 128f - 8f, 36f));

            bool fav = IsFavorite(player, def.itemid);
            string favBtn = Button(ui, h, null, fav ? "0.45 0.38 0.14 0.7" : ColBtn, "craftmenu.fav " + def.itemid,
                TL(RightW - favPad - favW, 10f, favW, favH));
            // Equal side pads (~8); star vertically centered with the label.
            Sprite(ui, favBtn, "assets/icons/star.png", fav ? ColStar : ColDim, TL(8f, (favH - 16f) * 0.5f, 16f, 16f), blocksRaycast: false);
            Label(ui, favBtn, "УЛЮБЛЕНЕ", 11, FontBold, TextAnchor.MiddleLeft, fav ? ColText : ColDim, TL(28f, 0f, favW - 36f, favH));

            string timeBox = Panel(ui, h, null, ColRow, TL(128f, 52f, 100f, 26f));
            Sprite(ui, timeBox, "assets/icons/stopwatch.png", ColDim, TL(6f, 5f, 16f, 16f));
            Label(ui, timeBox, Seconds(CraftSeconds(player, bp)) + " СЕК", 13, FontBold, TextAnchor.MiddleLeft, ColText, TL(28f, 0f, 70f, 26f));

            string amountBox = Panel(ui, h, null, ColRow, TL(234f, 52f, 64f, 26f));
            Label(ui, amountBox, "+" + (bp.amountToCreate > 0 ? bp.amountToCreate : 1), 13, FontBold, TextAnchor.MiddleCenter, ColText, Inset(0f));

            int wbNeed = bp.workbenchLevelRequired;
            int wbHave = GetWorkbenchLevel(player);
            if (wbNeed > 0)
            {
                string wbBox = Panel(ui, h, null, ColRow, TL(304f, 52f, 120f, 26f));
                Label(ui, wbBox, "ВЕРСТАК " + wbNeed, 13, FontBold, TextAnchor.MiddleCenter, wbHave >= wbNeed ? ColText : ColRed, Inset(0f));
            }

            List<InfoStat> stats = CollectInfoStats(def);
            bool hasStats = stats.Count > 0;
            string desc = GetDescription(def);
            int descLimit = hasStats ? 110 : 260;
            if (desc.Length > descLimit) desc = desc.Substring(0, descLimit - 3) + "...";
            Label(ui, h, desc, 12, FontReg, TextAnchor.UpperLeft, ColDim, TL(128f, 86f, RightW - 140f, hasStats ? 28f : 66f));

            bool locked = !PlayerCanSeeBp(player, bp);
            bool wbLow = !FreeCraftOn(player) && wbNeed > 0 && wbHave < wbNeed;
            if (!hasStats)
                return;

            string warn = null;
            if (locked) warn = "Креслення не вивчено.";
            else if (wbLow) warn = "Потрібен верстак " + wbNeed + " рівня.";
            DrawStatBox(ui, h, stats, locked || wbLow, warn);
        }

        private static void DrawStatBox(CuiElementContainer ui, string parent, List<InfoStat> stats, bool warnBox, string warn)
        {
            string infoBox = Panel(ui, parent, null, warnBox ? ColWarnBox : ColRow, TL(12f, 118f, RightW - 24f, 98f));
            Sprite(ui, infoBox, "assets/icons/info.png", ColDim, TL(10f, 4f, 14f, 14f));
            Label(ui, infoBox, "ІНФОРМАЦІЯ", 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(30f, 2f, 200f, 16f));
            float top = 20f;
            if (!string.IsNullOrEmpty(warn))
            {
                Label(ui, infoBox, warn, 11, FontBold, TextAnchor.MiddleLeft, ColRed, TL(10f, top, RightW - 44f, 14f));
                top = 34f;
            }

            int fit = Mathf.Max(1, Mathf.FloorToInt((94f - top) / 14f) * 2);
            for (int i = 0; i < stats.Count && i < fit; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Label(ui, infoBox, stats[i].Text, 11, FontReg, TextAnchor.MiddleLeft, stats[i].Bad ? ColRed : ColText,
                    TL(10f + col * 264f, top + row * 14f, 250f, 14f));
            }
        }

        private struct InfoStat
        {
            public string Text;
            public bool Bad;
        }

        private List<InfoStat> CollectInfoStats(ItemDefinition def)
        {
            var list = new List<InfoStat>();
            if (def == null) return list;
            try
            {
                ProjectileWeaponMod attachment = WeaponModOf(def);
                if (attachment != null)
                {
                    AddWeaponModStats(list, attachment);
                    return list;
                }

                switch (CategoryKey(def.category))
                {
                    case "attire": AddArmorStats(list, def); break;
                    case "weapon": AddWeaponStats(list, def); break;
                    case "food":
                    case "medical": AddConsumeStats(list, def); break;
                    case "electrical": AddPowerStats(list, def); break;
                }
            }
            catch
            {
                list.Clear();
            }
            return list;
        }

        private static void AddStat(List<InfoStat> list, string text, bool bad)
        {
            if (string.IsNullOrEmpty(text) || list.Count >= 10) return;
            list.Add(new InfoStat { Text = text, Bad = bad });
        }

        private static void AddArmorStats(List<InfoStat> list, ItemDefinition def)
        {
            ItemModWearable wear = def.ItemModWearable;
            ProtectionProperties prot = wear != null ? wear.protectionProperties : null;
            if (prot == null) return;
            AddArmor(list, prot, Rust.DamageType.Bullet, "Кулі");
            AddArmor(list, prot, Rust.DamageType.Slash, "Рубаюча");
            AddArmor(list, prot, Rust.DamageType.Blunt, "Ударна");
            AddArmor(list, prot, Rust.DamageType.Bite, "Укус");
            AddArmor(list, prot, Rust.DamageType.Stab, "Колота");
            AddArmor(list, prot, Rust.DamageType.Arrow, "Стріли");
            AddArmor(list, prot, Rust.DamageType.Explosion, "Вибух");
            AddArmor(list, prot, Rust.DamageType.RadiationExposure, "Радіація");
            AddArmor(list, prot, Rust.DamageType.ColdExposure, "Холод");
            AddArmor(list, prot, Rust.DamageType.Heat, "Спека");
        }

        private static void AddArmor(List<InfoStat> list, ProtectionProperties prot, Rust.DamageType type, string label)
        {
            float value = prot.Get(type);
            if (Mathf.Abs(value) < 0.01f) return;
            int pct = Mathf.RoundToInt(value * 100f);
            if (pct == 0) return;
            AddStat(list, label + " " + pct + "%", pct < 0);
        }

        private static ProjectileWeaponMod WeaponModOf(ItemDefinition def)
        {
            ItemModEntity mod = def.ItemModEntity != null ? def.ItemModEntity : def.GetComponent<ItemModEntity>();
            if (mod == null || mod.entityPrefab == null)
                return null;
            return mod.entityPrefab.GetEntity() as ProjectileWeaponMod;
        }

        private static void AddWeaponModStats(List<InfoStat> list, ProjectileWeaponMod mod)
        {
            int before = list.Count;
            AddModPercent(list, "Темп вогню", mod.repeatDelay, true, true);
            AddModPercent(list, "Шкода", mod.projectileDamage, false, true);
            AddModPercent(list, "Швидкість", mod.projectileVelocity, false, true);
            AddModPercent(list, "Дальність", mod.projectileDistance, false, true);
            AddModPercent(list, "Віддача", mod.recoil, false, false);
            AddModPercent(list, "Розкид", mod.sightAimCone, false, false);
            int sight;
            int hip;
            bool hasSight = TryModPercent(mod.sightAimCone, out sight);
            if (TryModPercent(mod.hipAimCone, out hip) && (!hasSight || hip != sight))
                AddModPercent(list, "Від стегна", mod.hipAimCone, false, false);
            AddModPercent(list, "Хитання", mod.aimsway, false, false);
            AddModPercent(list, "Магазин", mod.magazineCapacity, false, true);
            if (mod.zoomAmountDisplayOnly > 1.01f)
            {
                string zoom = mod.zoomAmountDisplayOnly >= 10f
                    ? Mathf.RoundToInt(mod.zoomAmountDisplayOnly).ToString()
                    : mod.zoomAmountDisplayOnly.ToString("0.#");
                AddStat(list, "Зум " + zoom + "×", false);
            }
            if (mod.burstCount > 1)
                AddStat(list, "Черга " + mod.burstCount, false);
            if (mod.isSilencer)
                AddStat(list, "Глушить постріл", false);
            if (list.Count == before && mod.isLight)
                AddStat(list, "Ліхтарик", false);
        }

        private static void AddModPercent(List<InfoStat> list, string label, ProjectileWeaponMod.Modifier mod, bool invert, bool positiveIsGood)
        {
            int percent;
            if (!TryModPercent(mod, out percent))
                return;
            if (invert)
                percent = -percent;
            if (percent == 0)
                return;
            AddStat(list, label + " " + (percent > 0 ? "+" : "") + percent + "%", positiveIsGood ? percent < 0 : percent > 0);
        }

        private static bool TryModPercent(ProjectileWeaponMod.Modifier mod, out int percent)
        {
            percent = 0;
            if (!mod.enabled)
                return false;
            float value = 0f;
            if (Mathf.Abs(mod.scalar - 1f) >= 0.001f)
                value += (mod.scalar - 1f) * 100f;
            if (Mathf.Abs(mod.offset) >= 0.001f)
                value += mod.offset * 100f;
            if (Mathf.Abs(value) < 0.5f)
                return false;
            percent = Mathf.RoundToInt(value);
            return percent != 0;
        }

        private static void AddWeaponStats(List<InfoStat> list, ItemDefinition def)
        {
            ItemModEntity mod = def.ItemModEntity;
            if (mod == null || mod.entityPrefab == null) return;
            BaseEntity ent = mod.entityPrefab.GetEntity();
            if (ent == null) return;

            BaseProjectile gun = ent as BaseProjectile;
            if (gun != null)
            {
                AddGunStats(list, gun);
                return;
            }

            BaseMelee melee = ent as BaseMelee;
            if (melee != null)
                AddMeleeStats(list, melee);
        }

        private static void AddGunStats(List<InfoStat> list, BaseProjectile gun)
        {
            int pellets = 1;
            float damage = GunDamage(gun, out pellets);
            if (damage > 0.5f)
            {
                string text = "Шкода " + Mathf.RoundToInt(damage);
                if (pellets > 1) text += " ×" + pellets;
                AddStat(list, text, false);
            }

            int cap = 0;
            if (gun.primaryMagazine != null)
            {
                cap = gun.primaryMagazine.capacity;
                if (cap <= 0) cap = gun.primaryMagazine.definition.builtInSize;
            }
            if (cap > 1) AddStat(list, "Магазин " + cap, false);
            if (gun.repeatDelay > 0.02f)
            {
                float rate = 1f / gun.repeatDelay;
                AddStat(list, "Постріли/с " + (rate >= 10f ? rate.ToString("0") : rate.ToString("0.#")), false);
            }
            if (gun.aimCone > 0.01f) AddStat(list, "Розкид " + gun.aimCone.ToString("0.##") + "°", false);
            if (gun.reloadTime > 0.2f) AddStat(list, "Перезарядка " + gun.reloadTime.ToString("0.#") + " с", false);
            if (gun.effectiveRange > 1f) AddStat(list, "Дальність " + Mathf.RoundToInt(gun.effectiveRange) + " м", false);
        }

        private static float GunDamage(BaseProjectile gun, out int pellets)
        {
            pellets = 1;
            ItemDefinition ammoDef = gun.primaryMagazine != null ? gun.primaryMagazine.ammoType : null;
            ItemModProjectile ammo = ammoDef != null ? ammoDef.GetComponent<ItemModProjectile>() : null;
            if (ammo == null || ammo.projectileObject == null) return 0f;
            pellets = Mathf.Max(1, ammo.numProjectiles);
            GameObject go = ammo.projectileObject.Get();
            Projectile projectile = go != null ? go.GetComponent<Projectile>() : null;
            if (projectile == null || projectile.damageTypes == null) return 0f;
            float sum = 0f;
            for (int i = 0; i < projectile.damageTypes.Count; i++)
                sum += projectile.damageTypes[i].amount;
            return sum * Mathf.Max(0.01f, gun.damageScale);
        }

        private static void AddMeleeStats(List<InfoStat> list, BaseMelee melee)
        {
            if (melee.damageTypes != null)
            {
                for (int i = 0; i < melee.damageTypes.Count; i++)
                {
                    Rust.DamageTypeEntry entry = melee.damageTypes[i];
                    if (entry.amount < 0.5f) continue;
                    AddStat(list, MeleeLabel(entry.type) + " " + Mathf.RoundToInt(entry.amount), false);
                }
            }
            if (melee.maxDistance > 0.05f) AddStat(list, "Дальність " + melee.maxDistance.ToString("0.#") + " м", false);
            if (melee.repeatDelay > 0.05f) AddStat(list, "Інтервал " + melee.repeatDelay.ToString("0.#") + " с", false);
        }

        private static string MeleeLabel(Rust.DamageType type)
        {
            switch (type)
            {
                case Rust.DamageType.Slash: return "Рубаюча";
                case Rust.DamageType.Blunt: return "Ударна";
                case Rust.DamageType.Stab: return "Колота";
                case Rust.DamageType.Bite: return "Укус";
                default: return "Шкода";
            }
        }

        private static void AddConsumeStats(List<InfoStat> list, ItemDefinition def)
        {
            ItemModConsumable mod = def.ItemModConsumable;
            if (mod != null && mod.effects != null)
            {
                for (int i = 0; i < mod.effects.Count; i++)
                {
                    ItemModConsumable.ConsumableEffect fx = mod.effects[i];
                    if (Mathf.Abs(fx.amount) < 0.05f) continue;
                    string label = ConsumeLabel(fx.type);
                    if (label == null) continue;
                    AddStat(list, label + " " + FormatSigned(fx.amount), false);
                }
            }
            if (list.Count > 0 || def.ItemModEntity == null || def.ItemModEntity.entityPrefab == null) return;
            BaseEntity ent = def.ItemModEntity.entityPrefab.GetEntity();
            MedicalTool tool = ent as MedicalTool;
            if (tool == null) return;
            if (tool.healDurationSelf > 0.05f) AddStat(list, "На собі " + tool.healDurationSelf.ToString("0.#") + " с", false);
            if (tool.canRevive) AddStat(list, "Піднімає пораненого", false);
        }

        private static string ConsumeLabel(MetabolismAttribute.Type type)
        {
            switch (type)
            {
                case MetabolismAttribute.Type.Calories: return "Калорії";
                case MetabolismAttribute.Type.Hydration: return "Вода";
                case MetabolismAttribute.Type.Health: return "Здоров'я";
                case MetabolismAttribute.Type.HealthOverTime: return "Відновлення";
                case MetabolismAttribute.Type.Bleeding: return "Кровотеча";
                case MetabolismAttribute.Type.Poison: return "Отрута";
                case MetabolismAttribute.Type.Radiation: return "Радіація";
                default: return null;
            }
        }

        private static string FormatSigned(float amount)
        {
            float abs = Mathf.Abs(amount);
            string num = abs >= 10f ? Mathf.RoundToInt(abs).ToString() : abs.ToString("0.#");
            return (amount > 0f ? "+" : "-") + num;
        }

        private static void AddPowerStats(List<InfoStat> list, ItemDefinition def)
        {
            ItemModDeployable deploy = def.GetComponent<ItemModDeployable>();
            if (deploy == null || deploy.entityPrefab == null) return;
            BaseEntity ent = deploy.entityPrefab.GetEntity();
            IOEntity io = ent as IOEntity;
            if (io == null) return;
            int use = io.ConsumptionAmount();
            int output = io.MaximalPowerOutput();
            if (use > 0) AddStat(list, "Споживання " + use, false);
            if (output > 0) AddStat(list, "Видача " + output, false);
            ElectricBattery battery = io as ElectricBattery;
            if (battery != null && battery.maxCapactiySeconds > 1f)
                AddStat(list, "Ємність " + Mathf.RoundToInt(battery.maxCapactiySeconds), false);
        }

        private void DrawSkins(CuiElementContainer ui, BasePlayer player, UiState st, ItemDefinition def, string detail)
        {
            string s = Panel(ui, detail, detail + ".S", ColSection, TL(0f, SkinsY, RightW, SkinsH));
            Label(ui, s, "SKINS", 12, FontBold, TextAnchor.MiddleLeft, ColDim, TL(12f, 4f, 200f, 20f));

            var skins = new List<SkinEntry> { new SkinEntry { SkinId = 0UL, Name = "ЗА ЗАМОВЧУВАННЯМ" } };
            skins.AddRange(GetOwnedSkins(player, def));

            const float tile = 66f;
            const float gap = 10f;
            float viewW = RightW - 24f;
            float contentW = Mathf.Max(viewW, skins.Count * (tile + gap) - gap);
            string scroll = detail + ".S.Scroll";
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
                string t = Button(ui, scroll, null, ColCell, "craftmenu.skin " + sk.SkinId, TL(x, 0f, tile, tile));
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

        private void DrawIngredients(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp, string detail)
        {
            string p = Panel(ui, detail, detail + ".I", ColSection, TL(0f, IngY, RightW, IngH));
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

        private void DrawControls(CuiElementContainer ui, BasePlayer player, UiState st, ItemBlueprint bp, string detail)
        {
            string c = Panel(ui, detail, detail + ".C", ColSection, TL(0f, CtrlY, RightW, CtrlH));
            int max = MaxCraftable(player, bp);

            string minus = Button(ui, c, null, ColBtn, "craftmenu.qty sub 1", TL(6f, 6f, 30f, 30f));
            Sprite(ui, minus, "assets/icons/subtract.png", ColText, Inset(8f));

            string qtyBox = Panel(ui, c, null, ColRow, TL(40f, 6f, 64f, 30f));
            ui.Add(new CuiElement
            {
                Parent = qtyBox,
                Name = detail + ".Qty",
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
                        Command = "craftmenu.qty set",
                        NeedsKeyboard = true
                    },
                    Inset(0f)
                }
            });

            string plus = Button(ui, c, null, ColBtn, "craftmenu.qty add 1", TL(108f, 6f, 30f, 30f));
            Sprite(ui, plus, "assets/icons/add.png", ColText, Inset(8f));

            string maxBtn = Button(ui, c, null, ColBtn, "craftmenu.qty max", TL(142f, 6f, 30f, 30f));
            Sprite(ui, maxBtn, "assets/icons/maximum.png", ColText, Inset(7f));

            Label(ui, c, "МАКС: " + max, 11, FontBold, TextAnchor.MiddleLeft, ColDim, TL(182f, 0f, 100f, CtrlH));

            bool free = FreeCraftOn(player);
            bool canCraft = HasBlueprint(player, bp.targetItem)
                            && (free || bp.workbenchLevelRequired <= 0 || GetWorkbenchLevel(player) >= bp.workbenchLevelRequired)
                            && max >= st.CraftCount;
            string craft = Button(ui, c, null, canCraft ? ColGreen : ColDisabled, "craftmenu.craft", TL(RightW - 206f, 4f, 200f, 34f));
            Label(ui, craft, "СТВОРИТИ", 18, FontBold, TextAnchor.MiddleCenter, canCraft ? ColGreenText : ColDim, Inset(0f));
        }

        #endregion
    }
}
