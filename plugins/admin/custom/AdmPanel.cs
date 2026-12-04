using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using Rust.Ai.Gen2;
using UnityEngine;
using UnityEngine.AI;

namespace Oxide.Plugins
{
    [Info("Adm Panel", "Hazyava", "3.2.5")]
    [Description("Admin CUI (the only way to use admin tools): Main, Tools, World, Spawn, Players.")]
    public class AdmPanel : RustPlugin
    {
        [PluginReference] private Plugin HazyavaBot;
        #region Constants

        private const string UiRoot = "AdmPanel.Root";
        private const string UiCard = "AdmPanel.Card";
        private const string UiHeader = "AdmPanel.Header";
        private const string UiTabs = "AdmPanel.Tabs";
        private const string UiBody = "AdmPanel.Body";
        private const string UiFooter = "AdmPanel.Footer";
        private const string UiPlList = "AdmPanel.Pl.List";
        private const string UiPlDetail = "AdmPanel.Pl.Detail";
        private const string UiSpCats = "AdmPanel.Sp.Cats";
        private const string UiSpTop = "AdmPanel.Sp.Top";
        private const string UiSpQty = "AdmPanel.Sp.Qty";
        private const string UiSpPg = "AdmPanel.Sp.Pg";
        private const string UiSpGrid = "AdmPanel.Sp.Grid";

        // players tab geometry
        private const float PlListW = 280f;
        private const float PlDetailW = 1048f - PlListW - 12f;

        private const string Font = "robotocondensed-regular.ttf";
        private const string FontBold = "robotocondensed-bold.ttf";

        private const float CardW = 1080f;
        private const float CardH = 620f;

        private const string ColCard = "0.075 0.075 0.075 0.98";
        private const string ColHeader = "0.10 0.10 0.10 1";
        private const string ColSection = "0.115 0.115 0.115 1";
        private const string ColRow = "0.16 0.16 0.16 1";
        private const string ColRowOff = "0.125 0.125 0.125 1";
        private const string ColRowSel = "0.20 0.17 0.10 1";
        private const string ColBtn = "0.21 0.21 0.21 1";
        private const string ColTabIdle = "0.12 0.12 0.12 1";
        private const string ColTabOn = "0.17 0.17 0.17 1";
        private const string ColLine = "0.30 0.30 0.30 1";
        private const string ColText = "0.93 0.93 0.93 1";
        private const string ColDim = "0.55 0.55 0.55 1";
        private const string ColAccent = "0.96 0.68 0.22 1";
        private const string ColSwOn = "0.24 0.62 0.36 1";
        private const string ColSwOff = "0.33 0.33 0.33 1";
        private const string ColSwLock = "0.19 0.19 0.19 1";
        private const string ColKnob = "0.96 0.96 0.96 1";
        private const string ColDanger = "0.45 0.17 0.17 1";
        private const string ColDangerHot = "0.72 0.20 0.20 1";
        private const string ColGood = "0.20 0.45 0.28 1";
        private const string ColInput = "0.06 0.06 0.06 1";

        private const int SpawnCols = 7;
        private const int SpawnRows = 3;
        private const int PlayersPerPage = 8;

        private static readonly int[] QtyOptions = { 1, 10, 100, 1000 };

        #endregion

        #region State

        [PluginReference] private Plugin AdmTool;
        [PluginReference] private Plugin AdmCombat;
        [PluginReference] private Plugin AdmCreative;
        [PluginReference] private Plugin Vanish;
        [PluginReference] private Plugin AdminRadar;
        [PluginReference] private Plugin BowRockets;

        private readonly Dictionary<ulong, UiState> _ui = new Dictionary<ulong, UiState>();
        private readonly Dictionary<ulong, Vector3> _back = new Dictionary<ulong, Vector3>();
        private List<SpawnEntry> _catalog = new List<SpawnEntry>();

        /// <summary>NetIDs of NPCs spawned via AdmPanel «НПС» — mortal + movable; monument NPCs untouched.</summary>
        private readonly HashSet<ulong> _adminSpawnedNpcs = new HashSet<ulong>();
        /// <summary>Admin NPCs that ignore players until they take damage from a player.</summary>
        private readonly HashSet<ulong> _passiveUntilHurt = new HashSet<ulong>();
        private readonly Dictionary<ulong, ulong> _aggroTarget = new Dictionary<ulong, ulong>();
        private readonly Dictionary<ulong, float> _aggroBoostUntil = new Dictionary<ulong, float>();
        private static readonly int NpcGroundMask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");
        private Timer _npcWanderTimer;
        private Timer _aggroBoostTimer;

        private class UiState
        {
            public string Tab = "main";
            public int SpawnPage;
            public string SpawnCat = "custom";
            public string SpawnSearch = string.Empty;
            public int PlayerPage;
            public int Qty = 1;
            public bool Vision;
            public bool Remove;
            public bool Creative;
            public bool Bow;
            public bool Open;

            // double-buffer bookkeeping: logical layer name -> name currently alive on the client
            public readonly Dictionary<string, string> Act = new Dictionary<string, string>();
            public int Gen;

            public ulong Selected;
            public string Filter = "online";
            public string Search = string.Empty;
            public string Reason = string.Empty;

            // inventory manager (Players tab)
            public bool InvMode;
            public ulong InvSel;
            public string GiveQuery = string.Empty;
            public string GiveItem;
            public int GiveQty = 1;

            public string Confirm;
            public float ConfirmUntil;
            public string Flash;
            public float FlashUntil;
            public readonly Dictionary<string, int> Cycle = new Dictionary<string, int>();
            public readonly Dictionary<string, int> CatGen = new Dictionary<string, int>();
        }

        private class SpawnEntry
        {
            public string Id;
            public string PluginName;
            public string Title;
            public string Shortname;
            public ulong Skin;
            public int ItemId;
            public bool Custom;
            public string Category;
            public string En;
            // vehicles: entity prefab spawned in front of the admin (instead of an item)
            public string Prefab;
            public float Dist;
            public bool Water;
            public string Note;
        }

        private class SwitchMeta
        {
            public string Key;
            public string Title;
            public string Hint;
            public string Section;
            public int Index;
        }

        private class PlRow
        {
            public ulong Id;
            public string Name;
            public bool Online;
            public bool Banned;
        }

        private static SwitchMeta Sm(string key, string title, string hint, string section, int index)
        {
            return new SwitchMeta { Key = key, Title = title, Hint = hint, Section = section, Index = index };
        }

        private static readonly SwitchMeta[] Switches =
        {
            Sm("god", "Безсмертя", "Нульовий урон, метаболізм в нормі", "combat", 0),
            Sm("ammo", "Безкінечні патрони", "Магазин і запас автопоповнюються", "combat", 1),
            Sm("unbreak", "Зброя не ламається", "Стан зброї і інструментів завжди 100%", "combat", 2),
            Sm("bots", "Боти ігнорують", "NPC не атакують тебе", "combat", 3),
            Sm("bow", "Ракети з лука", "Лук стріляє ракетами (BowRockets)", "combat", 4),

            Sm("vanish", "Режим привида", "Vanish: невидимість для інших", "modes", 0),
            Sm("radar", "Радар / ESP", "AdminRadar: панель сутностей", "modes", 1),
            Sm("vision", "Radar Vision", "Стрілки напрямку погляду гравців", "modes", 2),
            Sm("fly", "Літати (noclip)", "Вільний політ крізь текстури", "modes", 3),
            Sm("creative", "Безкоштовний крафт", "Крафт і будівництво без ресурсів", "modes", 4),
            Sm("safeweapons", "Зброя в сейв-зонах", "Дозволяє тримати зброю в безпечних зонах", "modes", 5),
            Sm("remove", "Remove-режим", "RemoverTool: видалення будівель", "modes", 6),

            Sm("tpmarkers", "Телепорт по мітках", "Постав маркер на карті \u2192 телепорт до нього", "tp", 0)
        };

        #endregion

        #region Lifecycle

        private void Init()
        {
            cmd.AddChatCommand("admin", this, nameof(CmdAdmin));

            cmd.AddConsoleCommand("admpanel.close", this, nameof(CmdClose));
            cmd.AddConsoleCommand("admpanel.tab", this, nameof(CmdTab));
            cmd.AddConsoleCommand("admpanel.page", this, nameof(CmdPage));
            cmd.AddConsoleCommand("admpanel.qty", this, nameof(CmdQty));
            cmd.AddConsoleCommand("admpanel.master", this, nameof(CmdMaster));
            cmd.AddConsoleCommand("admpanel.toggle", this, nameof(CmdToggle));
            cmd.AddConsoleCommand("admpanel.tool", this, nameof(CmdTool));
            cmd.AddConsoleCommand("admpanel.world", this, nameof(CmdWorld));
            cmd.AddConsoleCommand("admpanel.spawn", this, nameof(CmdSpawn));
            cmd.AddConsoleCommand("admpanel.spcat", this, nameof(CmdSpawnCat));
            cmd.AddConsoleCommand("admpanel.spsearch", this, nameof(CmdSpawnSearch));
            cmd.AddConsoleCommand("admpanel.pick", this, nameof(CmdPick));
            cmd.AddConsoleCommand("admpanel.filter", this, nameof(CmdFilter));
            cmd.AddConsoleCommand("admpanel.search", this, nameof(CmdSearch));
            cmd.AddConsoleCommand("admpanel.reason", this, nameof(CmdReason));
            cmd.AddConsoleCommand("admpanel.act", this, nameof(CmdAct));
            cmd.AddConsoleCommand("admpanel.invmode", this, nameof(CmdInv));
            cmd.AddConsoleCommand("admpanel.invsel", this, nameof(CmdInvSel));
            cmd.AddConsoleCommand("admpanel.invact", this, nameof(CmdInvAct));
            cmd.AddConsoleCommand("admpanel.dropall", this, nameof(CmdDropAll));
            cmd.AddConsoleCommand("admpanel.giveq", this, nameof(CmdGiveQuery));
            cmd.AddConsoleCommand("admpanel.givepick", this, nameof(CmdGivePick));
            cmd.AddConsoleCommand("admpanel.giveqty", this, nameof(CmdGiveQty));
            // NOTE: no command may be a prefix of another one (admpanel.give vs admpanel.giveq made the short one dead)
            cmd.AddConsoleCommand("admpanel.dogive", this, nameof(CmdGive));
            cmd.AddConsoleCommand("admpanel.sppage", this, nameof(CmdSpawnPage));
            cmd.AddConsoleCommand("admpanel.noop", this, nameof(CmdNoop));
            cmd.AddConsoleCommand("admpanel.show", this, nameof(CmdShow));
        }

        private void OnServerInitialized()
        {
            timer.Once(2f, RebuildCatalog);
            _npcWanderTimer?.Destroy();
            _npcWanderTimer = timer.Every(8f, WanderAdminSpawnedNpcs);
            _aggroBoostTimer?.Destroy();
            _aggroBoostTimer = timer.Every(1f, BoostRecentAggro);
            try
            {
                var names = new List<string>();
                if (Climate.Instance != null && Climate.Instance.WeatherPresets != null)
                    foreach (WeatherPreset p in Climate.Instance.WeatherPresets)
                        if (p != null) names.Add(p.name);
                Puts("Weather presets: " + string.Join(", ", names.ToArray()));
            }
            catch { /* ignore */ }
        }

        private void Unload()
        {
            _npcWanderTimer?.Destroy();
            _npcWanderTimer = null;
            _aggroBoostTimer?.Destroy();
            _aggroBoostTimer = null;
            _adminSpawnedNpcs.Clear();
            _passiveUntilHurt.Clear();
            _aggroTarget.Clear();
            _aggroBoostUntil.Clear();
            foreach (BasePlayer p in BasePlayer.activePlayerList)
                DestroyUi(p);
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            if (player == null)
                return;
                _ui.Remove((ulong)player.userID);
            _back.Remove((ulong)player.userID);
        }

        #endregion

        #region Entry points

        private void CmdAdmin(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("Лише адмін.");
                return;
            }

            string sub = args != null && args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;
            string tab = NormalizeTab(sub);
            UiState st = GetUi(player);
            if (tab != null)
                st.Tab = tab;

            OpenPanel(player);
        }

        private static string NormalizeTab(string s)
        {
            switch (s)
            {
                case "main":
                case "home":
                case "головна": return "main";
                case "tools":
                case "інструменти": return "tools";
                case "world":
                case "світ": return "world";
                case "spawn":
                case "спавн": return "spawn";
                case "players":
                case "гравці": return "players";
            }
            return null;
        }

        private BasePlayer UiPlayer(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg?.Player();
            if (player == null || !IsServerAdmin(player))
                return null;
            return player;
        }

        private void CmdNoop(ConsoleSystem.Arg arg) { }

        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player != null)
                DestroyUi(player);
        }

        private void CmdTab(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            UiState st = GetUi(player);
            st.Tab = NormalizeTab(arg.GetString(0, "main").ToLowerInvariant()) ?? "main";
            st.Confirm = null;
            if (st.Tab == "spawn")
                RebuildCatalog();
            Refresh(player, false, true, true, false);
        }

        private void CmdPage(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            string which = arg.GetString(0, "spawn");
            int delta = arg.GetInt(1, 0);
            UiState st = GetUi(player);
            if (which == "players")
            {
                st.PlayerPage = Mathf.Max(0, st.PlayerPage + delta);
                RefreshPlayers(player, true, false);
            }
            else
            {
                st.SpawnPage = Mathf.Max(0, st.SpawnPage + delta);
                RefreshSpawn(player, false, false, true, true);
            }
        }

        private void CmdQty(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;
            GetUi(player).Qty = Mathf.Clamp(arg.GetInt(0, 1), 1, 10000);
            RefreshSpawn(player, false, true, false, false);
        }

        private void CmdMaster(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;
            ToggleMaster(player);
            Refresh(player, true, false, true, true);
        }

        private void CmdShow(ConsoleSystem.Arg arg)
        {
            if (arg.Connection != null)
                return; // server / RCON only (debug)

            string tab = NormalizeTab(arg.GetString(0, "main").ToLowerInvariant()) ?? "main";
            string sess = arg.GetString(1, string.Empty).ToLowerInvariant();

            foreach (BasePlayer p in BasePlayer.activePlayerList)
            {
                if (p == null || !IsServerAdmin(p))
                    continue;

                if (sess == "on" || sess == "off")
                    AdmTool?.Call("SetActive", p, sess == "on");

                GetUi(p).Tab = tab;
                OpenPanel(p);
                Puts("show " + tab + " for " + p.displayName + " master=" + MasterOn(p));
                return;
            }
        }

        #endregion

        #region Main tab actions

        private void CmdToggle(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            string key = arg.GetString(0, string.Empty).ToLowerInvariant();
            if (string.IsNullOrEmpty(key) || !RequireMaster(player))
                return;

            UiState st = GetUi(player);
            string[] rows = { key };

            switch (key)
            {
                case "god":
                case "ammo":
                case "unbreak":
                case "bots":
                    ToggleCombat(player, key);
                    break;
                case "vanish":
                    RunChat(player, "/vanish");
                    rows = new[] { "vanish", "fly" };
                    break;
                case "radar":
                    RunChat(player, "/radar");
                    break;
                case "vision":
                    st.Vision = !st.Vision;
                    RunChat(player, "/radar vision");
                    break;
                case "remove":
                    st.Remove = !st.Remove;
                    RunChat(player, "/remove");
                    break;
                case "fly":
                    player.SendConsoleCommand("noclip");
                    break;
                case "tpmarkers":
                    ToggleTpMarkers(player);
                    break;
                case "bow":
                    ToggleBow(player);
                    break;
                case "creative":
                    ToggleCreative(player);
                    break;
                case "safeweapons":
                    if (AdmTool != null && AdmTool.IsLoaded)
                        AdmTool.Call("SetSafeWeapons", player, !SafeWeaponsOn(player));
                    break;
                default:
                    return;
            }

            RefreshRows(player, rows);
            // radar / noclip / vanish apply on the client a moment later
            timer.Once(0.5f, () => RefreshRows(player, rows));
        }

        private void CmdTool(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            string tool = arg.GetString(0, string.Empty).ToLowerInvariant();
            if (!RequireMaster(player))
                return;

            switch (tool)
            {
                case "surface":
                    LiftToSurface(player);
                    Notify(player, "Піднято на поверхню над твоєю позицією");
                return;

                case "back":
                    Vector3 back;
                    if (_back.TryGetValue((ulong)player.userID, out back))
                    {
                        _back.Remove((ulong)player.userID);
                        TeleportTo(player, back);
                        Notify(player, "Повернено на попереднє місце");
                    }
                    else
                    {
                        Notify(player, "Немає куди повертатись: ще не було ТП з панелі");
                    }
                return;

                case "prod":
                    DestroyUi(player);
                    RunChat(player, "/prod");
                return;

                case "radarext":
                    RunChat(player, "/radar ext");
                    Notify(player, "Radar: розширена інформація про гравців — перемикнено");
                    return;
                case "radarui":
                    RunChat(player, "/radar ui");
                    Notify(player, "Radar: панель фільтрів показано / сховано");
                    return;
                case "radaronline":
                    RunChat(player, "/radar online");
                    Notify(player, "Radar: ящики лише онлайн-гравців — перемикнено (фільтр box)");
                return;
                case "radarbuildings":
                    RunChat(player, "/radar buildings");
                    Notify(player, "Radar: підписи будівель намальовано на ~60 с");
                    return;
                case "radardrops":
                    RunChat(player, "/radar drops");
                    Notify(player, "Radar: предмети на землі намальовано на ~60 с");
                return;
            }
        }

        private void ToggleMaster(BasePlayer player)
        {
            if (AdmTool == null || !AdmTool.IsLoaded)
            {
                player.ChatMessage("AdmPanel: AdmTool не завантажено.");
                return;
            }

            bool next = !MasterOn(player);
            AdmTool.Call("SetActive", player, next);
            bool now = MasterOn(player);
            if (now != next)
                PrintWarning("Master toggle mismatch for " + player.displayName + ": wanted=" + next + " read=" + now);

            UiState st = GetUi(player);
            st.Vision = false;
            st.Remove = false;
            st.Creative = false;
            st.Bow = false;
            st.Confirm = null;
            if (BowRockets != null && BowRockets.IsLoaded)
                BowRockets.Call("SetSessionBow", (ulong)player.userID, false);
            if (AdmCreative != null && AdmCreative.IsLoaded)
                AdmCreative.Call("ClearFor", player);
        }

        private void ToggleCombat(BasePlayer player, string key)
        {
            if (AdmCombat == null || !AdmCombat.IsLoaded)
            {
                Notify(player, "AdmCombat не завантажено");
                return;
            }

            ulong uid = (ulong)player.userID;
            AdmCombat.Call("SetFeature", uid, key, !CombatFlag(uid, key));
        }

        private bool CombatFlag(ulong uid, string key)
        {
            if (AdmCombat == null || !AdmCombat.IsLoaded)
                return false;
            object r = AdmCombat.Call("GetFeature", uid, key);
            return r is bool b && b;
        }

        private bool VanishOn(BasePlayer player)
        {
            if (Vanish == null || !Vanish.IsLoaded)
                return false;
            object r = Vanish.Call("IsInvisible", player);
            return r is bool b && b;
        }

        private bool RadarOn(BasePlayer player)
        {
            if (AdminRadar == null || !AdminRadar.IsLoaded)
                return false;
            object r = AdminRadar.Call("IsRadar", player.UserIDString);
            return r is bool b && b;
        }

        private bool TpMarkersOn(BasePlayer player)
        {
            return permission.UserHasPermission(player.UserIDString, "nteleportation.tpmarker");
        }

        private void ToggleTpMarkers(BasePlayer player)
        {
            string id = player.UserIDString;
            if (TpMarkersOn(player))
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.revoke", "user", id, "nteleportation.tpmarker");
            else
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.grant", "user", id, "nteleportation.tpmarker");
        }

        private void ToggleBow(BasePlayer player)
        {
            UiState st = GetUi(player);
            st.Bow = !BowOn(player);
            if (BowRockets != null && BowRockets.IsLoaded)
                BowRockets.Call("SetSessionBow", (ulong)player.userID, st.Bow);
        }

        private bool BowOn(BasePlayer player)
        {
            if (BowRockets == null || !BowRockets.IsLoaded)
                return GetUi(player).Bow;
            object r = BowRockets.Call("IsSessionBowOn", (ulong)player.userID);
            return r is bool b && b;
        }

        private void ToggleCreative(BasePlayer player)
        {
            UiState st = GetUi(player);
            st.Creative = !st.Creative;
            if (AdmCreative == null || !AdmCreative.IsLoaded)
                return;
            if (st.Creative)
                AdmCreative.Call("ApplyFor", player);
            else
                AdmCreative.Call("ClearFor", player);
        }

        private bool SwitchOn(BasePlayer player, UiState st, string key)
        {
            ulong uid = (ulong)player.userID;
            switch (key)
            {
                case "god":
                case "ammo":
                case "unbreak":
                case "bots": return CombatFlag(uid, key);
                case "bow": return BowOn(player);
                case "vanish": return VanishOn(player);
                case "radar": return RadarOn(player);
                case "vision": return st.Vision;
                case "fly": return player.IsFlying;
                case "creative": return st.Creative;
                case "safeweapons": return SafeWeaponsOn(player);
                case "remove": return st.Remove;
                case "tpmarkers": return TpMarkersOn(player);
            }
            return false;
        }

        private bool SafeWeaponsOn(BasePlayer player)
        {
            if (player == null || AdmTool == null || !AdmTool.IsLoaded)
                return false;
            object r = AdmTool.Call("IsSafeWeaponsOn", (ulong)player.userID);
            return r is bool b && b;
        }

        private bool MasterOn(BasePlayer player)
        {
            if (player == null || AdmTool == null || !AdmTool.IsLoaded)
                return false;
            object r = AdmTool.Call("IsAdmToolActive", (ulong)player.userID);
            return r is bool b && b;
        }

        private bool RequireMaster(BasePlayer player)
        {
            if (MasterOn(player))
                return true;
            Notify(player, "Спочатку увімкни «Адмін-сесія» (перемикач у шапці)");
            return false;
        }

        /// <summary>Runs a gated FOSS command on behalf of the panel (AdmTool refuses it when typed by hand).</summary>
        private void RunChat(BasePlayer player, string chat)
        {
            string first = chat.TrimStart('/');
            int sp = first.IndexOf(' ');
            if (sp > 0)
                first = first.Substring(0, sp);
            AdmTool?.Call("PanelAllow", (ulong)player.userID, first);
            player.SendConsoleCommand("chat.say", chat);
        }

        private void TeleportTo(BasePlayer who, Vector3 pos)
        {
            who.EnsureDismounted();
            who.Teleport(pos);
            who.SendNetworkUpdateImmediate();
        }

        private void LiftToSurface(BasePlayer player)
        {
            Vector3 pos = player.transform.position;
            float ground = TerrainMeta.HeightMap != null ? TerrainMeta.HeightMap.GetHeight(pos) : pos.y;
            TeleportTo(player, new Vector3(pos.x, ground + 1.5f, pos.z));
        }

        #endregion

        #region World actions (time / weather / own state)

        private void CmdWorld(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null || !RequireMaster(player))
                return;

            string action = arg.GetString(0, string.Empty).ToLowerInvariant();
            string val = arg.GetString(1, string.Empty).ToLowerInvariant();

            try
            {
                switch (action)
                {
                    case "time":
                        float hour;
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out hour))
                            ConVar.Env.time = Mathf.Repeat(hour, 24f);
                        break;
                    case "timeadd":
                        float delta;
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out delta))
                            ConVar.Env.time = Mathf.Repeat(ConVar.Env.time + delta, 24f);
                        break;
                    case "freeze":
                        ConVar.Env.progresstime = !ConVar.Env.progresstime;
                        break;
                    case "moon":
                        ConVar.Env.redMoon = !ConVar.Env.redMoon;
                        // replicated var: clients only learn about it through this broadcast
                        try { ServerMgr.SendReplicatedVars("env."); } catch { /* ignore */ }
                        break;
                    case "weather":
                        ApplyWeather(val);
                        break;
                    case "me":
                        ApplyOwnState(player, val);
                        break;
                }
            }
            catch (Exception e)
            {
                PrintWarning("World action '" + action + "' failed: " + e.Message);
                Notify(player, "Не вдалося виконати дію: " + e.Message);
            }

            Refresh(player, false, false, true, false);
        }

        private static void SetWeather(float rain, float fog, float thunder, float wind, float rainbow, float clouds)
        {
            ConVar.Weather.rain = rain;
            ConVar.Weather.fog = fog;
            ConVar.Weather.thunder = thunder;
            ConVar.Weather.wind = wind;
            ConVar.Weather.rainbow = rainbow;
            ConVar.Weather.cloud_coverage = clouds;

            // Direct property sets are NOT replicated to clients (only console-issued convars are).
            // Without this the server computes rain/wetness but players never see the weather.
            try { ServerMgr.SendReplicatedVars("weather."); } catch { /* ignore */ }
        }

        /// <summary>Loads a vanilla Climate preset (same as the console command weather.load) so clients get the exact vanilla look.</summary>
        private static bool LoadPreset(string key)
        {
            try
            {
                if (Climate.Instance == null || Climate.Instance.WeatherPresets == null)
                    return false;
                foreach (WeatherPreset p in Climate.Instance.WeatherPresets)
                {
                    if (p != null && p.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "weather.load", p.name);
                        return true;
                    }
                }
            }
            catch { /* fall back to manual values */ }
            return false;
        }

        private static void ResetWeather()
        {
            ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "weather.reset");
            SetWeather(-1f, -1f, -1f, -1f, -1f, -1f);
        }

        private static void ApplyWeather(string preset)
        {
            switch (preset)
            {
                case "clear": if (!LoadPreset("clear")) SetWeather(0f, 0f, 0f, -1f, -1f, 0f); break;
                case "cloudy": if (!LoadPreset("overcast")) SetWeather(0f, 0f, 0f, -1f, -1f, 1f); break;
                case "rain": if (!LoadPreset("rain")) SetWeather(0.6f, 0.1f, 0f, -1f, -1f, 1f); break;
                case "storm": if (!LoadPreset("storm")) SetWeather(1f, 0.2f, 1f, 0.8f, -1f, 1f); break;
                case "fog": if (!LoadPreset("fog")) SetWeather(0f, 1f, 0f, -1f, -1f, -1f); break;
                case "wind": ResetWeather(); SetWeather(-1f, -1f, -1f, 1f, -1f, -1f); break;
                case "rainbow": ResetWeather(); SetWeather(0.15f, 0f, 0f, -1f, 1f, 0.5f); break;
                default: ResetWeather(); break; // auto
            }
        }

        private static void ApplyOwnState(BasePlayer p, string what)
        {
            if (p.IsWounded() && (what == "heal" || what == "all"))
                p.StopWounded();

            PlayerMetabolism m = p.metabolism;
            if (what == "heal" || what == "all")
            {
                p.Heal(p.MaxHealth());
                m.bleeding.value = m.bleeding.min;
            }
            if (what == "feed" || what == "all")
            {
                m.calories.value = m.calories.max;
                m.hydration.value = m.hydration.max;
            }
            if (what == "rad" || what == "all")
            {
                m.poison.value = m.poison.min;
                m.radiation_level.value = m.radiation_level.min;
                m.radiation_poison.value = m.radiation_poison.min;
            }
            if (what == "temp" || what == "all")
            {
                m.temperature.value = (PlayerMetabolism.HotThreshold + PlayerMetabolism.ColdThreshold) / 2f;
                m.wetness.value = m.wetness.min;
                m.comfort.value = 0f;
                m.oxygen.value = m.oxygen.max;
            }
            p.SendNetworkUpdate();
        }

        private static string TimeText()
        {
            try
            {
                float t = ConVar.Env.time;
                int h = Mathf.FloorToInt(t) % 24;
                int mi = Mathf.FloorToInt((t - Mathf.Floor(t)) * 60f);
                return h.ToString("00") + ":" + mi.ToString("00");
            }
            catch
            {
                return "--:--";
            }
        }

        private static string WeatherValue(string title, float v)
        {
            return title + " " + (v < 0f ? "авто" : v.ToString("0.##", CultureInfo.InvariantCulture));
        }

        private static string WeatherText()
        {
            try
            {
                return WeatherValue("Дощ", ConVar.Weather.rain) + " \u00b7 " + WeatherValue("Туман", ConVar.Weather.fog)
                       + " \u00b7 " + WeatherValue("Гроза", ConVar.Weather.thunder) + " \u00b7 " + WeatherValue("Вітер", ConVar.Weather.wind)
                       + " \u00b7 " + WeatherValue("Хмари", ConVar.Weather.cloud_coverage);
            }
            catch
            {
                return string.Empty;
            }
        }

        #endregion

        #region Spawn catalog

        /// <summary>Auto-discovers every loaded plugin that exposes API_AdminSpawn.</summary>
        private void RebuildCatalog()
        {
            var list = new List<SpawnEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Plugin plugin in Interface.Oxide.RootPluginManager.GetPlugins())
            {
                if (plugin == null || !plugin.IsLoaded || plugin == this)
                    continue;

                object raw;
                try { raw = plugin.Call("API_AdminSpawn"); }
                catch { continue; }
                if (raw == null)
                    continue;

                var single = raw as Dictionary<string, object>;
                if (single != null)
                {
                    AddEntry(list, seen, plugin.Name, single);
                    continue;
                }

                var many = raw as List<Dictionary<string, object>>;
                if (many != null)
                {
                    for (int i = 0; i < many.Count; i++)
                        AddEntry(list, seen, plugin.Name, many[i]);
                }
            }

            list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
            _catalog = list;
            BuildVanilla();
        }

        // category key (ItemCategory name) -> Ukrainian title; "custom" is always first
        private static readonly string[][] SpawnCats =
        {
            new[] { "custom", "Наші предмети" },
            new[] { "Vehicles", "Техніка" },
            new[] { "Npc", "НПС" },
            new[] { "Weapon", "Зброя" },
            new[] { "Ammunition", "Боєприпаси" },
            new[] { "Attire", "Одяг" },
            new[] { "Tool", "Інструменти" },
            new[] { "Construction", "Будівництво" },
            new[] { "Resources", "Ресурси" },
            new[] { "Component", "Компоненти" },
            new[] { "Electrical", "Електрика" },
            new[] { "Food", "Їжа" },
            new[] { "Medical", "Медицина" },
            new[] { "Items", "Предмети" },
            new[] { "Traps", "Пастки" },
            new[] { "Fun", "Розваги" },
            new[] { "Misc", "Різне" }
        };

        // Ukrainian item names shared with CraftMenu (data file CraftMenu_uk.json: shortname -> [name, description])
        private static Dictionary<string, string[]> _uk = new Dictionary<string, string[]>();

        private static void LoadUk()
        {
            if (_uk.Count > 0)
                return;
            try
            {
                _uk = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, string[]>>("CraftMenu_uk")
                      ?? new Dictionary<string, string[]>();
            }
            catch
            {
                _uk = new Dictionary<string, string[]>();
            }
        }

        private static string EnName(ItemDefinition d)
        {
            if (d == null)
                return "?";
            return d.displayName != null && !string.IsNullOrEmpty(d.displayName.english) ? d.displayName.english : d.shortname;
        }

        // Service items added by the game (guns of the patrol boat turrets, ram repair part): not placeable by players.
        private static readonly Dictionary<string, string> NameOverride = new Dictionary<string, string>
        {
            { "50cal.mounted", "Турель 50 кал. (одинарна, служб.)" },
            { "50cal.mounted.left", "Подвійна турель 50 кал. — ліва (служб.)" },
            { "50cal.mounted.right", "Подвійна турель 50 кал. — права (служб.)" },
            { "batteringram.head.repair", "Голова тарана (служб.)" }
        };

        // The game ships no icon for these: show the icon of a related item instead of a white box.
        private static readonly Dictionary<string, string> IconOverride = new Dictionary<string, string>
        {
            { "batteringram.head.repair", "batteringram" }
        };

        private static int IconId(ItemDefinition d)
        {
            string alt;
            if (d != null && IconOverride.TryGetValue(d.shortname, out alt))
            {
                ItemDefinition a = ItemManager.FindItemDefinition(alt);
                if (a != null)
                    return a.itemid;
            }
            return d != null ? d.itemid : 0;
        }

        /// <summary>Ukrainian name when known, otherwise the English one.</summary>
        private static string ItemName(ItemDefinition d)
        {
            if (d == null)
                return "?";
            string ov;
            if (NameOverride.TryGetValue(d.shortname, out ov))
                return ov;
            string[] e;
            // names starting with '#' are untranslated placeholders in the data file
            if (_uk.TryGetValue(d.shortname, out e) && e != null && e.Length > 0 && !string.IsNullOrEmpty(e[0]) && e[0][0] != '#')
                return e[0];
            return EnName(d);
        }

        // key, title, prefab, icon item shortname, distance in front of the admin (m), water vehicle (0/1), hint
        private static readonly string[][] VehicleDefs =
        {
            new[] { "minicopter", "Мінікоптер", "assets/content/vehicles/minicopter/minicopter.entity.prefab", "minicopter", "8", "0", "2 місця. Паливо додається автоматично" },
            new[] { "scrapheli", "Транспортний гелікоптер", "assets/content/vehicles/scrap heli carrier/scraptransporthelicopter.prefab", "scraptransportheli", "12", "0", "2 місця" },
            new[] { "attackheli", "Штурмовий вертоліт", "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab", "attackhelicopter", "12", "0", "Пілот і стрілець. У турель треба вставити зброю та набої, у ракетні відсіки — HV/запальні ракети" },
            new[] { "ch47", "Чінук (без екіпажу)", "assets/prefabs/npc/ch47/ch47.entity.prefab", "scraptransportheli", "20", "0", "Ванільна механіка: мотор працює завжди, палива немає. Підійти до носа і натиснути E" },
            new[] { "motorbike", "Мотоцикл", "assets/content/vehicles/bikes/motorbike.prefab", "motorbike", "5", "0", "" },
            new[] { "motorbike_sc", "Мотоцикл з коляскою", "assets/content/vehicles/bikes/motorbike_sidecar.prefab", "motorbike_sidecar", "5", "0", "" },
            new[] { "pedalbike", "Велосипед", "assets/content/vehicles/bikes/pedalbike.prefab", "trike", "5", "0", "" },
            new[] { "pedaltrike", "Триколісний велосипед", "assets/content/vehicles/bikes/pedaltrike.prefab", "trike", "5", "0", "" },
            new[] { "snowmobile", "Снігохід", "assets/content/vehicles/snowmobiles/snowmobile.prefab", "snowmobile", "5", "0", "" },
            new[] { "tomaha", "Снігохід Tomaha", "assets/content/vehicles/snowmobiles/tomahasnowmobile.prefab", "snowmobiletomaha", "5", "0", "" },
            new[] { "car2", "Авто 2 модулі", "assets/content/vehicles/modularcar/2module_car_spawned.entity.prefab", "2module.car", "7", "0", "Готове авто з випадковими модулями" },
            new[] { "car3", "Авто 3 модулі", "assets/content/vehicles/modularcar/3module_car_spawned.entity.prefab", "3module.car", "8", "0", "Готове авто з випадковими модулями" },
            new[] { "car4", "Авто 4 модулі", "assets/content/vehicles/modularcar/4module_car_spawned.entity.prefab", "4module.car", "9", "0", "Готове авто з випадковими модулями" },
            new[] { "sedan", "Седан", "assets/content/vehicles/sedan_a/sedantest.entity.prefab", "sedan", "7", "0", "" },
            new[] { "horse", "Кінь", "assets/content/vehicles/horse/ridablehorse.prefab", "horse", "4", "0", "Для їзди потрібне сідло (horse.saddle) у слоті коня" },
            new[] { "kayak", "Каяк", "assets/content/vehicles/boats/kayak/kayak.prefab", "kayak", "8", "1", "Дивись у бік води" },
            new[] { "rowboat", "Моторний човен", "assets/content/vehicles/boats/rowboat/rowboat.prefab", "rowboat", "10", "1", "Дивись у бік води. Паливо додається автоматично" },
            new[] { "rhib", "RHIB", "assets/content/vehicles/boats/rhib/rhib.prefab", "rhib", "12", "1", "Дивись у бік води. Паливо додається автоматично" },
            new[] { "ptboat", "Патрульний катер", "assets/content/vehicles/boats/ptboat/ptboat.prefab", "ptboat", "16", "1", "Дивись у бік води. Турелі стріляють 50 кал. набоями" },
            new[] { "tugboat", "Буксир", "assets/content/vehicles/boats/tugboat/tugboat.prefab", "tugboat", "20", "1", "Дивись у бік води" },
            new[] { "subsolo", "Підводний човен (1 місце)", "assets/content/vehicles/submarine/submarinesolo.entity.prefab", "submarinesolo", "10", "1", "Дивись у бік води" },
            new[] { "subduo", "Підводний човен (2 місця)", "assets/content/vehicles/submarine/submarineduo.entity.prefab", "submarineduo", "12", "1", "Дивись у бік води" },
            new[] { "ram", "Таран", "assets/content/vehicles/siegeweapons/batteringram/batteringram.entity.prefab", "batteringram", "6", "0", "" },
            new[] { "sled", "Санки", "assets/prefabs/misc/xmas/sled/sled.deployed.prefab", "sled", "4", "0", "" }
        };

        // Only killable combat/event NPCs + our player.prefab bot (HazyavaBot).
        // key, title (UA), prefab, icon item shortname, distance (m), unused(0), hint
        private static readonly string[][] NpcDefs =
        {
            new[] { "playerbot", "Бот (гравець)", "assets/prefabs/player/player.prefab", "hoodie", "3", "0", "HazyavaBot: інвентар як у гравця. /bot spawn" },
            new[] { "bradley", "Бредлі", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "ammo.rocket.hv", "15", "0", "Бойовий танк AI" },
            new[] { "patrolheli", "Патрульний гелікоптер", "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", "flare", "20", "0", "Спавниться в повітрі над тобою" },
            new[] { "ch47sci", "Чинук з вченими", "assets/prefabs/npc/ch47/ch47scientists.entity.prefab", "scraptransportheli", "25", "0", "Івент-чінук з екіпажем" },
            new[] { "sci_peace", "Миротворець", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_peacekeeper.prefab", "hazmatsuit", "4", "0", "Вчений Outpost" },
            new[] { "sci_roam", "Вчений (бродяга)", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_patrol", "Вчений (патруль)", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_patrol.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_heavy", "Важкий вчений", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_heavy.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_oilrig", "Вчений нафтовишки", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_cargo", "Вчений карго", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_cargo.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_bradley", "Вчений Бредлі", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_bradley.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_bradley_hv", "Важкий вчений Бредлі", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_bradley_heavy.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_arena", "Вчений арени", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_arena.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_full", "Вчений (повний набір)", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_full_any.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "sci_excavator", "Вчений екскаватора", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_excavator.prefab", "hazmatsuit", "4", "0", "" },
            new[] { "bandit_guard", "Охоронець бандитів", "assets/rust.ai/agents/npcplayer/humannpc/banditguard/npc_bandit_guard.prefab", "hoodie", "4", "0", "" },
            new[] { "bandit_bare", "Бандит (без одягу)", "assets/rust.ai/agents/npcplayer/humannpc/banditguard/npc_bandit_guard.prefab", "burlap.shirt", "4", "0", "На землі; пасивний, доки не вистрелять" },
            new[] { "tunnel", "Мешканець тунелів", "assets/rust.ai/agents/npcplayer/humannpc/tunneldweller/npc_tunneldweller.prefab", "hoodie", "4", "0", "" },
            new[] { "underwater", "Мешканець підводної бази", "assets/rust.ai/agents/npcplayer/humannpc/underwaterdweller/npc_underwaterdweller.prefab", "hoodie", "4", "0", "" }
        };

        // vehicle items that are covered by a tile of the «Техніка» tab (kept out of the other categories, still found by search)
        private static readonly HashSet<string> VehicleItems = new HashSet<string>
        {
            "minicopter", "scraptransportheli", "attackhelicopter", "motorbike", "motorbike_sidecar", "trike", "snowmobile",
            "snowmobiletomaha", "2module.car", "3module.car", "4module.car", "sedan", "horse", "kayak", "rowboat", "rhib",
            "ptboat", "tugboat", "submarinesolo", "submarineduo", "batteringram", "sled", "sled.xmas"
        };

        private readonly Dictionary<string, List<SpawnEntry>> _byCat = new Dictionary<string, List<SpawnEntry>>();
        private List<SpawnEntry> _vanillaAll = new List<SpawnEntry>();
        private List<SpawnEntry> _vehicles = new List<SpawnEntry>();
        private List<SpawnEntry> _npcs = new List<SpawnEntry>();

        private static ItemDefinition ResolveNpcIcon(string preferred)
        {
            string[] fallbacks =
            {
                preferred,
                "hazmatsuit_scientist",
                "hazmatsuit",
                "deer.skull.mask",
                "bow.hunting",
                "hoodie",
                "scrap"
            };
            for (int i = 0; i < fallbacks.Length; i++)
            {
                if (string.IsNullOrEmpty(fallbacks[i]))
                    continue;
                ItemDefinition d = ItemManager.FindItemDefinition(fallbacks[i]);
                if (d != null)
                    return d;
            }
            return null;
        }

        /// <summary>Every vanilla item of the game, grouped by its in-game category (built once).</summary>
        private void BuildVanilla()
        {
            LoadUk();
            if (_vanillaAll.Count > 0)
                return;

            var known = new HashSet<string>();
            for (int i = 0; i < SpawnCats.Length; i++)
                known.Add(SpawnCats[i][0]);

            var all = new List<SpawnEntry>();
            foreach (ItemDefinition d in ItemManager.itemList)
            {
                if (d == null || string.IsNullOrEmpty(d.shortname))
                    continue;

                string cat = d.category.ToString();
                if (!known.Contains(cat) || cat == "custom")
                    cat = "Misc";

                string title = ItemName(d);
                all.Add(new SpawnEntry
                {
                    Id = "item:" + d.shortname,
                    Title = title,
                    En = EnName(d),
                    Shortname = d.shortname,
                    ItemId = IconId(d),
                    Category = cat
                });
            }

            all.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
            _vanillaAll = all;

            // vehicles: curated entity spawns
            var veh = new List<SpawnEntry>();
            for (int i = 0; i < VehicleDefs.Length; i++)
            {
                string[] v = VehicleDefs[i];
                ItemDefinition icon = ItemManager.FindItemDefinition(v[3]);
                float dist;
                float.TryParse(v[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dist);
                veh.Add(new SpawnEntry
                {
                    Id = "veh:" + v[0],
                    Title = v[1],
                    En = v[0],
                    Shortname = v[0],
                    ItemId = icon != null ? icon.itemid : 0,
                    Category = "Vehicles",
                    Prefab = v[2],
                    Dist = dist,
                    Water = v[5] == "1",
                    Note = v[6]
                });
            }
            _vehicles = veh;

            var npc = new List<SpawnEntry>();
            for (int i = 0; i < NpcDefs.Length; i++)
            {
                string[] n = NpcDefs[i];
                ItemDefinition icon = ResolveNpcIcon(n[3]);
                float dist;
                float.TryParse(n[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dist);
                npc.Add(new SpawnEntry
                {
                    Id = "npc:" + n[0],
                    Title = n[1],
                    En = n[0],
                    Shortname = n[0],
                    ItemId = icon != null ? icon.itemid : 0,
                    Category = "Npc",
                    Prefab = n[2],
                    Dist = dist,
                    Water = false,
                    Note = n[6]
                });
            }
            _npcs = npc;

            _byCat.Clear();
            _byCat["Vehicles"] = veh;
            _byCat["Npc"] = npc;
            for (int i = 0; i < all.Count; i++)
            {
                if (VehicleItems.Contains(all[i].Shortname))
                    continue;
                List<SpawnEntry> bucket;
                if (!_byCat.TryGetValue(all[i].Category, out bucket))
                {
                    bucket = new List<SpawnEntry>();
                    _byCat[all[i].Category] = bucket;
                }
                bucket.Add(all[i]);
            }
        }

        /// <summary>The list shown on the Spawn tab: a search runs over everything, otherwise the chosen category.</summary>
        private List<SpawnEntry> GetSpawnList(UiState st)
        {
            BuildVanilla();

            if (!string.IsNullOrWhiteSpace(st.SpawnSearch))
            {
                string q = st.SpawnSearch.Trim();
                var res = new List<SpawnEntry>();
                for (int i = 0; i < _catalog.Count; i++)
                    if (SpawnMatches(_catalog[i], q))
                        res.Add(_catalog[i]);
                for (int i = 0; i < _vehicles.Count; i++)
                    if (SpawnMatches(_vehicles[i], q))
                        res.Add(_vehicles[i]);
                for (int i = 0; i < _npcs.Count; i++)
                    if (SpawnMatches(_npcs[i], q))
                        res.Add(_npcs[i]);
                for (int i = 0; i < _vanillaAll.Count; i++)
                    if (SpawnMatches(_vanillaAll[i], q))
                        res.Add(_vanillaAll[i]);
                return res;
            }

            if (st.SpawnCat == "custom")
                return _catalog;

            List<SpawnEntry> list;
            return _byCat.TryGetValue(st.SpawnCat, out list) ? list : new List<SpawnEntry>();
        }

        private static bool SpawnMatches(SpawnEntry e, string q)
        {
            return (e.Title ?? string.Empty).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                   || (e.En ?? string.Empty).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                   || (e.Shortname ?? string.Empty).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void CmdSpawnCat(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;
            UiState st = GetUi(player);
            string key = arg.GetString(0, "custom");
            bool ok = false;
            for (int i = 0; i < SpawnCats.Length; i++)
                if (SpawnCats[i][0] == key)
                    ok = true;
            bool hadSearch = !string.IsNullOrEmpty(st.SpawnSearch);
            string prevCat = st.SpawnCat;
            st.SpawnCat = ok ? key : "custom";
            st.SpawnSearch = string.Empty;
            st.SpawnPage = 0;
            if (hadSearch)
                Refresh(player, false, false, true, false); // the search box must be emptied too
            else
            {
                UpdateCatHighlight(player, st, prevCat, st.SpawnCat); // the list itself is not redrawn: its scroll position stays
                RefreshSpawn(player, false, false, true, true);
            }
        }

        private void CmdSpawnSearch(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;
            UiState st = GetUi(player);
            string before = st.SpawnSearch;
            st.SpawnSearch = ArgText(arg);
            st.SpawnPage = 0;
            if (string.IsNullOrEmpty(st.SpawnSearch) && !string.IsNullOrEmpty(before))
                Refresh(player, false, false, true, false); // cleared: the box has to be redrawn empty
            else
                // the box keeps the typed text; categories (highlight), counter/pager and grid are redrawn
                RefreshSpawn(player, true, false, true, true);
        }

        private void AddEntry(List<SpawnEntry> list, HashSet<string> seen, string pluginName, Dictionary<string, object> d)
        {
            string shortname = DictStr(d, "shortname", string.Empty);
            if (string.IsNullOrEmpty(shortname))
                return;

            string id = DictStr(d, "id", pluginName.ToLowerInvariant());
            if (!seen.Add(id))
                return;

            ItemDefinition def = ItemManager.FindItemDefinition(shortname);
            list.Add(new SpawnEntry
            {
                Id = id,
                PluginName = pluginName,
                Title = DictStr(d, "title", pluginName),
                Shortname = shortname,
                Skin = DictUlong(d, "skin"),
                ItemId = def != null ? def.itemid : 0,
                Custom = true,
                Category = "custom"
            });
        }

        private SpawnEntry FindEntry(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (id.StartsWith("veh:", StringComparison.Ordinal))
            {
                for (int i = 0; i < _vehicles.Count; i++)
                    if (_vehicles[i].Id == id)
                        return _vehicles[i];
                return null;
            }
            if (id.StartsWith("npc:", StringComparison.Ordinal))
            {
                for (int i = 0; i < _npcs.Count; i++)
                    if (_npcs[i].Id == id)
                        return _npcs[i];
                return null;
            }
            if (id.StartsWith("item:", StringComparison.Ordinal))
            {
                string sn = id.Substring(5);
                for (int i = 0; i < _vanillaAll.Count; i++)
                    if (_vanillaAll[i].Shortname == sn)
                        return _vanillaAll[i];
                return null;
            }
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (string.Equals(_catalog[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return _catalog[i];
            }
            return null;
        }

        private void CmdSpawn(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null || !RequireMaster(player))
                return;

            SpawnEntry entry = FindEntry(arg.GetString(0, string.Empty));
            if (entry == null)
            {
                Notify(player, "Предмет не знайдено — онови вкладку «Спавн»");
                return;
            }

            if (!string.IsNullOrEmpty(entry.Prefab))
            {
                string verr;
                if (SpawnVehicle(player, entry, out verr))
                    Notify(player, "Заспавнено: " + entry.Title + (string.IsNullOrEmpty(entry.Note) ? string.Empty : " — " + entry.Note));
                else
                    Notify(player, verr ?? ("Не вдалося заспавнити " + entry.Title));
                return;
            }

            int given = GiveEntry(player, entry, GetUi(player).Qty);
            if (given > 0)
                Notify(player, "Видано: " + entry.Title + " \u00d7" + given);
            else
                Notify(player, "Не вдалося створити " + entry.Title);
        }

        /// <summary>Spawns a vehicle/NPC/event prefab in front of the admin (boats need water; air units spawn above).</summary>
        private bool SpawnVehicle(BasePlayer p, SpawnEntry e, out string err)
        {
            err = null;
            Vector3 fwd = p.eyes.HeadForward();
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f)
                fwd = Vector3.forward;
            fwd.Normalize();

            string prefab = e.Prefab ?? string.Empty;

            // Custom player.prefab bot — owned by HazyavaBot (full wear/belt/main inventory).
            if (prefab.IndexOf("/player/player.prefab", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (HazyavaBot == null || !HazyavaBot.IsLoaded)
                {
                    err = "Плагін HazyavaBot не завантажений";
                    return false;
                }
                object ok = HazyavaBot.Call("SpawnNearAdmin", p, e.Title);
                if (ok is bool b && b)
                    return true;
                err = "HazyavaBot не зміг заспавнити бота";
                return false;
            }

            bool patrolHeli = prefab.IndexOf("patrolhelicopter", StringComparison.OrdinalIgnoreCase) >= 0;
            bool chinook = prefab.IndexOf("ch47", StringComparison.OrdinalIgnoreCase) >= 0;

            Vector3 pos;
            Quaternion rot = Quaternion.LookRotation(fwd);

            if (patrolHeli)
            {
                // Same pattern as working heli plugins: above the admin, identity rotation.
                pos = p.transform.position + Vector3.up * 60f;
                rot = Quaternion.identity;
            }
            else if (chinook)
            {
                pos = p.transform.position + fwd * Mathf.Max(12f, e.Dist);
                float g = TerrainMeta.HeightMap.GetHeight(pos);
                pos.y = Mathf.Max(g, p.transform.position.y) + 12f;
            }
            else
            {
                pos = p.transform.position + fwd * e.Dist;
                float ground = TerrainMeta.HeightMap.GetHeight(pos);
                float water = TerrainMeta.WaterMap.GetHeight(pos);
                if (e.Water)
                {
                    if (water - ground < 1.5f)
                    {
                        err = "Перед тобою (" + e.Dist + " м) немає води — стань біля моря і дивись на воду";
                        return false;
                    }
                    pos.y = water + 0.4f;
                }
                else if (IsBanditBareEntry(e))
                {
                    // Raycast plant — avoid float from Max(adminY)+0.8.
                    pos = SnapNpcToGround(pos);
                }
                else
                {
                    pos.y = Mathf.Max(ground, p.transform.position.y) + 0.8f;
                }
            }

            BaseEntity ent;
            try
            {
                ent = GameManager.server.CreateEntity(prefab, pos, rot, true);
            }
            catch (Exception ex)
            {
                PrintWarning("Prefab spawn failed (" + prefab + "): " + ex.Message);
                ent = null;
            }

            if (ent == null)
            {
                err = "Префаб не створився: " + e.Title + " (" + prefab + ")";
                PrintWarning(err);
                return false;
            }

            ent.enableSaving = false;
            ent.Spawn();

            // Patrol heli class is PatrolHelicopter (not BaseHelicopter / scrap heli).
            if (patrolHeli)
                Puts("Spawned patrol heli netId=" + (ent.net != null ? ent.net.ID.Value.ToString() : "?") + " type=" + ent.GetType().Name);

            ConfigureAdminSpawnedNpc(ent, e);
            TopUpFuel(ent);
            return true;
        }

        /// <summary>
        /// Admin-spawned human NPCs: killable + NavMesh movement.
        /// Monument/RT NPCs are never tagged here.
        /// </summary>
        private void ConfigureAdminSpawnedNpc(BaseEntity ent, SpawnEntry entry)
        {
            NPCPlayer npc = ent as NPCPlayer;
            if (npc == null || npc.net == null)
                return;

            ulong nid = npc.net.ID.Value;
            _adminSpawnedNpcs.Add(nid);

            string title = entry != null ? entry.Title : null;
            if (!string.IsNullOrEmpty(title))
            {
                try { npc.displayName = title; } catch { /* ignore */ }
                try { npc._name = title; } catch { /* ignore */ }
                try { npc.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
            }

            float hp = 150f;
            string prefab = npc.ShortPrefabName ?? string.Empty;
            if (prefab.IndexOf("heavy", StringComparison.OrdinalIgnoreCase) >= 0)
                hp = 300f;
            else if (prefab.IndexOf("dweller", StringComparison.OrdinalIgnoreCase) >= 0)
                hp = 175f;

            try
            {
                npc.startHealth = hp;
                npc.InitializeHealth(hp, hp);
                npc.SetMaxHealth(hp);
                npc.health = hp;
            }
            catch (Exception ex)
            {
                PrintWarning("NPC health setup failed: " + ex.Message);
            }

            EnableNpcMovement(npc);

            bool stripWear = IsBanditBareEntry(entry);
            if (stripWear)
            {
                _passiveUntilHurt.Add(nid);
                PlantNpcOnGround(npc);
                // Loadout can fill wear a tick after Spawn — strip twice.
                StripNpcWear(npc);
                NextTick(() =>
                {
                    StripNpcWear(npc);
                    PlantNpcOnGround(npc);
                });
                timer.Once(0.5f, () =>
                {
                    StripNpcWear(npc);
                    PlantNpcOnGround(npc);
                });
            }

            Puts("Admin NPC mortal+move netId=" + nid + " type=" + npc.GetType().Name + " hp=" + hp
                 + (stripWear ? " stripWear passiveUntilHurt" : string.Empty));
        }

        private static bool IsBanditBareEntry(SpawnEntry entry)
        {
            if (entry == null)
                return false;
            if (entry.Id == "npc:bandit_bare")
                return true;
            return entry.Shortname != null
                && entry.Shortname.Equals("bandit_bare", StringComparison.OrdinalIgnoreCase);
        }

        private static Vector3 SnapNpcToGround(Vector3 pos)
        {
            Vector3 origin = pos + Vector3.up * 2f;
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, 8f, NpcGroundMask, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
            else
                pos.y = TerrainMeta.HeightMap.GetHeight(pos);
            return pos;
        }

        private static void PlantNpcOnGround(NPCPlayer npc)
        {
            if (npc == null || npc.IsDestroyed)
                return;

            Vector3 p = SnapNpcToGround(npc.transform.position);
            npc.MovePosition(p);
            npc.TransformChanged();

            RustNavMeshAgent agent = GetNpcNav(npc);
            if (agent != null)
            {
                try
                {
                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(p, out hit, 24f, NavMesh.AllAreas))
                    {
                        try { agent.WarpToWorldPosition(hit.position); } catch { /* ignore */ }
                        npc.transform.position = hit.position;
                    }
                }
                catch { /* ignore */ }
            }

            try { npc.SendNetworkUpdate(); } catch { /* ignore */ }
        }

        private static void StripNpcWear(NPCPlayer npc)
        {
            if (npc == null || npc.IsDestroyed || npc.inventory == null)
                return;

            try
            {
                ItemContainer wear = npc.inventory.containerWear;
                if (wear != null)
                {
                    List<Item> copy = new List<Item>(wear.itemList);
                    for (int i = 0; i < copy.Count; i++)
                    {
                        Item it = copy[i];
                        if (it != null)
                            it.Remove();
                    }
                }

                // SV_ClothingChanged removed in Rust 2637+ — network refresh only.
                try { npc.SendNetworkUpdate(); } catch { /* ignore */ }
            }
            catch (Exception)
            {
                /* ignore */
            }
        }

        private object OnNpcTarget(BaseEntity owner, BaseEntity entity)
        {
            return BlockPassiveNpcTarget(owner) ? (object)true : null;
        }

        private object OnNpcTarget(HumanNPC npc, BaseEntity entity)
        {
            return BlockPassiveNpcTarget(npc) ? (object)true : null;
        }

        private object OnNpcTarget(BaseNpc npc, BaseEntity entity)
        {
            return BlockPassiveNpcTarget(npc) ? (object)true : null;
        }

        private bool BlockPassiveNpcTarget(BaseEntity owner)
        {
            if (owner == null || owner.net == null || _passiveUntilHurt.Count == 0)
                return false;
            return _passiveUntilHurt.Contains(owner.net.ID.Value);
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (entity == null || entity.net == null || _passiveUntilHurt.Count == 0)
                return null;

            ulong nid = entity.net.ID.Value;
            if (!_passiveUntilHurt.Contains(nid))
                return null;

            BasePlayer attacker = info != null ? info.InitiatorPlayer : null;
            if (attacker == null || attacker.IsNpc)
                return null;

            // First player hit → allow normal aggro + kick Brain (passive OnNpcTarget starved AI).
            _passiveUntilHurt.Remove(nid);
            Puts("Passive NPC aggro unlocked netId=" + nid + " by " + attacker.displayName);

            NPCPlayer npc = entity as NPCPlayer;
            if (npc != null && !npc.IsDestroyed)
            {
                ForceNpcAggro(npc, attacker);
                _aggroTarget[nid] = (ulong)attacker.userID;
                _aggroBoostUntil[nid] = Time.realtimeSinceStartup + 15f;
            }

            return null;
        }

        private void BoostRecentAggro()
        {
            if (_aggroBoostUntil.Count == 0)
                return;

            float now = Time.realtimeSinceStartup;
            List<ulong> done = null;
            foreach (KeyValuePair<ulong, float> kv in _aggroBoostUntil)
            {
                ulong nid = kv.Key;
                if (now > kv.Value)
                {
                    if (done == null) done = new List<ulong>();
                    done.Add(nid);
                    continue;
                }

                BaseNetworkable bn = BaseNetworkable.serverEntities.Find(new NetworkableId(nid));
                NPCPlayer npc = bn as NPCPlayer;
                if (npc == null || npc.IsDestroyed)
                {
                    if (done == null) done = new List<ulong>();
                    done.Add(nid);
                    continue;
                }

                ulong tid;
                if (!_aggroTarget.TryGetValue(nid, out tid))
                    continue;
                BasePlayer target = BasePlayer.FindByID(tid) ?? BasePlayer.FindSleeping(tid);
                if (target == null || target.IsDestroyed || target.IsDead())
                    continue;

                ForceNpcAggro(npc, target);
            }

            if (done == null)
                return;
            for (int i = 0; i < done.Count; i++)
            {
                _aggroBoostUntil.Remove(done[i]);
                _aggroTarget.Remove(done[i]);
            }
        }

        private void ForceNpcAggro(NPCPlayer npc, BasePlayer attacker)
        {
            if (npc == null || npc.IsDestroyed || attacker == null || attacker.IsDestroyed)
                return;

            EnableNpcMovement(npc);

            try
            {
                if (!string.IsNullOrEmpty(npc.displayName))
                    npc.SendNetworkUpdateImmediate();
            }
            catch { /* ignore */ }

            HumanNPC human = npc as HumanNPC;
            if (human != null && human.Brain != null)
            {
                try { human.Brain.enabled = true; } catch { /* ignore */ }
                try { human.Brain.AllowedToSleep = false; } catch { /* ignore */ }
                try { human.Brain.ForceSetAge(0f); } catch { /* ignore */ }

                try
                {
                    if (human.Brain.Senses != null && human.Brain.Senses.Memory != null)
                        human.Brain.Senses.Memory.SetKnown(attacker, human, null);
                }
                catch { /* ignore */ }

                try
                {
                    if (human.Brain.Events != null && human.Brain.Events.Memory != null)
                    {
                        int slot = human.Brain.Events.CurrentInputMemorySlot;
                        human.Brain.Events.Memory.Entity.Set(attacker, slot);
                    }
                }
                catch { /* ignore */ }

                try
                {
                    if (human.Brain.Navigator != null)
                        human.Brain.Navigator.SetDestination(attacker.transform.position, BaseNavigator.NavigationSpeed.Fast);
                }
                catch { /* ignore */ }
            }

            RustNavMeshAgent agent = GetNpcNav(npc);
            TryNpcSetDestination(npc, agent, attacker.transform.position);

            try
            {
                Vector3 to = attacker.transform.position - npc.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    npc.OverrideViewAngles(Quaternion.LookRotation(to.normalized).eulerAngles);
                npc.SendNetworkUpdate();
            }
            catch { /* ignore */ }
        }

        private static RustNavMeshAgent GetNpcNav(NPCPlayer npc)
        {
            if (npc == null)
                return null;
            try
            {
                RustNavMeshAgent a = npc.NavAgent;
                if (a != null)
                    return a;
            }
            catch { /* ignore */ }
            return npc.GetComponent<RustNavMeshAgent>();
        }

        private static void TryInvokeBool(object target, string method, bool value)
        {
            if (target == null)
                return;
            try
            {
                MethodInfo mi = target.GetType().GetMethod(
                    method,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(bool) },
                    null);
                if (mi != null)
                    mi.Invoke(target, new object[] { value });
            }
            catch { /* ignore */ }
        }

        private static void EnableNpcMovement(NPCPlayer npc)
        {
            if (npc == null || npc.IsDestroyed)
                return;

            RustNavMeshAgent agent = GetNpcNav(npc);
            if (agent == null)
                return;

            try { agent.enabled = true; } catch { /* ignore */ }
            // Gen2: method may live on agent or NPC; not always public on this build.
            TryInvokeBool(agent, "SetNavMeshEnabled", true);
            TryInvokeBool(npc, "SetNavMeshEnabled", true);
            TryInvokeBool(npc, "CanEnableNavMeshNavigation", true);

            try
            {
                NavMeshHit hit;
                Vector3 pos = npc.transform.position;
                if (NavMesh.SamplePosition(pos, out hit, 24f, NavMesh.AllAreas))
                {
                    try { agent.WarpToWorldPosition(hit.position); } catch { /* ignore */ }
                    npc.transform.position = hit.position;
                }
            }
            catch { /* ignore */ }

            HumanNPC human = npc as HumanNPC;
            if (human != null && human.Brain != null)
            {
                try { human.Brain.enabled = true; } catch { /* ignore */ }
            }
        }

        private static bool TryNpcSetDestination(NPCPlayer npc, RustNavMeshAgent agent, Vector3 dest)
        {
            if (agent == null)
                return false;

            Vector3 facing = dest - npc.transform.position;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f)
                facing = npc.transform.forward;
            facing.Normalize();

            try
            {
                // SetDestinationFacing(Vector3 dest, Vector3 facingWS, float, Speeds?)
                agent.SetDestinationFacing(dest, facing, 1f, null);
                return true;
            }
            catch { /* try reflection fallbacks */ }

            try
            {
                MethodInfo mi = agent.GetType().GetMethod(
                    "SetDestinationWithParams",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (mi != null)
                {
                    ParameterInfo[] ps = mi.GetParameters();
                    object[] args = new object[ps.Length];
                    bool usedDest = false;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        Type pt = ps[i].ParameterType;
                        if (pt == typeof(Vector3))
                        {
                            args[i] = usedDest ? facing : dest;
                            usedDest = true;
                        }
                        else if (pt == typeof(float))
                            args[i] = 1f;
                        else if (pt == typeof(bool))
                            args[i] = true;
                        else if (Nullable.GetUnderlyingType(pt) != null)
                            args[i] = null;
                        else if (pt.IsEnum)
                            args[i] = Enum.GetValues(pt).GetValue(0);
                        else if (pt.IsValueType)
                            args[i] = Activator.CreateInstance(pt);
                        else
                            args[i] = null;
                    }
                    mi.Invoke(agent, args);
                    return true;
                }
            }
            catch { /* ignore */ }

            return false;
        }

        private void WanderAdminSpawnedNpcs()
        {
            if (_adminSpawnedNpcs.Count == 0)
                return;

            List<ulong> snapshot = new List<ulong>(_adminSpawnedNpcs);
            for (int i = 0; i < snapshot.Count; i++)
            {
                ulong nid = snapshot[i];
                BaseNetworkable bn = BaseNetworkable.serverEntities.Find(new NetworkableId(nid));
                NPCPlayer npc = bn as NPCPlayer;
                if (npc == null || npc.IsDestroyed)
                {
                    _adminSpawnedNpcs.Remove(nid);
                    continue;
                }

                // Scientists / guards with brains already roam/patrol — only push brainless vendors.
                HumanNPC human = npc as HumanNPC;
                if (human != null && human.Brain != null && human.Brain.enabled)
                    continue;

                RustNavMeshAgent agent = GetNpcNav(npc);
                if (agent == null || !agent.enabled)
                {
                    EnableNpcMovement(npc);
                    agent = GetNpcNav(npc);
                    if (agent == null)
                        continue;
                }

                Vector3 offset = new Vector3(UnityEngine.Random.Range(-14f, 14f), 0f, UnityEngine.Random.Range(-14f, 14f));
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(npc.transform.position + offset, out hit, 20f, NavMesh.AllAreas))
                    continue;

                TryNpcSetDestination(npc, agent, hit.position);
            }
        }

        private void OnEntityKill(BaseNetworkable entity)
        {
            if (entity?.net == null)
                return;
            ulong nid = entity.net.ID.Value;
            _adminSpawnedNpcs.Remove(nid);
            _passiveUntilHurt.Remove(nid);
            _aggroTarget.Remove(nid);
            _aggroBoostUntil.Remove(nid);
        }

        private static void TopUpFuel(BaseEntity ent)
        {
            try
            {
                BaseVehicle bv = ent as BaseVehicle;
                if (bv == null)
                    return;
                IFuelSystem sys = bv.GetFuelSystem();
                if (sys == null)
                    return;
                sys.AddFuel(100);
            }
            catch
            {
            }
        }

        private int GiveEntry(BasePlayer player, SpawnEntry entry, int total)
        {
            ItemDefinition def = ItemManager.FindItemDefinition(entry.Shortname);
            int stack = def != null && def.stackable > 0 ? def.stackable : 1;
            total = Mathf.Clamp(total, 1, 10000);

            Plugin plugin = entry.Custom ? plugins.Find(entry.PluginName) : null;
            int remaining = total;
            int given = 0;
            int guard = 0;

            while (remaining > 0 && guard++ < 60)
            {
                int chunk = Mathf.Min(remaining, stack);
                Item item = null;

                if (plugin != null && plugin.IsLoaded)
                    item = plugin.Call("API_Create", chunk) as Item;

                if (item == null)
                {
                    item = ItemManager.CreateByName(entry.Shortname, chunk, entry.Skin);
                    if (item != null && entry.Custom && !string.IsNullOrEmpty(entry.Title))
                        item.name = entry.Title;
                }

                if (item == null)
                    break;

                if (!player.inventory.GiveItem(item))
                    item.Drop(player.GetDropPosition(), player.GetDropVelocity());

                given += chunk;
                remaining -= chunk;
            }

            return given;
        }

        private static string DictStr(Dictionary<string, object> d, string key, string fallback)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null)
                return fallback;
            return Convert.ToString(v) ?? fallback;
        }

        private static ulong DictUlong(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null)
                return 0UL;
            try { return Convert.ToUInt64(v); }
            catch { return 0UL; }
        }

        #endregion

        #region Players actions

        private void CmdPick(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            ulong id;
            if (!ulong.TryParse(arg.GetString(0, "0"), out id))
                return;

            UiState st = GetUi(player);
            st.Selected = id;
            st.InvSel = 0;
            st.Confirm = null;
            RefreshPlayers(player, true, true);
        }

        private void CmdFilter(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            string f = arg.GetString(0, "online").ToLowerInvariant();
            UiState st = GetUi(player);
            st.Filter = f == "sleep" ? "sleep" : f == "bans" ? "bans" : "online";
            st.PlayerPage = 0;
            st.Selected = 0;
            st.Confirm = null;
            Refresh(player, false, false, true, false);
        }

        private void CmdSearch(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            UiState st = GetUi(player);
            st.Search = ArgText(arg);
            st.PlayerPage = 0;
            RefreshPlayers(player, true, false);
        }

        private void CmdReason(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;
            GetUi(player).Reason = ArgText(arg);
        }

        private static string ArgText(ConsoleSystem.Arg arg)
        {
            string s = arg.FullString.ToString();
            return string.IsNullOrEmpty(s) ? string.Empty : s.Trim().Trim('"');
        }

        private static bool NeedsConfirm(string action)
        {
            switch (action)
            {
                case "kick":
                case "ban":
                case "kill":
                case "strip":
                case "resetbp":
                case "resetmeta":
                    return true;
            }
            return false;
        }

        private static BasePlayer FindTarget(ulong id)
        {
            return BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
        }

        private void CmdAct(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null || !RequireMaster(admin))
                return;

            string action = arg.GetString(0, string.Empty).ToLowerInvariant();
            ulong id;
            if (!ulong.TryParse(arg.GetString(1, "0"), out id) || id == 0)
                return;

            UiState st = GetUi(admin);
            st.Selected = id;
            bool self = id == (ulong)admin.userID;

            if (NeedsConfirm(action))
            {
                string key = action + ":" + id;
                if (st.Confirm != key || Time.realtimeSinceStartup > st.ConfirmUntil)
                {
                    st.Confirm = key;
                    st.ConfirmUntil = Time.realtimeSinceStartup + 5f;
                    RefreshPlayers(admin, false, true);
                    timer.Once(5.2f, () =>
                    {
                        if (st.Confirm == key && Time.realtimeSinceStartup > st.ConfirmUntil)
                        {
                            st.Confirm = null;
                            RefreshPlayers(admin, false, true);
                        }
                    });
                    return;
                }
            }
            st.Confirm = null;

            BasePlayer t = FindTarget(id);
            string name = t != null ? t.displayName : (ServerUsers.Get(id)?.username ?? id.ToString());
            string reason = string.IsNullOrWhiteSpace(st.Reason) ? null : st.Reason;
            string msg = null;

            try
            {
                switch (action)
                {
                    case "tpto":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        _back[(ulong)admin.userID] = admin.transform.position;
                        TeleportTo(admin, t.transform.position);
                        msg = "Телепорт до " + name;
                        break;

                    case "tphere":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        TeleportTo(t, admin.transform.position);
                        msg = name + " телепортовано до тебе";
                        break;

                    case "tptc":
                    case "tpbed":
                        {
                            bool tc = action == "tptc";
                            List<Vector3> spots = FindOwnedPositions(id, tc);
                            if (spots.Count == 0)
                            {
                                msg = tc ? name + ": шаф (TC) не знайдено" : name + ": спальних мішків/ліжок не знайдено";
                                break;
                            }
                            string ck = (tc ? "tc:" : "bed:") + id;
                            int idx;
                            st.Cycle.TryGetValue(ck, out idx);
                            idx = idx % spots.Count;
                            st.Cycle[ck] = idx + 1;
                            _back[(ulong)admin.userID] = admin.transform.position;
                            TeleportTo(admin, spots[idx] + Vector3.up * 1.5f);
                            msg = (tc ? "Шафа " : "Ліжко ") + (idx + 1) + "/" + spots.Count + " гравця " + name;
                            break;
                        }

                    case "heal":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        if (t.IsWounded()) t.StopWounded();
                        t.Heal(t.MaxHealth());
                        msg = "Вилікувано: " + name;
                        break;

                    case "recover":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        ApplyOwnState(t, "all");
                        msg = "Стан відновлено (їжа, вода, радіація, температура): " + name;
                        break;

                    case "resetmeta":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        t.metabolism.Reset();
                        msg = "Метаболізм скинуто до стартового: " + name;
                        break;

                    case "hurt":
                        if (t == null || self) { msg = self ? "Не можна на собі" : "Гравця не знайдено"; break; }
                        t.Hurt(25f);
                        msg = name + ": −25 здоров'я";
                        break;

                    case "invui":
                        st.InvMode = true;
                        st.InvSel = 0;
                        break;

                    case "inv":
                        DestroyUi(admin);
                        RunChat(admin, "/viewinv " + id);
                        return;

                    case "strip":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        t.inventory.Strip();
                        msg = "Інвентар очищено: " + name;
                        break;

                    case "resetbp":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        t.blueprints.Reset();
                        msg = "Креслення скинуто: " + name;
                        break;

                    case "mute":
                        if (t == null) { msg = "Гравця не знайдено"; break; }
                        bool muted = t.HasPlayerFlag(BasePlayer.PlayerFlags.ChatMute);
                        t.SetPlayerFlag(BasePlayer.PlayerFlags.ChatMute, !muted);
                        msg = muted ? "Мут знято: " + name : "Мут чату: " + name;
                        break;

                    case "kick":
                        if (t == null || self || !t.IsConnected) { msg = self ? "Не можна кікнути себе" : "Гравець не в мережі"; break; }
                        t.Kick(reason ?? "Кік адміністратором");
                        msg = "Кікнуто: " + name;
                        break;

                    case "ban":
                        if (self) { msg = "Не можна забанити себе"; break; }
                        ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "banid", id.ToString(), name, reason ?? "Бан адміністратором");
                        ServerUsers.Save();
                        if (t != null && t.IsConnected)
                            t.Kick("Бан: " + (reason ?? "порушення правил"));
                        msg = "Забанено: " + name;
                        break;

                    case "unban":
                        ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "unban", id.ToString());
                        ServerUsers.Save();
                        msg = "Розбанено: " + name;
                        break;

                    case "kill":
                        if (t == null || self) { msg = self ? "Не можна вбити себе" : "Гравця не знайдено"; break; }
                        t.Die();
                        msg = "Вбито: " + name;
                        break;
                }
            }
            catch (Exception e)
            {
                PrintWarning("Player action '" + action + "' failed: " + e.Message);
                msg = "Помилка дії: " + e.Message;
            }

            if (msg != null)
                Notify(admin, msg);

            bool listChanged = action == "ban" || action == "unban" || action == "kick";
            RefreshPlayers(admin, listChanged, true);
        }

        private List<Vector3> FindOwnedPositions(ulong id, bool tc)
        {
            var res = new List<Vector3>();
            foreach (BaseNetworkable n in BaseNetworkable.serverEntities)
            {
                if (tc)
                {
                    BuildingPrivlidge priv = n as BuildingPrivlidge;
                    if (priv == null)
                        continue;
                    bool mine = priv.OwnerID == id;
                    if (!mine && priv.authorizedPlayers != null)
                    {
                        foreach (var a in priv.authorizedPlayers)
                        {
                            if (a == id)
                            {
                                mine = true;
                                break;
                            }
                        }
                    }
                    if (mine)
                        res.Add(priv.transform.position);
                }
                else
                {
                    SleepingBag bag = n as SleepingBag;
                    if (bag != null && (bag.deployerUserID == id || bag.OwnerID == id))
                        res.Add(bag.transform.position);
                }
            }
            return res;
        }

        private static List<PlRow> CollectPlayers(string filter, string search)
        {
            var list = new List<PlRow>();
            if (filter == "bans")
            {
                foreach (ServerUsers.User u in ServerUsers.GetAll(ServerUsers.UserGroup.Banned))
                    list.Add(new PlRow { Id = u.steamid, Name = string.IsNullOrEmpty(u.username) ? u.steamid.ToString() : u.username, Banned = true });
            }
            else if (filter == "sleep")
            {
                foreach (BasePlayer p in BasePlayer.sleepingPlayerList)
                {
                    if (p != null && !p.IsNpc)
                        list.Add(new PlRow { Id = (ulong)p.userID, Name = p.displayName ?? "?" });
                }
            }
            else
            {
                foreach (BasePlayer p in BasePlayer.activePlayerList)
                {
                    if (p != null && !p.IsNpc && p.IsConnected)
                        list.Add(new PlRow { Id = (ulong)p.userID, Name = p.displayName ?? "?", Online = true });
                }
            }

            if (!string.IsNullOrEmpty(search))
            {
                list = list.FindAll(r => (r.Name ?? string.Empty).IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0
                                         || r.Id.ToString().Contains(search));
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        private static int CountFilter(string filter)
        {
            int n = 0;
            if (filter == "bans")
            {
                foreach (ServerUsers.User u in ServerUsers.GetAll(ServerUsers.UserGroup.Banned))
                    n++;
            }
            else if (filter == "sleep")
            {
                foreach (BasePlayer p in BasePlayer.sleepingPlayerList)
                    if (p != null && !p.IsNpc) n++;
            }
            else
            {
                foreach (BasePlayer p in BasePlayer.activePlayerList)
                    if (p != null && !p.IsNpc && p.IsConnected) n++;
            }
            return n;
        }

        #endregion

        #region Feedback + refresh (no full redraw => no flicker)

        private bool IsOpen(BasePlayer p)
        {
            UiState st;
            return p != null && !p.IsDestroyed && p.IsConnected
                   && _ui.TryGetValue((ulong)p.userID, out st) && st != null && st.Open;
        }

        private void Notify(BasePlayer p, string text)
        {
            if (p == null)
                return;

            UiState st = GetUi(p);
            if (!IsOpen(p))
            {
                p.ChatMessage(text);
                return;
            }

            float until = Time.realtimeSinceStartup + 4f;
            st.Flash = text;
            st.FlashUntil = until;
            Refresh(p, false, false, false, true);
            timer.Once(4.2f, () =>
            {
                if (IsOpen(p) && st.FlashUntil <= Time.realtimeSinceStartup)
                {
                    st.Flash = null;
                    Refresh(p, false, false, false, true);
                }
            });
        }

        // ------------------------------------------------------------------------------------------------
        // Flicker-free redraw (double buffering).
        // Destroy-then-add leaves at least one frame without the layer (the blink). Instead every redraw builds the
        // layer under a NEW unique name, adds it, and only then destroys the previous copy. Builders keep using the
        // logical constant names; Commit() rewrites Name/Parent of the new elements to the real (suffixed) names.
        // ------------------------------------------------------------------------------------------------

        private static readonly string[] BodyLayers =
        {
            UiBody, UiPlList, UiPlDetail, UiSpCats, UiSpTop, UiSpQty, UiSpPg, UiSpGrid
        };

        /// <summary>Maps a logical element name to the name currently alive on the client.</summary>
        private static string Real(UiState st, string name)
        {
            if (string.IsNullOrEmpty(name) || st.Act.Count == 0)
                return name;

            string best = null;
            foreach (KeyValuePair<string, string> kv in st.Act)
            {
                if ((name == kv.Key || name.StartsWith(kv.Key + ".", StringComparison.Ordinal))
                    && (best == null || kv.Key.Length > best.Length))
                    best = kv.Key;
            }
            return best == null ? name : st.Act[best] + name.Substring(best.Length);
        }

        /// <summary>Adds the freshly built layers first, then removes the copies they replace.</summary>
        private void Commit(BasePlayer p, UiState st, CuiElementContainer ui, params string[] replaced)
        {
            var olds = new List<string>();
            for (int i = 0; i < replaced.Length; i++)
                olds.Add(Real(st, replaced[i]));

            st.Gen++;
            for (int i = 0; i < replaced.Length; i++)
            {
                string logical = replaced[i];
                var drop = new List<string>();
                foreach (string k in st.Act.Keys)
                    if (k == logical || k.StartsWith(logical + ".", StringComparison.Ordinal))
                        drop.Add(k);
                for (int d = 0; d < drop.Count; d++)
                    st.Act.Remove(drop[d]);
            }
            for (int i = 0; i < replaced.Length; i++)
                st.Act[replaced[i]] = Real(st, replaced[i]) + "~" + st.Gen;

            for (int i = 0; i < ui.Count; i++)
            {
                CuiElement e = ui[i];
                e.Name = Real(st, e.Name);
                e.Parent = Real(st, e.Parent);
            }

            CuiHelper.AddUi(p, ui);
            for (int i = 0; i < olds.Count; i++)
                CuiHelper.DestroyUi(p, olds[i]);
        }

        /// <summary>Redraw only the requested layers of an already open panel.</summary>
        private void Refresh(BasePlayer p, bool header, bool tabs, bool body, bool footer)
        {
            if (!IsOpen(p))
                return;

            UiState st = GetUi(p);
            bool master = MasterOn(p);
            var ui = new CuiElementContainer();
            var layers = new List<string>();

            // the toast must stay above the freshly drawn body
            if (body)
                footer = true;

            if (header) { BuildHeader(ui, master); layers.Add(UiHeader); }
            if (tabs) { BuildTabs(ui, st); layers.Add(UiTabs); }
            if (body) { BuildBody(ui, p, st, master); layers.AddRange(BodyLayers); }
            if (footer) { BuildFooter(ui, st, master); layers.Add(UiFooter); }

            Commit(p, st, ui, layers.ToArray());
        }

        /// <summary>Redraw single switch rows on the Main tab.</summary>
        private void RefreshRows(BasePlayer p, params string[] keys)
        {
            if (!IsOpen(p))
                return;

            UiState st = GetUi(p);
            if (st.Tab != "main")
                return;

            bool master = MasterOn(p);
            var ui = new CuiElementContainer();
            var layers = new List<string>();
            for (int i = 0; i < keys.Length; i++)
            {
                SwitchMeta m = FindSwitch(keys[i]);
                if (m == null)
                    continue;
                SwitchRow(ui, SecName(m.Section), RowName(m.Key), 44f + m.Index * 52f, m.Title, m.Hint,
                    master && SwitchOn(p, st, m.Key), master, "admpanel.toggle " + m.Key);
                layers.Add(RowName(m.Key));
            }
            BuildFooter(ui, st, master);
            layers.Add(UiFooter);
            Commit(p, st, ui, layers.ToArray());
        }

        private void RefreshPlayers(BasePlayer p, bool list, bool detail)
        {
            if (!IsOpen(p))
                return;
            UiState st = GetUi(p);
            if (st.Tab != "players")
                return;

            bool master = MasterOn(p);
            var ui = new CuiElementContainer();
            var layers = new List<string>();
            if (list) { BuildPlList(ui, p, st); layers.Add(UiPlList); }
            if (detail) { BuildPlDetail(ui, p, st, master); layers.Add(UiPlDetail); }
            BuildFooter(ui, st, master);
            layers.Add(UiFooter);
            Commit(p, st, ui, layers.ToArray());
        }

        private static SwitchMeta FindSwitch(string key)
        {
            for (int i = 0; i < Switches.Length; i++)
                if (Switches[i].Key == key)
                    return Switches[i];
            return null;
        }

        private static string RowName(string key) => UiBody + ".Row." + key;
        private static string SecName(string section) => UiBody + ".Sec." + section;

        #endregion

        #region Panel shell

        private void OpenPanel(BasePlayer player)
        {
            CuiHelper.DestroyUi(player, UiRoot);

            UiState st = GetUi(player);
            st.Open = true;
            st.Act.Clear(); // whole tree is rebuilt under the logical names
            if (st.Tab == "spawn")
                RebuildCatalog();
            bool master = MasterOn(player);

            var ui = new CuiElementContainer();

            ui.Add(new CuiElement
            {
                Parent = "Overlay",
                Name = UiRoot,
                Components =
                {
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" },
                    new CuiNeedsCursorComponent()
                }
            });

            // Dimmer behind the card: click outside closes.
            Button(ui, UiRoot, UiRoot + ".Dim", "0 0 0 0.62", "admpanel.close", Full());

            Panel(ui, UiRoot, UiCard, ColCard, R("0.5 0.5", "0.5 0.5", -CardW / 2f, -CardH / 2f, CardW / 2f, CardH / 2f));
            Outline(ui, UiCard, ColLine, 1f);

            BuildHeader(ui, master);
            BuildTabs(ui, st);
            BuildBody(ui, player, st, master);
            BuildFooter(ui, st, master);

            CuiHelper.AddUi(player, ui);
        }

        private void DestroyUi(BasePlayer player)
        {
            if (player == null)
                return;
            CuiHelper.DestroyUi(player, UiRoot);
            UiState st;
            if (_ui.TryGetValue((ulong)player.userID, out st) && st != null)
                st.Open = false;
        }

        private void BuildHeader(CuiElementContainer ui, bool master)
        {
            string header = Panel(ui, UiCard, UiHeader, ColHeader, R("0 1", "1 1", 0f, -60f, 0f, 0f));
            Panel(ui, header, null, ColAccent, R("0 0", "1 0", 0f, -1f, 0f, 0f));

            Label(ui, header, "АДМІН-ПАНЕЛЬ", 20, FontBold, TextAnchor.MiddleLeft, ColAccent,
                R("0 0", "0 1", 20f, 6f, 300f, -6f));
            Label(ui, header, "Hazyava \u00b7 FOSS + власні тулзи \u00b7 керування лише тут", 10, Font, TextAnchor.LowerLeft, ColDim,
                R("0 0", "0 1", 20f, 4f, 420f, -40f));

            string sess = Button(ui, header, null, master ? "0.14 0.24 0.17 1" : ColRow, "admpanel.master",
                R("1 0.5", "1 0.5", -360f, -20f, -64f, 20f));
            Label(ui, sess, "Адмін-сесія", 14, FontBold, TextAnchor.MiddleLeft, ColText,
                R("0 0", "1 1", 14f, 0f, -80f, 0f));
            DrawSwitch(ui, sess, master, true);

            string x = Button(ui, header, null, ColDanger, "admpanel.close",
                R("1 0.5", "1 0.5", -48f, -16f, -16f, 16f));
            Label(ui, x, "\u2715", 15, FontBold, TextAnchor.MiddleCenter, ColText, Full());
        }

        private static readonly string[][] TabDefs =
        {
            new[] { "main", "Головна", "assets/icons/home.png" },
            new[] { "tools", "Інструменти", "assets/icons/tools.png" },
            new[] { "world", "Світ", "assets/icons/stopwatch.png" },
            new[] { "spawn", "Спавн", "assets/icons/add.png" },
            new[] { "players", "Гравці", "assets/icons/examine.png" }
        };

        private void BuildTabs(CuiElementContainer ui, UiState st)
        {
            string bar = Panel(ui, UiCard, UiTabs, "0 0 0 0", R("0 1", "1 1", 0f, -108f, 0f, -62f));
            for (int i = 0; i < TabDefs.Length; i++)
            {
                string[] d = TabDefs[i];
                bool on = st.Tab == d[0];
                float left = 16f + i * 172f;
                string btn = Button(ui, bar, null, on ? ColTabOn : ColTabIdle, "admpanel.tab " + d[0],
                R("0 0", "0 1", left, 4f, left + 164f, 0f));
                Sprite(ui, btn, d[2], on ? ColAccent : ColDim, R("0 0.5", "0 0.5", 14f, -9f, 32f, 9f));
                Label(ui, btn, d[1], 14, FontBold, TextAnchor.MiddleLeft, on ? ColText : ColDim,
                R("0 0", "1 1", 42f, 0f, 0f, 0f));
            if (on)
                Panel(ui, btn, null, ColAccent, R("0 0", "1 0", 0f, 0f, 0f, 3f));
            }
        }

        /// <summary>No static status bar anymore: this layer only shows a short toast (over the body) while a message is active.</summary>
        private void BuildFooter(CuiElementContainer ui, UiState st, bool master)
        {
            bool flash = !string.IsNullOrEmpty(st.Flash) && st.FlashUntil > Time.realtimeSinceStartup;
            if (!flash)
                return;

            string toast = Panel(ui, UiCard, UiFooter, ColGood, R("0.5 0", "0.5 0", -280f, 22f, 280f, 56f));
            Outline(ui, toast, "0.30 0.62 0.38 1", 1f);
            Label(ui, toast, st.Flash, 12, FontBold, TextAnchor.MiddleCenter, ColText, R("0 0", "1 1", 10f, 0f, -10f, 0f));
        }

        private void BuildBody(CuiElementContainer ui, BasePlayer player, UiState st, bool master)
        {
            string body = Panel(ui, UiCard, UiBody, "0 0 0 0", R("0 0", "1 1", 16f, 16f, -16f, -116f));
            switch (st.Tab)
            {
                case "tools": BuildToolsTab(ui, body, master); break;
                case "world": BuildWorldTab(ui, body, player, master); break;
                case "spawn": BuildSpawnTab(ui, body, st, master); break;
                case "players": BuildPlayersTab(ui, body, player, st, master); break;
                default: BuildMainTab(ui, body, player, st, master); break;
            }
        }

        #endregion

        #region Main tab

        private void BuildMainTab(CuiElementContainer ui, string body, BasePlayer player, UiState st, bool master)
        {
            const float gap = 12f;
            Section(ui, body, SecName("combat"), "БІЙ", "0 0", "0.3333 1", 0f, -gap / 2f);
            Section(ui, body, SecName("modes"), "РЕЖИМИ", "0.3333 0", "0.6667 1", gap / 2f, -gap / 2f);
            string tp = Section(ui, body, SecName("tp"), "ТЕЛЕПОРТ І ПОЗИЦІЯ", "0.6667 0", "1 1", gap / 2f, 0f);

            for (int i = 0; i < Switches.Length; i++)
            {
                SwitchMeta m = Switches[i];
                SwitchRow(ui, SecName(m.Section), RowName(m.Key), 44f + m.Index * 52f, m.Title, m.Hint,
                    master && SwitchOn(player, st, m.Key), master, "admpanel.toggle " + m.Key);
            }

            ToolCard(ui, tp, 104f, 70f, "Підняти над землею",
                "Застряг під текстурою або в скелі — піднімає на поверхню над твоєю позицією.",
                "admpanel.tool surface", master);
            ToolCard(ui, tp, 182f, 70f, "Повернутися назад",
                "Повертає на місце, де ти був перед останнім телепортом з панелі (до гравця, до шафи, до ліжка).",
                "admpanel.tool back", master);

            Label(ui, tp, "Як працює ТП по мітках: відкрий карту (G), постав маркер \u2014 і тебе перенесе туди. Перемикач вище вмикає/вимикає цю можливість.",
                10, Font, TextAnchor.UpperLeft, ColDim, R("0 1", "1 1", 14f, -330f, -12f, -262f));
        }

        private string Section(CuiElementContainer ui, string parent, string name, string title, string amin, string amax, float l, float r)
        {
            string sec = Panel(ui, parent, name, ColSection, R(amin, amax, l, 0f, r, 0f));
            Label(ui, sec, title, 12, FontBold, TextAnchor.MiddleLeft, ColAccent,
                R("0 1", "1 1", 14f, -34f, -10f, -4f));
            Panel(ui, sec, null, ColLine, R("0 1", "1 1", 10f, -35f, -10f, -34f));
            return sec;
        }

        /// <summary>Row with title, hint and a pill switch; top is the offset from the parent's top edge.</summary>
        private void SwitchRow(CuiElementContainer ui, string parent, string name, float top, string title, string hint,
            bool on, bool enabled, string command)
        {
            string btn = Button(ui, parent, name, enabled ? ColRow : ColRowOff, command,
                R("0 1", "1 1", 10f, -(top + 46f), -10f, -top));

            Label(ui, btn, title, 13, FontBold, TextAnchor.LowerLeft, enabled ? ColText : ColDim,
                R("0 0.5", "1 1", 12f, 0f, -72f, -5f));
            Label(ui, btn, hint, 10, Font, TextAnchor.UpperLeft, ColDim,
                R("0 0", "1 0.5", 12f, 5f, -72f, 0f));
            DrawSwitch(ui, btn, on, enabled);
        }

        /// <summary>Card button with a title and an explanation under it.</summary>
        private void ToolCard(CuiElementContainer ui, string parent, float top, float height, string title, string hint,
            string command, bool enabled)
        {
            string btn = Button(ui, parent, null, enabled ? ColBtn : ColRowOff, enabled ? command : "admpanel.noop",
                R("0 1", "1 1", 10f, -(top + height), -10f, -top));
            Label(ui, btn, title, 13, FontBold, TextAnchor.UpperLeft, enabled ? ColText : ColDim,
                R("0 1", "1 1", 12f, -24f, -12f, -6f));
            Label(ui, btn, hint, 10, Font, TextAnchor.UpperLeft, ColDim,
                R("0 0", "1 1", 12f, 4f, -12f, -26f));
        }

        /// <summary>Pill switch on the right edge of the parent button.</summary>
        private void DrawSwitch(CuiElementContainer ui, string parent, bool on, bool enabled)
        {
            string trackColor = !enabled ? ColSwLock : (on ? ColSwOn : ColSwOff);
            string track = Panel(ui, parent, null, trackColor, R("1 0.5", "1 0.5", -62f, -12f, -14f, 12f));

            float kl = on ? 27f : 3f;
            Panel(ui, track, null, enabled ? ColKnob : "0.45 0.45 0.45 1",
                R("0 0.5", "0 0.5", kl, -9f, kl + 18f, 9f));

            if (on)
                Label(ui, track, "ON", 9, FontBold, TextAnchor.MiddleCenter, "1 1 1 0.9", R("0 0", "0 1", 2f, 0f, 26f, 0f));
            else
                Label(ui, track, "OFF", 9, FontBold, TextAnchor.MiddleCenter, "1 1 1 0.55", R("0 0", "0 1", 22f, 0f, 46f, 0f));
        }

        #endregion

        #region Tools tab

        private void BuildToolsTab(CuiElementContainer ui, string body, bool master)
        {
            const float gap = 12f;
            string left = Section(ui, body, UiBody + ".Sec.radar", "RADAR (ESP) \u2014 ДОДАТКОВІ РЕЖИМИ", "0 0", "0.55 1", 0f, -gap / 2f);
            string right = Section(ui, body, UiBody + ".Sec.objects", "ОБ'ЄКТИ І ДОВІДКА", "0.55 0", "1 1", gap / 2f, 0f);

            var radar = new[]
            {
                new[] { "radarext", "Розширена інформація про гравців", "Додає в ESP деталі по кожному гравцю (стан, предмети в руках). Працює разом із радаром \u2014 спершу ввімкни його на Головній." },
                new[] { "radarui", "Панель фільтрів радара", "Показує або ховає швидку панель кнопок знизу екрана (All, Box, Loot, Npc…), якою обираєш, що саме бачити." },
                new[] { "radaronline", "Ящики лише онлайн-гравців", "Для фільтра box: показувати тільки ящики тих, хто зараз у мережі. Корисно, щоб не бачити забиті бази сплячих." },
                new[] { "radarbuildings", "Підписи будівель поблизу", "Малює над базами навколо тебе власників і стан будівель. Лінії зникають приблизно через 60 с." },
                new[] { "radardrops", "Предмети на землі", "Підсвічує всі випалі предмети та лут у радіусі навколо тебе (~60 с), щоб нічого не загубилось." }
            };

            for (int i = 0; i < radar.Length; i++)
                ToolCard(ui, left, 44f + i * 78f, 72f, radar[i][1], radar[i][2], "admpanel.tool " + radar[i][0], master);

            ToolCard(ui, right, 44f, 72f, "Власник об'єкта",
                "Наведи приціл на будівлю чи ящик і натисни: панель закриється, у чаті з'явиться власник (EntityOwner /prod).",
                "admpanel.tool prod", master);

            Label(ui, right,
                "Де інше:\n\u2022 Remove-режим (видалення будівель) \u2014 перемикач на Головній.\n"
                + "\u2022 Радар, привид, політ, безсмертя та інші режими \u2014 перемикачі на Головній.\n"
                + "\u2022 ТП до шафи або ліжка гравця, інвентар, кік, бан, мут \u2014 вкладка «Гравці».\n"
                + "\u2022 Час, погода, лікування себе \u2014 вкладка «Світ».\n"
                + "\u2022 Видача кастомних предметів \u2014 вкладка «Спавн».",
                11, Font, TextAnchor.UpperLeft, ColDim, R("0 1", "1 1", 14f, -330f, -12f, -128f));
        }

        #endregion

        #region World tab

        private void BuildWorldTab(CuiElementContainer ui, string body, BasePlayer player, bool master)
        {
            const float gap = 12f;
            string time = Section(ui, body, UiBody + ".Sec.time", "ЧАС", "0 0", "0.3333 1", 0f, -gap / 2f);
            string weather = Section(ui, body, UiBody + ".Sec.weather", "ПОГОДА", "0.3333 0", "0.6667 1", gap / 2f, -gap / 2f);
            string state = Section(ui, body, UiBody + ".Sec.state", "СТАН ГРАВЦЯ (Я)", "0.6667 0", "1 1", gap / 2f, 0f);

            // ---- time
            Label(ui, time, TimeText(), 34, FontBold, TextAnchor.MiddleCenter, ColText, R("0 1", "1 1", 10f, -96f, -10f, -42f));
            Label(ui, time, "поточний ігровий час", 10, Font, TextAnchor.UpperCenter, ColDim, R("0 1", "1 1", 10f, -112f, -10f, -92f));

            string[][] presets =
            {
                new[] { "06:00", "6" }, new[] { "12:00", "12" }, new[] { "19:00", "19" }, new[] { "00:00", "0" }
            };
            string[] presetNames = { "Світанок", "Полудень", "Вечір", "Північ" };
            for (int i = 0; i < presets.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                GridBtn(ui, time, col, 2, 118f + row * 42f, 36f, presetNames[i] + " " + presets[i][0], "admpanel.world time " + presets[i][1], master, ColBtn);
            }

            string[][] steps =
            {
                new[] { "\u22126 год", "-6" }, new[] { "\u22121 год", "-1" }, new[] { "+1 год", "1" }, new[] { "+6 год", "6" }
            };
            for (int i = 0; i < steps.Length; i++)
                GridBtn(ui, time, i, 4, 206f, 32f, steps[i][0], "admpanel.world timeadd " + steps[i][1], master, ColBtn);

            SwitchRow(ui, time, UiBody + ".Row.freeze", 252f, "Час іде", "Вимкни, щоб зупинити час доби",
                master && ConVar.Env.progresstime, master, "admpanel.world freeze");

            Label(ui, time, "Тривалість доби задається в конфігу сервера (env.daylength).", 10, Font, TextAnchor.UpperLeft, ColDim,
                R("0 1", "1 1", 14f, -340f, -12f, -306f));

            // ---- weather
            Label(ui, weather, WeatherText(), 10, Font, TextAnchor.MiddleCenter, ColDim, R("0 1", "1 1", 8f, -66f, -8f, -40f));

            string[][] wx =
            {
                new[] { "Ясно", "clear" }, new[] { "Хмарно", "cloudy" },
                new[] { "Дощ", "rain" }, new[] { "Гроза", "storm" },
                new[] { "Туман", "fog" }, new[] { "Сильний вітер", "wind" },
                new[] { "Веселка", "rainbow" }, new[] { "Авто (за замовч.)", "auto" }
            };
            for (int i = 0; i < wx.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                bool auto = wx[i][1] == "auto";
                GridBtn(ui, weather, col, 2, 72f + row * 46f, 40f, wx[i][0], "admpanel.world weather " + wx[i][1], master, auto ? ColGood : ColBtn);
            }

            SwitchRow(ui, weather, UiBody + ".Row.moon", 264f, "Кривавий місяць", "Червоний місяць (видно вночі)",
                master && ConVar.Env.redMoon, master, "admpanel.world moon");

            Label(ui, weather, "Пресети виставляють значення вручну; «Авто» повертає звичайну погоду сервера.", 10, Font, TextAnchor.UpperLeft, ColDim,
                R("0 1", "1 1", 14f, -350f, -12f, -322f));

            // ---- own state
            string[][] me =
            {
                new[] { "Вилікувати", "Повне здоров'я, зупиняє кровотечу і повалення", "heal" },
                new[] { "Нагодувати і напоїти", "Калорії та вода на максимум", "feed" },
                new[] { "Зняти радіацію та отруту", "Радіація, отруєння — в нуль", "rad" },
                new[] { "Нормальна температура", "Тепло/холод, вологість, комфорт — в норму", "temp" },
                new[] { "Повне відновлення", "Усе вище одним кліком", "all" }
            };
            for (int i = 0; i < me.Length; i++)
                ToolCard(ui, state, 44f + i * 62f, 56f, me[i][0], me[i][1], "admpanel.world me " + me[i][2], master);

            Label(ui, state, "Стан інших гравців \u2014 вкладка «Гравці».", 10, Font, TextAnchor.UpperLeft, ColDim,
                R("0 1", "1 1", 14f, -384f, -12f, -360f));
        }

        /// <summary>Button in a cols-wide grid inside a section; top is the offset from the parent's top.</summary>
        private void GridBtn(CuiElementContainer ui, string parent, int col, int cols, float top, float height, string title,
            string command, bool enabled, string color)
        {
            float a = col / (float)cols;
            float b = (col + 1) / (float)cols;
            float l = col == 0 ? 10f : 3f;
            float r = col == cols - 1 ? -10f : -3f;
            string btn = Button(ui, parent, null, enabled ? color : ColRowOff, enabled ? command : "admpanel.noop",
                R(Y(a) + " 1", Y(b) + " 1", l, -(top + height), r, -top));
            Label(ui, btn, title, 12, FontBold, TextAnchor.MiddleCenter, enabled ? ColText : ColDim, Full());
        }

        #endregion

        #region Spawn tab

        // The Spawn tab is split into independent layers so a click redraws only what really changed:
        //   Cats (left list)  - category change
        //   Qty (chips)       - quantity change
        //   Pg (count+pager)  - page / category / search change
        //   Grid (cards)      - page / category / search change
        // The search box lives in the static top bar and is never redrawn by those actions.

        private const float SpGridTop = 52f;

        private void BuildSpawnTab(CuiElementContainer ui, string body, UiState st, bool master)
        {
            BuildVanilla();
            List<SpawnEntry> list = GetSpawnList(st);
            int pages = SpawnPages(st, list);

            BuildSpCats(ui, body, st);

            string top = Panel(ui, body, UiSpTop, ColSection, R("0 1", "1 1", 170f, -44f, 0f, 0f));
            Label(ui, top, "К-сть", 11, FontBold, TextAnchor.MiddleLeft, ColDim, R("0 0", "0 1", 12f, 0f, 60f, 0f));
            BuildSpQty(ui, st);
            Input(ui, top, st.SpawnSearch, 12, "admpanel.spsearch", 32, R("0 0.5", "0 0.5", 292f, -14f, 520f, 14f),
                "Пошук (укр./англ.) + Enter");
            BuildSpPg(ui, st, list, pages);

            BuildSpGrid(ui, body, st, list, master);
        }

        private int SpawnPages(UiState st, List<SpawnEntry> list)
        {
            int perPage = SpawnCols * SpawnRows;
            int pages = Mathf.Max(1, (list.Count + perPage - 1) / perPage);
            st.SpawnPage = Mathf.Clamp(st.SpawnPage, 0, pages - 1);
            return pages;
        }

        private const float CatRowH = 32f;

        private static string CatName(UiState st, string key, int gen)
        {
            return UiSpCats + ".c." + key + "~" + gen;
        }

        private static int CatGenOf(UiState st, string key)
        {
            int g;
            return st.CatGen.TryGetValue(key, out g) ? g : 0;
        }

        private void AddCatButton(CuiElementContainer ui, UiState st, string key, int index, bool searching, string name)
        {
            bool on = !searching && st.SpawnCat == key;
            int count = key == "custom" ? _catalog.Count : (_byCat.ContainsKey(key) ? _byCat[key].Count : 0);
            string btn = Button(ui, UiSpCats + ".Scroll", name, on ? ColRowSel : ColRow, "admpanel.spcat " + key,
                R("0 1", "1 1", 6f, -(8f + index * CatRowH + 29f), -12f, -(8f + index * CatRowH)));
            if (on)
                Panel(ui, btn, null, ColAccent, R("0 0", "0 1", 0f, 0f, 3f, 0f));
            Label(ui, btn, SpawnCats[index][1], 11, FontBold, TextAnchor.MiddleLeft, key == "custom" ? ColAccent : ColText, R("0 0", "1 1", 10f, 0f, -34f, 0f));
            Label(ui, btn, count.ToString(), 9, Font, TextAnchor.MiddleRight, ColDim, R("0 0", "1 1", 0f, 0f, -6f, 0f));
        }

        /// <summary>Category list inside a scroll view (too many categories for the card height).</summary>
        private void BuildSpCats(CuiElementContainer ui, string body, UiState st)
        {
            bool searching = !string.IsNullOrWhiteSpace(st.SpawnSearch);
            st.CatGen.Clear();
            Panel(ui, body, UiSpCats, ColSection, R("0 0", "0 1", 0f, 0f, 160f, 0f));

            float contentH = 16f + SpawnCats.Length * CatRowH;
            ui.Add(new CuiElement
            {
                Parent = UiSpCats,
                Name = UiSpCats + ".Scroll",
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
                            OffsetMin = "0 " + (-contentH).ToString(System.Globalization.CultureInfo.InvariantCulture),
                            OffsetMax = "0 0"
                        },
                        VerticalScrollbar = new CuiScrollbar
                        {
                            Size = 5f,
                            AutoHide = true,
                            HandleColor = "0.6 0.58 0.55 0.6",
                            HighlightColor = "0.75 0.73 0.7 0.8",
                            PressedColor = "0.85 0.83 0.8 0.9",
                            TrackColor = "0 0 0 0.15"
                        }
                    },
                    Full()
                }
            });

            for (int i = 0; i < SpawnCats.Length; i++)
                AddCatButton(ui, st, SpawnCats[i][0], i, searching, CatName(st, SpawnCats[i][0], 0));
        }

        /// <summary>Moves the highlight between two category buttons without redrawing the list (keeps the scroll position).</summary>
        private void UpdateCatHighlight(BasePlayer p, UiState st, string oldKey, string newKey)
        {
            if (!IsOpen(p) || st.Tab != "spawn")
                return;

            var ui = new CuiElementContainer();
            var olds = new List<string>();
            string[] keys = oldKey == newKey ? new[] { newKey } : new[] { oldKey, newKey };
            for (int k = 0; k < keys.Length; k++)
            {
                int idx = -1;
                for (int i = 0; i < SpawnCats.Length; i++)
                    if (SpawnCats[i][0] == keys[k])
                        idx = i;
                if (idx < 0)
                    continue;

                int gen = CatGenOf(st, keys[k]);
                olds.Add(Real(st, CatName(st, keys[k], gen)));
                st.CatGen[keys[k]] = gen + 1;
                AddCatButton(ui, st, keys[k], idx, false, CatName(st, keys[k], gen + 1));
            }

            for (int i = 0; i < ui.Count; i++)
            {
                CuiElement e = ui[i];
                e.Name = Real(st, e.Name);
                e.Parent = Real(st, e.Parent);
            }

            CuiHelper.AddUi(p, ui);
            for (int i = 0; i < olds.Count; i++)
                CuiHelper.DestroyUi(p, olds[i]);
        }

        private void BuildSpQty(CuiElementContainer ui, UiState st)
        {
            string box = Panel(ui, UiSpTop, UiSpQty, "0 0 0 0", R("0 0", "0 1", 60f, 0f, 290f, 0f));
            for (int i = 0; i < QtyOptions.Length; i++)
            {
                int q = QtyOptions[i];
                float left = i * 56f;
                bool on = st.Qty == q;
                string chip = Button(ui, box, null, on ? ColGood : ColBtn, "admpanel.qty " + q,
                    R("0 0.5", "0 0.5", left, -14f, left + 52f, 14f));
                Label(ui, chip, "\u00d7" + q, 12, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            }
        }

        /// <summary>Counter, clear-search button and the pager (first / prev / n of m / next / last).</summary>
        private void BuildSpPg(CuiElementContainer ui, UiState st, List<SpawnEntry> list, int pages)
        {
            bool searching = !string.IsNullOrWhiteSpace(st.SpawnSearch);
            string box = Panel(ui, UiSpTop, UiSpPg, "0 0 0 0", R("0 0", "1 1", 524f, 0f, 0f, 0f));

            if (searching)
            {
                string clr = Button(ui, box, null, ColBtn, "admpanel.spsearch \"\"", R("0 0.5", "0 0.5", 0f, -12f, 24f, 12f));
                Label(ui, clr, "\u2715", 11, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            }

            Label(ui, box, (searching ? "Знайдено: " : "Предметів: ") + list.Count, 10, Font, TextAnchor.MiddleLeft, ColDim,
                R("0 0", "0 1", 32f, 0f, 150f, 0f));

            if (pages <= 1)
                return;

            string[] cmds = { "first", "-1", null, "1", "last" };
            string[] caps = { "\u00ab", "\u2039", null, "\u203a", "\u00bb" };
            bool[] enabled = { st.SpawnPage > 0, st.SpawnPage > 0, true, st.SpawnPage < pages - 1, st.SpawnPage < pages - 1 };
            float[] xs = { -188f, -158f, 0f, -62f, -32f };
            // right-anchored: x offsets are measured from the right edge of the box
            for (int i = 0; i < 5; i++)
            {
                if (cmds[i] == null)
                {
                    Label(ui, box, (st.SpawnPage + 1) + " / " + pages, 12, FontBold, TextAnchor.MiddleCenter, ColText,
                        R("1 0", "1 1", -128f, 0f, -66f, 0f));
                    continue;
                }

                CuiRectTransformComponent rt = R("1 0.5", "1 0.5", xs[i], -13f, xs[i] + 26f, 13f);
                string b = enabled[i]
                    ? Button(ui, box, null, ColBtn, "admpanel.sppage " + cmds[i], rt)
                    : Panel(ui, box, null, ColRowOff, rt);
                Label(ui, b, caps[i], 16, FontBold, TextAnchor.MiddleCenter, enabled[i] ? ColText : "0.35 0.35 0.35 1", Full());
            }
        }

        private void BuildSpGrid(CuiElementContainer ui, string body, UiState st, List<SpawnEntry> list, bool master)
        {
            string right = Panel(ui, body, UiSpGrid, "0 0 0 0", R("0 0", "1 1", 170f, 0f, 0f, -SpGridTop));
            bool searching = !string.IsNullOrWhiteSpace(st.SpawnSearch);

            if (list.Count == 0)
            {
                string empty = searching ? "Нічого не знайдено"
                    : st.SpawnCat == "custom" ? "Каталог наших предметів порожній (плагіни з API_AdminSpawn не завантажені)"
                    : "Порожньо";
                Label(ui, right, empty, 13, Font, TextAnchor.MiddleCenter, ColDim, Full());
                return;
            }

            const float cellW = 116f;
            const float cellH = 134f;
            const float gap = 8f;
            int perPage = SpawnCols * SpawnRows;
            int from = st.SpawnPage * perPage;
            int to = Mathf.Min(list.Count, from + perPage);

            for (int i = from; i < to; i++)
            {
                int local = i - from;
                float x = (local % SpawnCols) * (cellW + gap);
                float yTop = -((local / SpawnCols) * (cellH + gap));

                SpawnEntry e = list[i];
                string cell = Button(ui, right, null, master ? ColRow : ColRowOff, "admpanel.spawn " + e.Id,
                    R("0 1", "0 1", x, yTop - cellH, x + cellW, yTop));
                if (e.Custom)
                    Outline(ui, cell, "0.55 0.40 0.12 1", 1f);

                string frame = Panel(ui, cell, null, "0.08 0.08 0.08 1", R("0.5 1", "0.5 1", -36f, -84f, 36f, -12f));
                if (e.ItemId != 0)
                {
                    ui.Add(new CuiElement
                    {
                        Parent = frame,
                        Name = CuiHelper.GetGuid(),
                        Components =
                        {
                            new CuiImageComponent { ItemId = e.ItemId, SkinId = e.Skin, Color = master ? "1 1 1 1" : "1 1 1 0.4" },
                            R("0 0", "1 1", 4f, 4f, -4f, -4f)
                        }
                    });
                }

                Label(ui, cell, e.Title, 10, FontBold, TextAnchor.UpperCenter, master ? ColText : ColDim,
                    R("0 0", "1 0", 4f, 28f, -4f, 48f));
                Label(ui, cell, string.IsNullOrEmpty(e.Prefab) ? "ВИДАТИ" : "ЗАСПАВНИТИ", 9, FontBold, TextAnchor.MiddleCenter, master ? "0.55 0.85 0.6 1" : ColDim,
                    R("0 0", "1 0", 4f, 6f, -4f, 24f));
            }
        }

        /// <summary>Redraw only the named layers of the Spawn tab.</summary>
        private void RefreshSpawn(BasePlayer p, bool cats, bool qty, bool pager, bool grid)
        {
            if (!IsOpen(p))
                return;
            UiState st = GetUi(p);
            if (st.Tab != "spawn")
                return;

            bool master = MasterOn(p);
            List<SpawnEntry> list = GetSpawnList(st);
            int pages = SpawnPages(st, list);

            var ui = new CuiElementContainer();
            var layers = new List<string>();
            if (cats) { BuildSpCats(ui, UiBody, st); layers.Add(UiSpCats); }
            if (qty) { BuildSpQty(ui, st); layers.Add(UiSpQty); }
            if (pager) { BuildSpPg(ui, st, list, pages); layers.Add(UiSpPg); }
            if (grid) { BuildSpGrid(ui, UiBody, st, list, master); layers.Add(UiSpGrid); }
            BuildFooter(ui, st, master);
            layers.Add(UiFooter);
            Commit(p, st, ui, layers.ToArray());
        }

        private void CmdSpawnPage(ConsoleSystem.Arg arg)
        {
            BasePlayer player = UiPlayer(arg);
            if (player == null)
                return;

            UiState st = GetUi(player);
            List<SpawnEntry> list = GetSpawnList(st);
            int pages = SpawnPages(st, list);
            string a = arg.GetString(0, "1");
            if (a == "first") st.SpawnPage = 0;
            else if (a == "last") st.SpawnPage = pages - 1;
            else st.SpawnPage += arg.GetInt(0, 1);
            st.SpawnPage = Mathf.Clamp(st.SpawnPage, 0, pages - 1);
            RefreshSpawn(player, false, false, true, true);
        }

        #endregion

        #region Inventory manager

        private void CmdInv(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null)
                return;
            UiState st = GetUi(admin);
            st.InvMode = arg.GetString(0, "close") == "open";
            st.InvSel = 0;
            st.Confirm = null;
            RefreshPlayers(admin, false, true);
        }

        private void CmdInvSel(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null)
                return;
            ulong uid;
            ulong.TryParse(arg.GetString(0, "0"), out uid);
            UiState st = GetUi(admin);
            st.InvSel = st.InvSel == uid ? 0UL : uid;
            st.Confirm = null;
            RefreshPlayers(admin, false, true);
        }

        private static Item FindInvItem(BasePlayer t, ulong uid)
        {
            if (t == null || t.inventory == null || uid == 0UL)
                return null;
            ItemContainer[] boxes = { t.inventory.containerMain, t.inventory.containerBelt, t.inventory.containerWear };
            for (int c = 0; c < boxes.Length; c++)
            {
                if (boxes[c] == null || boxes[c].itemList == null)
                    continue;
                for (int i = 0; i < boxes[c].itemList.Count; i++)
                {
                    Item it = boxes[c].itemList[i];
                    if (it != null && it.uid.Value == uid)
                        return it;
                }
            }
            return null;
        }

        private void CmdInvAct(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null || !RequireMaster(admin))
                return;

            UiState st = GetUi(admin);
            string action = arg.GetString(0, string.Empty).ToLowerInvariant();
            BasePlayer t = FindTarget(st.Selected);
            Item item = FindInvItem(t, st.InvSel);
            if (t == null || item == null)
            {
                st.InvSel = 0;
                Notify(admin, "Предмет або гравець більше не доступні");
                RefreshPlayers(admin, false, true);
                return;
            }

            string title = ItemName(item.info) + " x" + item.amount;
            string who = t.displayName;
            string msg = null;

            try
            {
                switch (action)
                {
                    case "take":
                        if (t == admin) { msg = "Це твій власний інвентар"; break; }
                        item.RemoveFromContainer();
                        admin.GiveItem(item); // drops at the admin's feet by itself when the inventory is full
                        st.InvSel = 0;
                        msg = "Забрано собі: " + title + " (" + who + ")";
                        break;

                    case "drop":
                        {
                            Vector3 fwd = t.transform.forward;
                            item.RemoveFromContainer();
                            item.Drop(t.transform.position + Vector3.up * 1.2f + fwd, fwd * 2f + Vector3.up);
                            st.InvSel = 0;
                            msg = "Викинуто на землю: " + title + " (" + who + ")";
                            break;
                        }

                    case "del":
                        {
                            string key = "invdel:" + st.InvSel;
                            if (st.Confirm != key || Time.realtimeSinceStartup > st.ConfirmUntil)
                            {
                                st.Confirm = key;
                                st.ConfirmUntil = Time.realtimeSinceStartup + 5f;
                                RefreshPlayers(admin, false, true);
                                return;
                            }
                            st.Confirm = null;
                            item.RemoveFromContainer();
                            item.Remove();
                            st.InvSel = 0;
                            msg = "Видалено: " + title + " (" + who + ")";
                            break;
                        }
                }
            }
            catch (Exception e)
            {
                PrintWarning("Inventory action '" + action + "' failed: " + e.Message);
                msg = "Помилка: " + e.Message;
            }

            if (msg != null)
                Notify(admin, msg);
            RefreshPlayers(admin, false, true);
        }

        /// <summary>Fun feature: throws every item of the selected player's inventory (main, belt, wear) on the ground.</summary>
        private void CmdDropAll(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null || !RequireMaster(admin))
                return;

            UiState st = GetUi(admin);
            BasePlayer t = FindTarget(st.Selected);
            if (t == null || t.inventory == null)
            {
                Notify(admin, "Гравець не в мережі");
                return;
            }

            string key = "dropall:" + st.Selected;
            if (st.Confirm != key || Time.realtimeSinceStartup > st.ConfirmUntil)
            {
                st.Confirm = key;
                st.ConfirmUntil = Time.realtimeSinceStartup + 5f;
                RefreshPlayers(admin, false, true);
                return;
            }
            st.Confirm = null;

            int count = 0;
            try
            {
                var items = new List<Item>();
                ItemContainer[] boxes = { t.inventory.containerMain, t.inventory.containerBelt, t.inventory.containerWear };
                for (int i = 0; i < boxes.Length; i++)
                    if (boxes[i] != null)
                        items.AddRange(boxes[i].itemList);

                Vector3 fwd = t.transform.forward;
                Vector3 origin = t.transform.position + Vector3.up * 1.2f + fwd;
                for (int i = 0; i < items.Count; i++)
                {
                    Item it = items[i];
                    it.RemoveFromContainer();
                    it.Drop(origin, fwd * 2f + Vector3.up * 1.5f + UnityEngine.Random.insideUnitSphere * 1.2f);
                    count++;
                }
            }
            catch (Exception e)
            {
                PrintWarning("Drop-all failed: " + e.Message);
            }

            st.InvSel = 0;
            Notify(admin, "Викинуто на землю предметів: " + count + " (" + t.displayName + ")");
            RefreshPlayers(admin, false, true);
        }

        private void CmdGiveQuery(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null)
                return;
            UiState st = GetUi(admin);
            st.GiveQuery = ArgText(arg);
            RefreshPlayers(admin, false, true);
        }

        private void CmdGivePick(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null)
                return;
            UiState st = GetUi(admin);
            string sn = arg.GetString(0, string.Empty);
            st.GiveItem = ItemManager.FindItemDefinition(sn) != null ? sn : null;
            RefreshPlayers(admin, false, true);
        }

        private void CmdGiveQty(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null)
                return;
            GetUi(admin).GiveQty = Mathf.Clamp(arg.GetInt(0, 1), 1, 10000);
            RefreshPlayers(admin, false, true);
        }

        private void CmdGive(ConsoleSystem.Arg arg)
        {
            BasePlayer admin = UiPlayer(arg);
            if (admin == null || !RequireMaster(admin))
                return;

            UiState st = GetUi(admin);
            BasePlayer t = FindTarget(st.Selected);
            ItemDefinition def = string.IsNullOrEmpty(st.GiveItem) ? null : ItemManager.FindItemDefinition(st.GiveItem);
            if (t == null || def == null)
            {
                Notify(admin, "Обери гравця і предмет для видачі");
                return;
            }

            int left = st.GiveQty;
            int stack = Mathf.Max(1, def.stackable);
            int given = 0;
            try
            {
                while (left > 0)
                {
                    int n = Mathf.Min(left, stack);
                    Item item = ItemManager.Create(def, n, 0UL);
                    if (item == null)
                        break;
                    t.GiveItem(item);
                    given += n;
                    left -= n;
                }
                Notify(admin, "Видано " + t.displayName + ": " + ItemName(def) + " x" + given);
            }
            catch (Exception e)
            {
                PrintWarning("Give failed: " + e.Message);
                Notify(admin, "Помилка видачі: " + e.Message);
            }

            RefreshPlayers(admin, false, true);
        }

        private static List<ItemDefinition> FindDefs(string query, int max)
        {
            var res = new List<ItemDefinition>();
            if (string.IsNullOrWhiteSpace(query))
                return res;
            string q = query.Trim();
            LoadUk();

            ItemDefinition exact = ItemManager.FindItemDefinition(q.ToLowerInvariant());
            if (exact != null)
                res.Add(exact);

            // pass 0: name starts with the query, pass 1: name contains it (Ukrainian, English or shortname)
            for (int pass = 0; pass < 2 && res.Count < max; pass++)
            {
                foreach (ItemDefinition d in ItemManager.itemList)
                {
                    if (res.Count >= max)
                        break;
                    if (d == null || res.Contains(d))
                        continue;

                    string[] names = { ItemName(d), EnName(d), d.shortname };
                    bool hit = false;
                    for (int i = 0; i < names.Length && !hit; i++)
                    {
                        int at = (names[i] ?? string.Empty).IndexOf(q, StringComparison.OrdinalIgnoreCase);
                        hit = pass == 0 ? at == 0 : at > 0;
                    }
                    if (hit)
                        res.Add(d);
                }
            }
            return res;
        }

        private void InvCell(CuiElementContainer ui, string parent, Item item, ulong sel, float x, float y, float size)
        {
            if (item == null)
            {
                Panel(ui, parent, null, ColRowOff, Abs(x, y, size, size));
                return;
            }

            bool on = item.uid.Value == sel;
            string cell = Button(ui, parent, null, on ? ColRowSel : ColRow, "admpanel.invsel " + item.uid.Value, Abs(x, y, size, size));
            ui.Add(new CuiElement
            {
                Parent = cell,
                Name = CuiHelper.GetGuid(),
                Components =
                {
                    new CuiImageComponent { ItemId = IconId(item.info), SkinId = item.skin, Color = "1 1 1 1" },
                    R("0 0", "1 1", 4f, 4f, -4f, -4f)
                }
            });
            if (item.amount > 1)
                Label(ui, cell, "x" + item.amount, 9, FontBold, TextAnchor.LowerRight, ColText, R("0 0", "1 1", 0f, 1f, -3f, 0f));
            if (on)
                Outline(ui, cell, ColAccent, 2f);
        }

        private void InvGrid(CuiElementContainer ui, string parent, ItemContainer box, ulong sel, float left, float top, int cols, int slots)
        {
            const float size = 46f;
            const float pitch = 50f;
            for (int s = 0; s < slots; s++)
            {
                Item it = box != null ? box.GetSlot(s) : null;
                InvCell(ui, parent, it, sel, left + (s % cols) * pitch, top + (s / cols) * pitch, size);
            }
        }

        /// <summary>Left part: the player's containers. Right part: selected item actions and item giving.</summary>
        private void BuildPlInventory(CuiElementContainer ui, string det, BasePlayer admin, BasePlayer t, UiState st, bool master)
        {
            PlayerInventory inv = t.inventory;
            const float rx = 390f;
            const float rw = PlDetailW - rx - 14f;

            // ---------- left: inventory
            Label(ui, det, "ІНВЕНТАР", 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(14f, 62f, 120f, 16f));
            InvGrid(ui, det, inv.containerMain, st.InvSel, 14f, 80f, 6, 24);

            Label(ui, det, "ПОЯС", 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(14f, 286f, 120f, 16f));
            InvGrid(ui, det, inv.containerBelt, st.InvSel, 14f, 304f, 6, 6);

            Label(ui, det, "ОДЯГ", 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(14f, 358f, 120f, 16f));
            // 6 wear slots in a strip + the remaining 2 below it, with the fun «drop everything» button next to them
            InvGrid(ui, det, inv.containerWear, st.InvSel, 14f, 376f, 6, 8);
            bool dropConfirm = st.Confirm == "dropall:" + st.Selected && Time.realtimeSinceStartup <= st.ConfirmUntil;
            string dropAll = master
                ? Button(ui, det, null, dropConfirm ? ColDangerHot : ColDanger, "admpanel.dropall", Abs(114f, 426f, 196f, 46f))
                : Panel(ui, det, null, ColRowOff, Abs(114f, 426f, 196f, 46f));
            Label(ui, dropAll, dropConfirm ? "Підтвердити?" : "Викинути все", 12, FontBold, TextAnchor.MiddleCenter, master ? ColText : "0.40 0.40 0.40 1", Full());

            // back / refresh: one row above the give panel
            float navW = (rw - 6f) / 2f;
            string back = Button(ui, det, null, ColBtn, "admpanel.invmode close", Abs(rx, 62f, navW, 28f));
            Label(ui, back, "\u2039  Назад", 12, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            string refresh = Button(ui, det, null, ColBtn, "admpanel.invmode open", Abs(rx + navW + 6f, 62f, navW, 28f));
            Label(ui, refresh, "Оновити", 12, FontBold, TextAnchor.MiddleCenter, ColText, Full());

            // ---------- right, top: give item (icons like the inventory grid)
            Label(ui, det, "ВИДАТИ ПРЕДМЕТ ГРАВЦЮ", 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(rx, 98f, 260f, 16f));
            Input(ui, det, st.GiveQuery, 12, "admpanel.giveq", 40, Abs(rx, 116f, rw, 26f),
                "Назва (укр./англ.) або shortname + Enter");
            if (!string.IsNullOrEmpty(st.GiveQuery))
            {
                string gclr = Button(ui, det, null, ColBtn, "admpanel.giveq \"\"", Abs(rx + rw - 24f, 118f, 22f, 22f));
                Label(ui, gclr, "\u2715", 11, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            }

            const int giveCols = 7;
            List<ItemDefinition> found = FindDefs(st.GiveQuery, giveCols * 2);
            if (found.Count == 0)
            {
                Label(ui, det, string.IsNullOrEmpty(st.GiveQuery) ? "Введи назву та натисни Enter — зʼявляться іконки предметів" : "Нічого не знайдено",
                    10, Font, TextAnchor.MiddleCenter, ColDim, Abs(rx, 148f, rw, 96f));
            }
            for (int i = 0; i < found.Count; i++)
                GiveCell(ui, det, found[i], st.GiveItem == found[i].shortname, rx + (i % giveCols) * 50f, 148f + (i / giveCols) * 50f, 46f);

            ItemDefinition chosen = string.IsNullOrEmpty(st.GiveItem) ? null : ItemManager.FindItemDefinition(st.GiveItem);
            Label(ui, det, chosen != null ? "Обрано: " + ItemName(chosen) + " (" + chosen.shortname + ")" : "Предмет не обрано", 10, FontBold,
                TextAnchor.MiddleLeft, chosen != null ? ColText : ColDim, Abs(rx, 250f, rw, 16f));

            float qw = (rw - 18f) / 4f;
            for (int i = 0; i < QtyOptions.Length; i++)
            {
                bool on = st.GiveQty == QtyOptions[i];
                string q = Button(ui, det, null, on ? ColAccent : ColBtn, "admpanel.giveqty " + QtyOptions[i],
                    Abs(rx + i * (qw + 6f), 270f, qw, 24f));
                Label(ui, q, "\u00d7" + QtyOptions[i], 11, FontBold, TextAnchor.MiddleCenter, on ? "0.1 0.1 0.1 1" : ColText, Full());
            }

            bool canGive = master && chosen != null;
            string give = canGive
                ? Button(ui, det, null, ColGood, "admpanel.dogive", Abs(rx, 300f, rw, 36f))
                : Panel(ui, det, null, ColRowOff, Abs(rx, 300f, rw, 36f));
            Label(ui, give, canGive ? "ВИДАТИ \u00d7" + st.GiveQty + " гравцю" : "ВИДАТИ (спочатку обери предмет)", 12, FontBold, TextAnchor.MiddleCenter, canGive ? ColText : "0.40 0.40 0.40 1", Full());

            // ---------- right, bottom: selected inventory item
            Label(ui, det, "ВИБРАНИЙ ПРЕДМЕТ", 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(rx, 344f, 220f, 16f));
            Item sel = FindInvItem(t, st.InvSel);
            string selBox = Panel(ui, det, null, ColRow, Abs(rx, 362f, rw, 112f));
            if (sel == null)
            {
                Label(ui, selBox, "Клікни предмет у сітці інвентаря, щоб керувати його", 11, Font, TextAnchor.MiddleCenter, ColDim, Full());
            }
            else
            {
                string frame = Panel(ui, selBox, null, "0.08 0.08 0.08 1", R("0 1", "0 1", 6f, -46f, 46f, -6f));
                ui.Add(new CuiElement
                {
                    Parent = frame,
                    Name = CuiHelper.GetGuid(),
                    Components =
                    {
                        new CuiImageComponent { ItemId = IconId(sel.info), SkinId = sel.skin, Color = "1 1 1 1" },
                        R("0 0", "1 1", 3f, 3f, -3f, -3f)
                    }
                });
                Label(ui, selBox, ItemName(sel.info), 12, FontBold, TextAnchor.MiddleLeft, ColText, R("0 1", "1 1", 54f, -28f, -6f, -8f));
                Label(ui, selBox, "Кількість: " + sel.amount, 10, Font, TextAnchor.MiddleLeft, ColDim, R("0 1", "1 1", 54f, -44f, -6f, -28f));

                float half = (rw - 18f) / 2f;
                bool delConfirm = st.Confirm == "invdel:" + st.InvSel && Time.realtimeSinceStartup <= st.ConfirmUntil;
                InvBtn(ui, selBox, 6f, 40f, half, "Викинути", "drop", master, ColBtn);
                InvBtn(ui, selBox, 12f + half, 40f, half, delConfirm ? "Підтвердити?" : "Видалити", "del", master, delConfirm ? ColDangerHot : ColDanger);
                InvBtn(ui, selBox, 6f, 6f, rw - 12f, t != admin ? "Забрати собі" : "Забрати собі (це твій інвентар)", "take", master && t != admin, ColGood);
            }
        }

        private void GiveCell(CuiElementContainer ui, string parent, ItemDefinition d, bool picked, float x, float y, float size)
        {
            string cell = Button(ui, parent, null, picked ? ColRowSel : ColRow, "admpanel.givepick " + d.shortname, Abs(x, y, size, size));
            ui.Add(new CuiElement
            {
                Parent = cell,
                Name = CuiHelper.GetGuid(),
                Components =
                {
                    new CuiImageComponent { ItemId = IconId(d), Color = "1 1 1 1" },
                    R("0 0", "1 1", 4f, 4f, -4f, -4f)
                }
            });
            if (picked)
                Outline(ui, cell, ColAccent, 2f);
        }

        private void InvBtn(CuiElementContainer ui, string parent, float x, float y, float w, string title, string action, bool enabled, string color)
        {
            CuiRectTransformComponent rt = R("0 0", "0 0", x, y, x + w, y + 28f);
            string btn = enabled
                ? Button(ui, parent, null, color, "admpanel.invact " + action, rt)
                : Panel(ui, parent, null, ColRowOff, rt);
            Label(ui, btn, title, 11, FontBold, TextAnchor.MiddleCenter, enabled ? ColText : "0.40 0.40 0.40 1", Full());
        }

        #endregion

        #region Players tab

        private void BuildPlayersTab(CuiElementContainer ui, string body, BasePlayer admin, UiState st, bool master)
        {
            // default selection = first player of the current list
            List<PlRow> list = CollectPlayers(st.Filter, st.Search);
            if (st.Selected == 0 && list.Count > 0)
                st.Selected = list[0].Id;

            BuildPlList(ui, admin, st);
            BuildPlDetail(ui, admin, st, master);
        }

        private void BuildPlList(CuiElementContainer ui, BasePlayer admin, UiState st)
        {
            string panel = Panel(ui, UiBody, UiPlList, ColSection, R("0 0", "0 1", 0f, 0f, PlListW, 0f));

            // filter chips
            string[][] filters =
            {
                new[] { "online", "Онлайн" }, new[] { "sleep", "Сплячі" }, new[] { "bans", "Бани" }
            };
            for (int i = 0; i < filters.Length; i++)
            {
                bool on = st.Filter == filters[i][0];
                float l = 8f + i * 90f;
                string chip = Button(ui, panel, null, on ? ColGood : ColBtn, "admpanel.filter " + filters[i][0],
                    R("0 1", "0 1", l, -34f, l + 86f, -6f));
                Label(ui, chip, filters[i][1] + " (" + CountFilter(filters[i][0]) + ")", 11, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            }

            // search + refresh
            Input(ui, panel, st.Search, 12, "admpanel.search", 32, R("0 1", "0 1", 8f, -70f, 204f, -42f),
                "Нік або SteamID + Enter");
            if (!string.IsNullOrEmpty(st.Search))
            {
                string clr = Button(ui, panel, null, ColBtn, "admpanel.search \"\"", R("0 1", "0 1", 180f, -68f, 202f, -44f));
                Label(ui, clr, "\u2715", 11, FontBold, TextAnchor.MiddleCenter, ColText, Full());
            }
            string refresh = Button(ui, panel, null, ColBtn, "admpanel.page players 0", R("0 1", "0 1", 208f, -70f, 272f, -42f));
            Label(ui, refresh, "Оновити", 11, FontBold, TextAnchor.MiddleCenter, ColText, Full());

            List<PlRow> list = CollectPlayers(st.Filter, st.Search);
            int pages = Mathf.Max(1, (list.Count + PlayersPerPage - 1) / PlayersPerPage);
            st.PlayerPage = Mathf.Clamp(st.PlayerPage, 0, pages - 1);

            int from = st.PlayerPage * PlayersPerPage;
            int to = Mathf.Min(list.Count, from + PlayersPerPage);

            if (list.Count == 0)
            {
                string empty = st.Filter == "bans" ? "Забанених немає" : st.Filter == "sleep" ? "Сплячих немає" : "Нікого не знайдено";
                Label(ui, panel, empty, 12, Font, TextAnchor.MiddleCenter, ColDim, R("0 1", "1 1", 0f, -200f, 0f, -120f));
            }

            for (int i = from; i < to; i++)
            {
                PlRow r = list[i];
                float top = 80f + (i - from) * 40f;
                bool sel = r.Id == st.Selected;
                string row = Button(ui, panel, null, sel ? ColRowSel : ColRow, "admpanel.pick " + r.Id,
                    R("0 1", "1 1", 8f, -(top + 36f), -8f, -top));
                if (sel)
                    Panel(ui, row, null, ColAccent, R("0 0", "0 1", 0f, 0f, 3f, 0f));

                bool self = r.Id == (ulong)admin.userID;
                Label(ui, row, (r.Name ?? "?") + (self ? "  (ти)" : string.Empty), 12, FontBold, TextAnchor.UpperLeft, ColText,
                    R("0 0", "1 1", 12f, 0f, -80f, -3f));
                Label(ui, row, r.Id.ToString(), 9, Font, TextAnchor.LowerLeft, ColDim, R("0 0", "1 1", 12f, 3f, -80f, 0f));

                string tag = r.Banned ? "БАН" : r.Online ? "ОНЛАЙН" : "СПИТЬ";
                string tagCol = r.Banned ? ColDangerHot : r.Online ? ColSwOn : "0.35 0.35 0.45 1";
                string chipTag = Panel(ui, row, null, tagCol, R("1 0.5", "1 0.5", -70f, -9f, -6f, 9f));
                Label(ui, chipTag, tag, 8, FontBold, TextAnchor.MiddleCenter, "1 1 1 0.95", Full());
            }

            if (pages > 1)
            {
                string pager = Panel(ui, panel, null, "0 0 0 0", R("0 0", "1 0", 0f, 4f, 0f, 38f));
                PagerAt(ui, pager, "players", st.PlayerPage, pages);
            }
        }

        private void BuildPlDetail(CuiElementContainer ui, BasePlayer admin, UiState st, bool master)
        {
            string det = Panel(ui, UiBody, UiPlDetail, ColSection, R("0 0", "1 1", PlListW + 12f, 0f, 0f, 0f));
            ulong id = st.Selected;
            if (id == 0)
            {
                Label(ui, det, "Оберіть гравця у списку ліворуч", 14, Font, TextAnchor.MiddleCenter, ColDim, Full());
                return;
            }

            BasePlayer t = FindTarget(id);
            bool banned = ServerUsers.Is(id, ServerUsers.UserGroup.Banned);
            bool online = t != null && t.IsConnected;
            bool self = id == (ulong)admin.userID;
            ServerUsers.User su = ServerUsers.Get(id);
            string name = t != null ? t.displayName : (su != null && !string.IsNullOrEmpty(su.username) ? su.username : id.ToString());

            // ---- header
            Label(ui, det, name, 18, FontBold, TextAnchor.MiddleLeft, ColText, Abs(14f, 8f, 360f, 26f));
            Label(ui, det, "SteamID " + id, 10, Font, TextAnchor.MiddleLeft, ColDim, Abs(14f, 34f, 360f, 16f));

            float cx = PlDetailW - 14f;
            if (banned) { cx -= 90f; Chip(ui, det, "ЗАБАНЕНИЙ", ColDangerHot, cx, 90f); cx -= 6f; }
            if (t != null && t.HasPlayerFlag(BasePlayer.PlayerFlags.ChatMute)) { cx -= 56f; Chip(ui, det, "МУТ", "0.55 0.40 0.10 1", cx, 56f); cx -= 6f; }
            if (t != null && t.IsDead()) { cx -= 70f; Chip(ui, det, "МЕРТВИЙ", "0.40 0.20 0.20 1", cx, 70f); cx -= 6f; }
            if (t != null) { cx -= online ? 70f : 70f; Chip(ui, det, online ? "ОНЛАЙН" : "СПИТЬ", online ? ColSwOn : "0.35 0.35 0.45 1", cx, 70f); }

            if (t == null && !banned)
            {
                Label(ui, det, "Гравця не знайдено (вийшов або дані застаріли). Натисни «Оновити».", 12, Font, TextAnchor.MiddleCenter, ColDim,
                    R("0 0", "1 1", 20f, 0f, -20f, 0f));
                return;
            }

            if (t == null)
            {
                // banned & offline: only unban is possible
                Label(ui, det, "Причина: " + (su != null && !string.IsNullOrEmpty(su.notes) ? su.notes : "—"), 12, Font, TextAnchor.UpperLeft, ColDim,
                    Abs(14f, 70f, 640f, 40f));
                ActBtn(ui, det, 0, 4, 120f, "Розбанити", "unban", id, master, st, ColGood, false);
                return;
            }

            if (st.InvMode)
            {
                BuildPlInventory(ui, det, admin, t, st, master);
                return;
            }

            // ---- info grid
            PlayerMetabolism m = t.metabolism;
            string ip = "—";
            if (online && t.net != null && t.net.connection != null)
            {
                ip = t.net.connection.ipaddress ?? "—";
                int colon = ip.LastIndexOf(':');
                if (colon > 0) ip = ip.Substring(0, colon);
            }
            Vector3 pos = t.transform.position;
            string[][] info =
            {
                new[] { "Здоров'я", Mathf.RoundToInt(t.health) + " / " + Mathf.RoundToInt(t.MaxHealth()) },
                new[] { "Їжа", Mathf.RoundToInt(m.calories.value).ToString() },
                new[] { "Вода", Mathf.RoundToInt(m.hydration.value).ToString() },
                new[] { "Радіація", Mathf.RoundToInt(m.radiation_poison.value).ToString() },
                new[] { "Ping", online ? Network.Net.sv.GetAveragePing(t.net.connection) + " мс" : "—" },
                new[] { "IP", ip },
                new[] { "Позиція", Mathf.RoundToInt(pos.x) + "  " + Mathf.RoundToInt(pos.y) + "  " + Mathf.RoundToInt(pos.z) }
            };
            float cw = (PlDetailW - 28f - 24f) / 4f;
            for (int i = 0; i < info.Length; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = i < 4 ? i : i - 4;
                float w = i == info.Length - 1 ? cw * 2f + 8f : cw;
                float x = 14f + col * (cw + 8f);
                float top = 60f + row * 44f;
                string cell = Panel(ui, det, null, ColRow, Abs(x, top, w, 38f));
                Label(ui, cell, info[i][0], 9, Font, TextAnchor.UpperLeft, ColDim, R("0 0", "1 1", 8f, 0f, -4f, -4f));
                Label(ui, cell, info[i][1], 13, FontBold, TextAnchor.LowerLeft, ColText, R("0 0", "1 1", 8f, 3f, -4f, 0f));
            }

            // ---- action groups
            GroupTitle(ui, det, "ТЕЛЕПОРТ", 156f);
            ActBtn(ui, det, 0, 4, 174f, "До гравця", "tpto", id, master && !self, st, ColBtn, false);
            ActBtn(ui, det, 1, 4, 174f, "Гравця до мене", "tphere", id, master && !self, st, ColBtn, false);
            ActBtn(ui, det, 2, 4, 174f, "До його шафи", "tptc", id, master, st, ColBtn, false);
            ActBtn(ui, det, 3, 4, 174f, "До його ліжка", "tpbed", id, master, st, ColBtn, false);

            GroupTitle(ui, det, "ЗДОРОВ'Я", 220f);
            ActBtn(ui, det, 0, 4, 238f, "Вилікувати", "heal", id, master, st, ColGood, false);
            ActBtn(ui, det, 1, 4, 238f, "Відновити стан", "recover", id, master, st, ColGood, false);
            ActBtn(ui, det, 2, 4, 238f, "Скинути метаболізм", "resetmeta", id, master, st, ColBtn, true);
            ActBtn(ui, det, 3, 4, 238f, "Поранити −25", "hurt", id, master && !self, st, ColBtn, false);

            GroupTitle(ui, det, "ІНВЕНТАР", 284f);
            ActBtn(ui, det, 0, 5, 302f, "Керувати інв.", "invui", id, true, st, ColGood, false);
            ActBtn(ui, det, 1, 5, 302f, "Нативний вигляд", "inv", id, master && !self, st, ColBtn, false);
            ActBtn(ui, det, 2, 5, 302f, "Очистити", "strip", id, master, st, ColBtn, true);
            ActBtn(ui, det, 3, 5, 302f, "Скинути BP", "resetbp", id, master, st, ColBtn, true);
            bool muted = t.HasPlayerFlag(BasePlayer.PlayerFlags.ChatMute);
            ActBtn(ui, det, 4, 5, 302f, muted ? "Зняти мут" : "Мут чату", "mute", id, master, st, ColBtn, false);

            GroupTitle(ui, det, "ПОКАРАННЯ", 348f);
            Label(ui, det, "Причина:", 11, Font, TextAnchor.MiddleLeft, ColDim, Abs(120f, 346f, 60f, 20f));
            Input(ui, det, st.Reason, 11, "admpanel.reason", 80, Abs(180f, 346f, PlDetailW - 194f, 22f),
                "для кіку / бану (необов'язково), Enter щоб зберегти");

            ActBtn(ui, det, 0, 4, 372f, "Кік", "kick", id, master && !self && online, st, ColDanger, true);
            ActBtn(ui, det, 1, 4, 372f, banned ? "Розбанити" : "Бан", banned ? "unban" : "ban", id, master && (banned || !self), st, banned ? ColGood : ColDanger, !banned);
            ActBtn(ui, det, 2, 4, 372f, "Вбити", "kill", id, master && !self, st, ColDanger, true);
            Label(ui, det, "Небезпечні дії просять підтвердження другим кліком", 9, Font, TextAnchor.MiddleLeft, ColDim,
                Abs(14f + 3f * ((PlDetailW - 28f - 24f) / 4f + 8f), 372f, 176f, 32f));
        }

        private void GroupTitle(CuiElementContainer ui, string parent, string text, float top)
        {
            Label(ui, parent, text, 10, FontBold, TextAnchor.MiddleLeft, ColAccent, Abs(14f, top, 100f, 16f));
        }

        private void Chip(CuiElementContainer ui, string parent, string text, string color, float left, float width)
        {
            string chip = Panel(ui, parent, null, color, Abs(left, 14f, width, 22f));
            Label(ui, chip, text, 9, FontBold, TextAnchor.MiddleCenter, "1 1 1 0.95", Full());
        }

        /// <summary>Player-action button. Disabled buttons are plain panels, they never fire a command.</summary>
        private void ActBtn(CuiElementContainer ui, string parent, int col, int cols, float top, string title, string action,
            ulong id, bool enabled, UiState st, string color, bool danger)
        {
            const float inner = PlDetailW - 28f;
            float w = (inner - (cols - 1) * 8f) / cols;
            float x = 14f + col * (w + 8f);
            string key = action + ":" + id;
            bool confirm = danger && st.Confirm == key && Time.realtimeSinceStartup <= st.ConfirmUntil;

            string label = confirm ? "Підтвердити?" : title;
            string bg = !enabled ? ColRowOff : confirm ? ColDangerHot : color;

            CuiRectTransformComponent rt = Abs(x, top, w, 32f);
            string btn = enabled
                ? Button(ui, parent, null, bg, "admpanel.act " + action + " " + id, rt)
                : Panel(ui, parent, null, bg, rt);
            Label(ui, btn, label, 12, FontBold, TextAnchor.MiddleCenter, enabled ? ColText : "0.40 0.40 0.40 1", Full());
        }

        #endregion

        #region Shared widgets

        private void Pager(CuiElementContainer ui, string bar, string which, int page, int pages)
        {
            PagerAt(ui, bar, which, page, pages);
        }

        private void PagerAt(CuiElementContainer ui, string bar, string which, int page, int pages)
        {
            string prev = page > 0
                ? Button(ui, bar, null, ColBtn, "admpanel.page " + which + " -1", R("1 0.5", "1 0.5", -128f, -15f, -98f, 15f))
                : Panel(ui, bar, null, ColRowOff, R("1 0.5", "1 0.5", -128f, -15f, -98f, 15f));
            Label(ui, prev, "\u2039", 18, FontBold, TextAnchor.MiddleCenter, ColText, Full());

            Label(ui, bar, (page + 1) + " / " + pages, 12, FontBold, TextAnchor.MiddleCenter, ColText,
                R("1 0", "1 1", -96f, 0f, -52f, 0f));

            string next = page < pages - 1
                ? Button(ui, bar, null, ColBtn, "admpanel.page " + which + " 1", R("1 0.5", "1 0.5", -48f, -15f, -18f, 15f))
                : Panel(ui, bar, null, ColRowOff, R("1 0.5", "1 0.5", -48f, -15f, -18f, 15f));
            Label(ui, next, "\u203a", 18, FontBold, TextAnchor.MiddleCenter, ColText, Full());
        }

        private UiState GetUi(BasePlayer player)
        {
            ulong id = (ulong)player.userID;
            UiState st;
            if (!_ui.TryGetValue(id, out st) || st == null)
            {
                st = new UiState();
                _ui[id] = st;
            }
            return st;
        }

        private static bool IsServerAdmin(BasePlayer player)
        {
            if (player == null || player.IsNpc)
                return false;
            if (player.Connection != null && player.Connection.authLevel >= 1)
                return true;
            try
            {
                ServerUsers.User user = ServerUsers.Get(player.userID);
                return user != null
                       && (user.group == ServerUsers.UserGroup.Owner
                           || user.group == ServerUsers.UserGroup.Moderator);
            }
            catch
            {
                return false;
            }
        }

        #endregion

        #region CUI helpers

        private static string Y(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static CuiRectTransformComponent R(string amin, string amax, float l, float b, float r, float t)
        {
            return new CuiRectTransformComponent
            {
                AnchorMin = amin,
                AnchorMax = amax,
                OffsetMin = Y(l) + " " + Y(b),
                OffsetMax = Y(r) + " " + Y(t)
            };
        }

        /// <summary>Absolute box from the parent's top-left corner.</summary>
        private static CuiRectTransformComponent Abs(float left, float top, float w, float h)
        {
            return R("0 1", "0 1", left, -(top + h), left + w, -top);
        }

        private static CuiRectTransformComponent Full() => R("0 0", "1 1", 0f, 0f, 0f, 0f);

        private static string Panel(CuiElementContainer ui, string parent, string name, string color, CuiRectTransformComponent rt)
        {
            name = name ?? CuiHelper.GetGuid();
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = name,
                Components = { new CuiImageComponent { Color = color }, rt }
            });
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

        private static void Label(CuiElementContainer ui, string parent, string text, int size, string font,
            TextAnchor align, string color, CuiRectTransformComponent rt)
        {
            ui.Add(new CuiElement
            {
                Parent = parent,
                Name = CuiHelper.GetGuid(),
                Components =
                {
                    new CuiTextComponent
                    {
                        Text = text ?? string.Empty,
                        FontSize = size,
                        Font = font,
                        Align = align,
                        Color = color
                    },
                    rt
                }
            });
        }

        private static string Button(CuiElementContainer ui, string parent, string name, string color, string command,
            CuiRectTransformComponent rt)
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

        private static CuiRectTransformComponent InnerRect() => R("0 0", "1 1", 6f, 0f, -6f, 0f);

        /// <summary>
        /// Text input drawn as ONE box: the dark background is the PARENT of the field (and of its placeholder).
        /// Unity puts the caret as the first sibling of the text, so with a background that is a sibling of the field
        /// the caret is painted behind it and never visible. Same structure as CraftMenu.DrawSearch.
        /// rt is the outer box.
        /// </summary>
        private static void Input(CuiElementContainer ui, string parent, string text, int size, string command, int limit,
            CuiRectTransformComponent rt, string hint = null)
        {
            string box = Panel(ui, parent, null, ColInput, rt);

            string ph = null;
            if (!string.IsNullOrEmpty(hint))
            {
                ph = CuiHelper.GetGuid();
                ui.Add(new CuiElement
                {
                    Parent = box,
                    Name = ph,
                    Components =
                    {
                        new CuiTextComponent { Text = hint, FontSize = size, Font = Font, Align = TextAnchor.MiddleLeft, Color = "0.45 0.45 0.45 1" },
                        InnerRect()
                    }
                });
            }

            ui.Add(new CuiElement
            {
                Parent = box,
                Name = CuiHelper.GetGuid(),
                Components =
                {
                    new CuiInputFieldComponent
                    {
                        Text = text ?? string.Empty,
                        FontSize = size,
                        Font = Font,
                        Align = TextAnchor.MiddleLeft,
                        Color = ColText,
                        CharsLimit = limit,
                        Command = command,
                        NeedsKeyboard = true,
                        PlaceholderId = ph,
                        PlaceholderParentId = ph != null ? box : null
                    },
                    InnerRect()
                }
            });
        }

        private static void Outline(CuiElementContainer ui, string parent, string color, float t)
        {
            Panel(ui, parent, null, color, R("0 0", "1 0", 0f, 0f, 0f, t));
            Panel(ui, parent, null, color, R("0 1", "1 1", 0f, -t, 0f, 0f));
            Panel(ui, parent, null, color, R("0 0", "0 1", 0f, 0f, t, 0f));
            Panel(ui, parent, null, color, R("1 0", "1 1", -t, 0f, 0f, 0f));
        }

        #endregion
    }
}
