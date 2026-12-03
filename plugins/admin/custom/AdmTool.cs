using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Adm Tool", "Hazyava", "1.8.1")]
    [Description("Admin session core: perms + panel-only command gate (typed admin commands are refused)")]
    public class AdmTool : RustPlugin
    {
        [PluginReference] private Plugin BowRockets;
        [PluginReference] private Plugin AdmCombat;
        [PluginReference] private Plugin AdmCreative;
        [PluginReference] private Plugin Vanish;
        [PluginReference] private Plugin AdminRadar;

        private readonly HashSet<ulong> _active = new HashSet<ulong>();
        private Configuration _config;

        /// <summary>Perms granted only while /at on. Never include vanish.permanent / adminradar.auto.</summary>
        private static readonly string[] AdminSessionPerms =
        {
            "vanish.allow", "vanish.unlock", "vanish.damage", "vanish.invviewer", "vanish.teleport",
            "adminradar.allowed", "adminradar.list",
            "removertool.all", "removertool.admin", "removertool.normal", "removertool.target",
            "removertool.override", "removertool.external", "removertool.structure",
            "inventoryviewer.allowed", "inventoryviewer.unlock",
            "finder.find", "finder.tp",
            "entityowner.cancheckowners", "entityowner.cancheckcodes",
            "entityowner.canchangeowners", "entityowner.seedetails",
            "playeradministration.access.show", "playeradministration.access.kick",
            "playeradministration.access.ban", "playeradministration.access.kill",
            "playeradministration.access.perms", "playeradministration.access.mute",
            "playeradministration.access.allowfreeze", "playeradministration.access.clearinventory",
            "playeradministration.access.resetblueprint", "playeradministration.access.resetmetabolism",
            "playeradministration.access.recovermetabolism", "playeradministration.access.hurt",
            "playeradministration.access.heal", "playeradministration.access.teleport",
            "playeradministration.access.spectate", "playeradministration.access.detailedinfo",
            "playeradministration.protect.ban", "playeradministration.protect.hurt",
            "playeradministration.protect.kick", "playeradministration.protect.kill",
            "playeradministration.protect.reset",
            // Full NTeleportation — none of these while /at off (was leaving /home /tpr /vip).
            "nteleportation.admin", "nteleportation.tp", "nteleportation.tpb", "nteleportation.tpl",
            "nteleportation.tpsave", "nteleportation.tpremove", "nteleportation.importhomes",
            "nteleportation.wipehomes", "nteleportation.deletehome",
            "nteleportation.home", "nteleportation.homehomes", "nteleportation.radiushome",
            "nteleportation.deletehome", "nteleportation.disallowtptome",
            "nteleportation.tpr", "nteleportation.tpa", "nteleportation.tpt", "nteleportation.tpn",
            "nteleportation.tpconsole", "nteleportation.tpmarker", "nteleportation.vip",
            "nteleportation.nocosts", "nteleportation.norestrictions", "nteleportation.ignoreglobalcooldown",
            "nteleportation.globalcooldownvip", "nteleportation.skipwipewaittime",
            "nteleportation.locationradiusbypass", "nteleportation.bypassfoundationcheck",
            "nteleportation.exemptfrominterruptcountdown",
            "nteleportation.tugboatsinterruptbypass", "nteleportation.tugboatssethomebypass",
            "nteleportation.playerboatsinterruptbypass", "nteleportation.playerboatssethomebypass",
            "nteleportation.crafthome", "nteleportation.cavehome", "nteleportation.crafttpr", "nteleportation.cavetpr",
            "nteleportation.tptown", "nteleportation.crafttown", "nteleportation.cavetown",
            "nteleportation.tpisland", "nteleportation.craftisland", "nteleportation.caveisland",
            "nteleportation.tpoutpost", "nteleportation.craftoutpost", "nteleportation.caveoutpost",
            "nteleportation.tpbandit", "nteleportation.craftbandit", "nteleportation.cavebandit",
            "nteleportation.tpdeepsea", "nteleportation.craftdeepsea", "nteleportation.cavedeepsea",
            "adminmodule.greet", "adminmodule.config.use", "adminmodule.carbon.use",
            "adminmodule.carbon.quickactions", "adminmodule.carbon.quickactions.edit",
            "adminmodule.carbon.server_settings", "adminmodule.carbon.server_config",
            "adminmodule.carbon.server_info", "adminmodule.carbon.server_console",
            "adminmodule.entities.use", "adminmodule.entities.kill_entity",
            "adminmodule.entities.tp_entity", "adminmodule.entities.loot_entity",
            "adminmodule.entities.loot_players", "adminmodule.entities.respawn_players",
            "adminmodule.entities.blind_players", "adminmodule.entities.owner_change",
            "adminmodule.environment.use", "adminmodule.modules.use",
            "adminmodule.modules.config_edit", "adminmodule.permissions.use",
            "adminmodule.players.use", "adminmodule.players.inventory_management",
            "adminmodule.players.craft_queue", "adminmodule.players.see_ips",
            "adminmodule.plugins.use", "adminmodule.plugins.setup",
            "adminmodule.profiler.use", "adminmodule.profiler.startstop",
            "adminmodule.profiler.sourceviewer",
            "hazyavabottle.admin",
            "hazyavacap.admin",
            "bowrockets.use"
        };

        private static readonly string[] AlwaysRevokePerms =
        {
            "vanish.permanent", "adminradar.auto"
        };

        /// <summary>
        /// Admin chat/console commands that work ONLY when AdmPanel issued them (PanelAllow token).
        /// Typed by hand they are refused: all admin control goes through /admin.
        /// </summary>
        private static readonly HashSet<string> GatedCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "at", "admtool", "atsurface",
            "vanish", "invis", "radar", "espgui", "remove", "remover",
            "viewinv", "viewinventory", "inspect", "inv", "invspy", "padmin", "playeradmin",
            "find", "prod", "prod2", "setowner", "own", "unown", "auth", "deauth",
            "tp", "tpb", "tpl", "tpsave", "tpremove", "tpn", "tpt", "tpconsole", "tphelp", "tpinfo", "tpc",
            "home", "sethome", "removehome", "tpr", "tpa", "tpmarker", "toggletpmarker", "ntp",
            "town", "outpost", "bandit", "island", "deepsea",
            "br", "bowrockets"
        };

        private const float PanelTokenSeconds = 4f;
        private readonly Dictionary<ulong, Dictionary<string, float>> _panelAllow = new Dictionary<ulong, Dictionary<string, float>>();

        private class Configuration
        {
            /// <summary>Auto lift admins out of terrain on connect/respawn.</summary>
            public bool RescueOnConnect = true;
        }

        protected override void LoadDefaultConfig()
        {
            _config = new Configuration();
            SaveConfig();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                _config = Config.ReadObject<Configuration>();
                if (_config == null)
                    throw new Exception("null");
            }
            catch
            {
                PrintWarning("Config invalid — writing defaults.");
                LoadDefaultConfig();
            }

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            cmd.AddChatCommand("admtool", this, nameof(CmdAdmTool));
            cmd.AddChatCommand("at", this, nameof(CmdAdmTool));
            cmd.AddChatCommand("atsurface", this, nameof(CmdSurface));
            cmd.AddChatCommand("giveadmin", this, nameof(CmdGiveAdmin));
            cmd.AddChatCommand("addadmin", this, nameof(CmdGiveAdmin));
            // /admin → AdmPanel (CUI). Help: /admin help there.
        }

        private void OnServerInitialized()
        {
            Puts("AdmTool v1.8.0: admin session is toggled in /admin panel; typed admin commands are refused");
            timer.Every(0.4f, SafeWeaponsTick);
            foreach (BasePlayer p in BasePlayer.activePlayerList)
                EnsureNormalPlayerMode(p, announce: false);
            if (_config.RescueOnConnect)
            {
                foreach (BasePlayer p in BasePlayer.activePlayerList)
                    RescueFromTerrain(p, false);
            }
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            // Always start as a normal player; admin tools only after /at on.
            NextTick(() => EnsureNormalPlayerMode(player, announce: false));
            timer.Once(0.5f, () => EnsureNormalPlayerMode(player, announce: false));
            // Vanish may re-apply after snapshot (~3s) — clear again.
            timer.Once(3.5f, () => EnsureNormalPlayerMode(player, announce: false));
            timer.Once(5f, () => EnsureNormalPlayerMode(player, announce: false));

            if (_config.RescueOnConnect)
            {
                timer.Once(0.5f, () => { if (IsServerAdmin(player)) RescueFromTerrain(player, false); });
                timer.Once(1.5f, () => { if (IsServerAdmin(player)) RescueFromTerrain(player, false); });
            }
        }

        private void OnPlayerRespawned(BasePlayer player)
        {
            if (IsActive(player))
            {
                CallCreativeApply(player);
                NextTick(() => SetSafeWeapons(player, true));
            }
            else
            {
                EnsureNormalPlayerMode(player, announce: false);
            }

            if (_config.RescueOnConnect && IsServerAdmin(player))
                NextTick(() => RescueFromTerrain(player, false));
        }

        private void CallCreativeApply(BasePlayer player)
        {
            if (player == null)
                return;
            try
            {
                AdmCreative?.Call("ApplyFor", player);
            }
            catch (Exception e)
            {
                PrintWarning("AdmCreative ApplyFor: " + e.Message);
            }
        }

        private void CallCreativeClear(BasePlayer player)
        {
            if (player == null)
                return;
            try
            {
                AdmCreative?.Call("ClearFor", player);
            }
            catch (Exception e)
            {
                PrintWarning("AdmCreative ClearFor: " + e.Message);
            }
        }

        private bool IsServerAdmin(BasePlayer player)
        {
            if (player == null || player.IsNpc)
                return false;

            if (player.Connection != null && player.Connection.authLevel >= 1)
                return true;

            // users.cfg owner/moderator — навіть якщо authLevel ще не підтягнувся після giveadmin.
            try
            {
                ServerUsers.User user = ServerUsers.Get(player.userID);
                if (user != null
                    && (user.group == ServerUsers.UserGroup.Owner
                        || user.group == ServerUsers.UserGroup.Moderator))
                    return true;
            }
            catch
            {
                /* ignore */
            }

            return false;
        }

        private void EnsureAuthLevel(BasePlayer player)
        {
            if (player?.Connection == null)
                return;

            try
            {
                ServerUsers.User user = ServerUsers.Get(player.userID);
                if (user == null)
                    return;

                if (user.group == ServerUsers.UserGroup.Owner && player.Connection.authLevel < 2)
                {
                    player.Connection.authLevel = 2;
                    player.SetPlayerFlag(BasePlayer.PlayerFlags.IsAdmin, true);
                }
                else if (user.group == ServerUsers.UserGroup.Moderator && player.Connection.authLevel < 1)
                {
                    player.Connection.authLevel = 1;
                }
            }
            catch
            {
                /* ignore */
            }
        }

        private bool IsActive(BasePlayer player)
        {
            return player != null && _active.Contains((ulong)player.userID);
        }

        /// <summary>API for AdmCombat / WeaponModes: session active.</summary>
        // PRIVATE + single signature on purpose: Carbon Plugin.Call does not resolve public methods
        // (returned null) nor overloads. Same pattern as the other cross-plugin APIs.
        private bool IsAdmToolActive(ulong userId)
        {
            return _active.Contains(userId);
        }


        /// <summary>/giveadmin &lt;нік&gt; — видає owner (authLevel 2). Потрібен перезахід для F1.</summary>
        private void CmdGiveAdmin(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("GiveAdmin: лише адмін");
                return;
            }

            // Only full owners (authLevel 2) may grant owner; moderators cannot escalate.
            if (player.Connection.authLevel < 2)
            {
                player.ChatMessage("GiveAdmin: потрібен owner (authLevel 2)");
                return;
            }

            if (args == null || args.Length < 1 || string.IsNullOrWhiteSpace(args[0]))
            {
                player.ChatMessage("Використання: /giveadmin <нік>");
                return;
            }

            string query = string.Join(" ", args).Trim();
            BasePlayer target = FindPlayerByName(query);
            if (target == null)
            {
                player.ChatMessage("GiveAdmin: гравець онлайн не знайдений («" + query + "»)");
                return;
            }

            string reason = "granted by " + player.displayName;
            ServerUsers.Set(target.userID, ServerUsers.UserGroup.Owner, target.displayName, reason);
            ServerUsers.Save();

            if (target.Connection != null)
            {
                target.Connection.authLevel = 2;
                target.SetPlayerFlag(BasePlayer.PlayerFlags.IsAdmin, true);
            }

            CallCreativeApply(target);

            player.ChatMessage("GiveAdmin: " + target.displayName + " тепер owner + усі BP. Нехай перезайде для F1.");
            target.ChatMessage("Тобі видано owner. Усі креслення вивчено. Перезайди для повної дії F1.");
            Puts("GiveAdmin: " + player.displayName + " -> owner " + target.displayName + " (" + target.userID + ")");
        }

        private static BasePlayer FindPlayerByName(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return null;

            query = query.Trim();
            BasePlayer exact = null;
            BasePlayer partial = null;
            int partialHits = 0;

            foreach (BasePlayer p in BasePlayer.activePlayerList)
            {
                if (p == null || p.IsNpc)
                    continue;

                string name = p.displayName ?? string.Empty;
                if (string.Equals(name, query, System.StringComparison.OrdinalIgnoreCase))
                {
                    exact = p;
                    break;
                }

                if (name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    partial = p;
                    partialHits++;
                }
            }

            if (exact != null)
                return exact;
            if (partialHits == 1)
                return partial;
            return null;
        }

        private void CmdAdmTool(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("AdmTool: лише адмін");
                return;
            }

            string mode = args != null && args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;

            if (mode == "on" || mode == "1" || mode == "enable")
            {
                SetActive(player, true);
                return;
            }

            if (mode == "off" || mode == "0" || mode == "disable")
            {
                SetActive(player, false);
                return;
            }

            if (mode == "status" || mode == "?")
            {
                player.ChatMessage("AdmTool: " + (IsActive(player) ? "ON" : "OFF"));
                return;
            }

            SetActive(player, !IsActive(player));
        }

        /// <summary>API for AdmPanel / other plugins.</summary>
        private void SetActive(BasePlayer player, bool on)
        {
            if (player == null)
                return;

            EnsureAuthLevel(player);

            ulong uid = (ulong)player.userID;
            if (on)
                _active.Add(uid);
            else
                _active.Remove(uid);

            NotifyBowPlugin(uid, on);
            try { AdmCombat?.Call("OnAdmSession", uid, on); } catch { /* ignore */ }

            if (on)
            {
                GrantAdminSessionPerms(player);
                // FOSS plugins may still be compiling after hot-reload — retry grants.
                timer.Once(1f, () => { if (IsActive(player)) GrantAdminSessionPerms(player); });
                timer.Once(3f, () => { if (IsActive(player)) GrantAdminSessionPerms(player); });
                player.health = player.MaxHealth();
                ClearAdminDebuffs(player);

                bool bowPlugin = BowRockets != null && BowRockets.IsLoaded;
                player.ChatMessage(
                    "AdmTool: сесія ON — Vanish / Remove / Radar і панель /admin");
                player.ChatMessage(
                    "detail: combat=AdmCombat creative=AdmCreative bow="
                    + (bowPlugin ? "BowRockets" : "AdmCombat fallback"));

                CallCreativeApply(player);
            }
            else
            {
                EnsureNormalPlayerMode(player, announce: false);
                player.ChatMessage("AdmTool: сесія OFF — звичайний гравець. Увімкнути: перемикач «Адмін-сесія» в /admin");
            }

            // Weapons in safe zones: ON together with the session, OFF with it.
            SetSafeWeapons(player, on);
        }

        // Admins whose session lets them hold weapons inside safe zones.
        private readonly HashSet<ulong> _safeWeapons = new HashSet<ulong>();

        /// <summary>
        /// Vanilla Rust (BasePlayer.IsItemHoldRestricted): in a safe zone hostile items (weapons) cannot be held.
        /// There is NO convar for it, and the CombatZone flag cannot be forced (PlayerMetabolism rewrites it every
        /// tick from InSafeCombatZone()). The only lever is to keep the player out of TriggerSafeZone.entityContents,
        /// so InSafeZone() is false and the SafeZone flag drops. Private + single signature for Carbon Plugin.Call.
        /// </summary>
        private void SetSafeWeapons(BasePlayer player, bool on)
        {
            if (player == null || player.IsDestroyed || player.IsNpc)
                return;

            ulong uid = (ulong)player.userID;
            bool changed = on ? _safeWeapons.Add(uid) : _safeWeapons.Remove(uid);
            if (on)
                ReleaseFromSafeZones(player);
            if (changed)
                Puts("SafeWeapons " + (on ? "ON" : "OFF") + " for " + player.displayName);
        }

        private bool IsSafeWeaponsOn(ulong userId)
        {
            return _safeWeapons.Contains(userId);
        }

        private void ReleaseFromSafeZones(BasePlayer player)
        {
            if (player == null || player.IsDestroyed || player.triggers == null || !player.InSafeZone())
                return;

            try
            {
                TriggerBase[] copy = player.triggers.ToArray();
                for (int i = 0; i < copy.Length; i++)
                {
                    TriggerSafeZone zone = copy[i] as TriggerSafeZone;
                    if (zone != null)
                        zone.RemoveEntity(player);
                }

                if (!player.InSafeZone())
                {
                    player.SetPlayerFlag(BasePlayer.PlayerFlags.SafeZone, false);
                    player.SendNetworkUpdateImmediate();
                }
            }
            catch (Exception e)
            {
                PrintWarning("ReleaseFromSafeZones: " + e.Message);
            }
        }

        private void SafeWeaponsTick()
        {
            if (_safeWeapons.Count == 0)
                return;

            foreach (ulong uid in new List<ulong>(_safeWeapons))
            {
                BasePlayer p = BasePlayer.FindByID(uid);
                if (p == null || !p.IsConnected)
                    continue;
                ReleaseFromSafeZones(p);
            }
        }

        /// <summary>Strip session admin tools and overlays; keep authLevel/owner.</summary>
        private void EnsureNormalPlayerMode(BasePlayer player, bool announce)
        {
            if (player == null || player.IsDestroyed || !IsServerAdmin(player))
                return;

            ulong uid = (ulong)player.userID;
            if (_active.Contains(uid))
                return;

            SetSafeWeapons(player, false);
            RevokeAdminSessionPerms(player);
            ForceClearAdminOverlays(player);
            CallCreativeClear(player);
            NotifyBowPlugin(uid, false);

            if (announce)
                player.ChatMessage("AdmTool: режим гравця. Адмін-тулзи: /admin");
        }

        private void GrantAdminSessionPerms(BasePlayer player)
        {
            if (player == null)
                return;
            string id = player.UserIDString;
            for (int i = 0; i < AlwaysRevokePerms.Length; i++)
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.revoke", "user", id, AlwaysRevokePerms[i]);

            int granted = 0;
            int missing = 0;
            for (int i = 0; i < AdminSessionPerms.Length; i++)
            {
                string perm = AdminSessionPerms[i];
                // Always attempt grant: PermissionExists can be false while FOSS plugins hot-compile.
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.grant", "user", id, perm);
                try { permission.GrantUserPermission(id, perm, this); } catch { /* ignore */ }
                if (permission.UserHasPermission(id, perm))
                    granted++;
                else if (!permission.PermissionExists(perm))
                    missing++;
            }
            Puts("GrantAdminSessionPerms " + player.displayName + ": " + granted + "/" + AdminSessionPerms.Length
                 + " (unregistered " + missing + ")");
        }

        /// <summary>After carbon hot-compile, re-grant session FOSS perms that were skipped while unregistered.</summary>
        private void OnPluginLoaded(Plugin plugin)
        {
            if (plugin == null || _active.Count == 0)
                return;
            string n = plugin.Name ?? string.Empty;
            if (n.Equals("AdmTool", StringComparison.OrdinalIgnoreCase))
                return;
            // Only care about tools whose perms we session-gate.
            if (n.IndexOf("Vanish", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Remover", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("AdminRadar", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Teleport", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("InventoryViewer", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Finder", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("EntityOwner", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("PlayerAdministration", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("BowRockets", StringComparison.OrdinalIgnoreCase) < 0)
                return;

            foreach (ulong uid in new List<ulong>(_active))
            {
                BasePlayer p = BasePlayer.FindByID(uid);
                if (p != null && p.IsConnected)
                    GrantAdminSessionPerms(p);
            }
        }

        private void RevokeAdminSessionPerms(BasePlayer player)
        {
            if (player == null)
                return;
            string id = player.UserIDString;
            for (int i = 0; i < AlwaysRevokePerms.Length; i++)
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.revoke", "user", id, AlwaysRevokePerms[i]);
            for (int i = 0; i < AdminSessionPerms.Length; i++)
                ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.revoke", "user", id, AdminSessionPerms[i]);

            // Catch leftover VIP/home TP perms from old c.grant *
            string[] owned = permission.GetUserPermissions(id);
            if (owned == null)
                return;
            for (int i = 0; i < owned.Length; i++)
            {
                string perm = owned[i];
                if (perm != null && perm.StartsWith("nteleportation.", StringComparison.OrdinalIgnoreCase))
                    ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "c.revoke", "user", id, perm);
            }
        }

        private void ForceClearAdminOverlays(BasePlayer player)
        {
            if (player == null || player.IsDestroyed)
                return;

            try { Vanish?.Call("_Reappear", player); } catch { /* ignore */ }

            try
            {
                player.syncPosition = true;
                player.limitNetworking = false;
                player.isInvisible = false;
                BasePlayer.invisPlayers.Remove(player);
                player.EnablePlayerCollider();
                player.UpdateNetworkGroup();
                player.SendNetworkUpdate();
            }
            catch { /* ignore */ }

            CuiHelper.DestroyUi(player, "VanishUI");
            player.SendConsoleCommand("debug.setinvis_ui false");
            if (player.IsFlying)
                player.SendConsoleCommand("noclip");

            MonoBehaviour[] behaviours = player.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null)
                    continue;
                string tn = mb.GetType().FullName ?? string.Empty;
                if (tn.IndexOf("Vanish", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("+Radar", StringComparison.Ordinal) >= 0
                    || tn.EndsWith(".Radar", StringComparison.Ordinal))
                {
                    UnityEngine.Object.Destroy(mb);
                }
            }

            try { AdminRadar?.Call("SetRadar", player, false, null); } catch { /* ignore */ }
            try { AdminRadar?.Call("DestroyUI", player); } catch { /* ignore */ }
            CuiHelper.DestroyUi(player, "AdminRadar_UI");
            CuiHelper.DestroyUi(player, "AdminRadar_UI_MOVE");
        }

        /// <summary>Private single-signature API for AdmPanel: allow one gated command for a few seconds.</summary>
        private void PanelAllow(ulong userId, string command)
        {
            if (string.IsNullOrEmpty(command))
                return;
            Dictionary<string, float> map;
            if (!_panelAllow.TryGetValue(userId, out map))
            {
                map = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                _panelAllow[userId] = map;
            }
            map[command.TrimStart('/').ToLowerInvariant()] = Time.realtimeSinceStartup + PanelTokenSeconds;
        }

        private bool PanelAllowed(ulong userId, string command)
        {
            Dictionary<string, float> map;
            float until;
            return _panelAllow.TryGetValue(userId, out map)
                   && map.TryGetValue(command, out until)
                   && until >= Time.realtimeSinceStartup;
        }

        private bool IsGated(string command)
        {
            return GatedCommands.Contains(command)
                   || command.StartsWith("tp", StringComparison.OrdinalIgnoreCase);
        }

        private object OnPlayerCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null || string.IsNullOrEmpty(command))
                return null;
            if (!IsServerAdmin(player))
                return null;

            string c = command.TrimStart('/').ToLowerInvariant();
            // Session ON or panel token → allow FOSS tools; otherwise push to /admin.
            if (!IsGated(c) || IsActive(player) || PanelAllowed((ulong)player.userID, c))
                return null;

            player.ChatMessage("Спочатку увімкни адмін-сесію в <color=#87ceeb>/admin</color> (або /at on)");
            return false;
        }

        /// <summary>Same rule for admin commands typed in the F1 console.</summary>
        private object OnServerCommand(ConsoleSystem.Arg arg)
        {
            if (arg == null || arg.Connection == null || arg.cmd == null)
                return null;
            BasePlayer player = arg.Player();
            if (player == null || !IsServerAdmin(player))
                return null;

            string c = (arg.cmd.Name ?? string.Empty).ToLowerInvariant();
            // espgui = AdminRadar's own filter buttons (client UI), never refuse it.
            if (string.IsNullOrEmpty(c) || c == "espgui" || !GatedCommands.Contains(c)
                || IsActive(player) || PanelAllowed((ulong)player.userID, c))
                return null;

            arg.ReplyWith("Спочатку увімкни адмін-сесію в /admin (або /at on)");
            return false;
        }

        private void CmdSurface(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("AdmTool: лише адмін");
                return;
            }

            if (RescueFromTerrain(player, force: true))
                player.ChatMessage("AdmTool: піднято на поверхню");
            else
                player.ChatMessage("AdmTool: уже над текстурою");
        }

        private void CmdAdminHelp(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("Лише адмін.");
                return;
            }

            string sub = args != null && args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "help";
            if (sub != "help" && sub != "?" && sub != "команди" && sub != "commands")
            {
                player.ChatMessage("Адмін: /admin help — список команд.");
                return;
            }

            player.ChatMessage("<color=#ffa500>=== Адмін-команди ===</color>");
            player.ChatMessage("<color=#ff6666>Спочатку /at on</color> — інакше ти звичайний гравець.");
            player.ChatMessage("<color=#87ceeb>/at on|off|status</color> — сесія адміна (god + FOSS-тулзи)");
            player.ChatMessage("<color=#87ceeb>/atsurface</color> — підняти над текстурою (завжди)");
            player.ChatMessage("<color=#87ceeb>/giveadmin нік</color> — видати owner (завжди)");
            player.ChatMessage("Після /at on:");
            player.ChatMessage("<color=#87ceeb>/vanish</color> / <color=#87ceeb>/radar</color> / <color=#87ceeb>/remove</color> / <color=#87ceeb>/padmin</color>");
            player.ChatMessage("<color=#87ceeb>/tp</color> / <color=#87ceeb>/viewinv</color> / <color=#87ceeb>/find</color> / <color=#87ceeb>/prod</color>");
            player.ChatMessage("<color=#87ceeb>/craft</color> — меню крафту; /br — ракети з лука (з /at on)");
        }

        private static void ClearAdminDebuffs(BasePlayer player)
        {
            if (player?.metabolism == null)
                return;
            player.metabolism.bleeding.value = 0f;
            player.metabolism.poison.value = 0f;
            player.metabolism.radiation_level.value = 0f;
            player.metabolism.radiation_poison.value = 0f;
        }

        private bool RescueFromTerrain(BasePlayer player, bool force = false)
        {
            if (player == null || player.IsDestroyed || !player.IsConnected)
                return false;

            Vector3 pos = player.transform.position;
            float ground = TerrainMeta.HeightMap != null
                ? TerrainMeta.HeightMap.GetHeight(pos)
                : pos.y;

            if (!force && pos.y >= ground - 0.5f)
                return false;

            Vector3 safe = new Vector3(pos.x, ground + 1.5f, pos.z);
            player.EnsureDismounted();
            player.Teleport(safe);
            player.SendNetworkUpdateImmediate();
            Puts("AdmTool: rescued " + player.displayName + " " + pos + " -> " + safe);
            if (force)
                return true;
            player.ChatMessage("AdmTool: rescued from underground spawn");
            return true;
        }

        private void NotifyBowPlugin(ulong userId, bool on)
        {
            if (BowRockets == null || !BowRockets.IsLoaded)
                return;
            try
            {
                BowRockets.Call("AdmToolSet", userId, on);
            }
            catch (System.Exception e)
            {
                PrintWarning("BowRockets AdmToolSet: " + e.Message);
            }
        }
    }
}
