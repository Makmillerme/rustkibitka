using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Shop", "Hazyava", "1.3.3")]
    [Description("Outpost Farming vendor → Hazyava shop (map-independent).")]
    public class HazyavaShop : RustPlugin
    {
        private static HazyavaShop _plugin;
        private Harmony _harmony;
        // Components prefab = real inventory; we null vendingOrders so vanilla Components catalog never returns.
        private const string Prefab =
            "assets/prefabs/deployable/vendingmachine/npcvendingmachines/npcvendingmachine_components.prefab";

        private const string CapShortname = "glue";
        private const ulong CapSkinId = 3847465403UL;

        private Configuration _config;
        private NPCVendingMachine _shop;

        private class Offer
        {
            public string SellShortname = "blueprintbook";
            public int SellAmount = 1;
            public string CurrencyShortname = CapShortname;
            public ulong CurrencySkinId = CapSkinId;
            public int CurrencyAmount = 5;
            /// <summary>0 = items, 1 = sell as BP, 2 = currency as BP, 3 = both.</summary>
            public byte BpState = 0;
            public ulong SellSkinId = 0UL;
            public int Stock = 20;
        }

        private class Configuration
        {
            public bool Enabled = true;
            /// <summary>UI title. English works best — NPC Components prefab ignores UA shopName and uses translationToken.</summary>
            public string ShopName = "Hazyava";
            /// <summary>
            /// When true (default), take over the monument NPC `npcvendingmachine_farming` at Outpost
            /// (Compound_Extra1). Works on any map that has Outpost — no absolute XYZ.
            /// </summary>
            public bool AutoAtOutpostFarming = true;
            /// <summary>Set by hazyavashop.place / placefrom — uses Pos/Yaw instead of the farming slot.</summary>
            public bool ManualPlacement = false;
            // Fallback / last known / manual only.
            public float PosX = 0f;
            public float PosY = 0f;
            public float PosZ = 0f;
            public float Yaw = 0f;
            /// <summary>Lift after ground hit so feet sit on asphalt (not buried / not floating).</summary>
            public float GroundYOffset = 0.02f;
            /// <summary>Outpost Extra1 farming slot in monument-local space (any map).</summary>
            public bool FarmLocalCalibrated = false;
            public float FarmLocalX = -447.13f;
            public float FarmLocalY = -4.12f;
            public float FarmLocalZ = -489.59f;
            /// <summary>Yaw offset relative to Outpost monument yaw.</summary>
            public float FarmLocalYaw = -15.7f;
            public List<Offer> Offers = DefaultOffers();
        }

        private static List<Offer> DefaultOffers()
        {
            // Guns only (no T1, no pistols — NPC UI ~7 rows without reliable scroll).
            // Currency = Kryzhka Hazyavy. AK = 125; others scale by tier.
            return new List<Offer>
            {
                new Offer { SellShortname = "rifle.ak", CurrencyAmount = 125, Stock = 3 },
                new Offer { SellShortname = "hmlmg", CurrencyAmount = 150, Stock = 2 },
                new Offer { SellShortname = "smg.mp5", CurrencyAmount = 100, Stock = 3 },
                new Offer { SellShortname = "rifle.bolt", CurrencyAmount = 100, Stock = 4 },
                new Offer { SellShortname = "rifle.semiauto", CurrencyAmount = 65, Stock = 4 },
                new Offer { SellShortname = "smg.thompson", CurrencyAmount = 60, Stock = 4 },
                new Offer { SellShortname = "smg.2", CurrencyAmount = 55, Stock = 5 }
            };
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

            if (string.IsNullOrEmpty(_config.ShopName)
                || string.Equals(_config.ShopName, "Газява", StringComparison.Ordinal)
                || _config.ShopName.IndexOf("Component", StringComparison.OrdinalIgnoreCase) >= 0)
                _config.ShopName = "Hazyava";
            // Always use built-in catalog for 1.1.x (avoid duplicated/scrap leftovers from 1.0.x).
            _config.Offers = DefaultOffers();
            // Old absolute coords from another map must not override the Outpost farming slot.
            if (_config.AutoAtOutpostFarming)
                _config.ManualPlacement = false;
            // Prefab-local Extra1 is hundreds of units from compound root.
            // Reject 0,0,0 and "near origin" locals left by a bad takeover.
            float localHoriz = Mathf.Sqrt(_config.FarmLocalX * _config.FarmLocalX
                                         + _config.FarmLocalZ * _config.FarmLocalZ);
            if (!_config.FarmLocalCalibrated || localHoriz < 200f)
            {
                _config.FarmLocalX = DefaultFarmLocalPos.x;
                _config.FarmLocalY = DefaultFarmLocalPos.y;
                _config.FarmLocalZ = DefaultFarmLocalPos.z;
                _config.FarmLocalYaw = DefaultFarmLocalYaw;
                _config.FarmLocalCalibrated = true; // ship defaults = Extra1 wall
            }
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void DeduplicateOffers()
        {
            List<Offer> unique = new List<Offer>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _config.Offers.Count; i++)
            {
                Offer o = _config.Offers[i];
                if (o == null || string.IsNullOrEmpty(o.SellShortname))
                    continue;
                string key = o.SellShortname + "|" + o.BpState + "|" + o.CurrencyAmount;
                if (!seen.Add(key))
                    continue;
                unique.Add(o);
            }
            if (unique.Count > 0)
                _config.Offers = unique;
        }

        private void Init()
        {
            _plugin = this;
            cmd.AddConsoleCommand("hazyavashop.place", this, nameof(CmdPlaceAtPlayer));
            cmd.AddConsoleCommand("hazyavashop.placefrom", this, nameof(CmdPlaceFromPlayer));
            cmd.AddConsoleCommand("hazyavashop.regen", this, nameof(CmdRegen));
            cmd.AddConsoleCommand("hazyavashop.cleanup", this, nameof(CmdCleanupStrays));
            cmd.AddConsoleCommand("hazyavashop.auto", this, nameof(CmdAutoOutpost));
            cmd.AddConsoleCommand("hazyavashop.diag", this, nameof(CmdDiag));
        }

        private void OnServerInitialized()
        {
            ApplyHarmony();
            if (!_config.Enabled)
                return;
            timer.Once(2f, () => EnsureShop(true));
            timer.Every(60f, () =>
            {
                if (_shop == null || _shop.IsDestroyed)
                    EnsureShop(false);
                else
                    HardenShop(_shop, false);
            });
        }

        private void Unload()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchAll("com.farmkibitka.hazyavashop");
                _harmony = null;
            }

            _shop = null;
            _plugin = null;
        }

        private string ShopTitle => string.IsNullOrEmpty(_config?.ShopName) ? "Hazyava" : _config.ShopName;

        private void ApplyHarmony()
        {
            if (_harmony != null)
                return;

            _harmony = new Harmony("com.farmkibitka.hazyavashop");
            MethodInfo target = typeof(NPCVendingMachine).GetMethod(
                "GetTranslationToken",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (target == null)
            {
                PrintWarning("GetTranslationToken not found — shop UI may stay 'Components'");
                return;
            }

            _harmony.Patch(
                target,
                postfix: new HarmonyMethod(typeof(GetTranslationTokenPatch), nameof(GetTranslationTokenPatch.Postfix)));
        }

        /// <summary>
        /// Client NPC UI title = Translate(translationToken). Components prefab token shows
        /// "Components". We send ShopTitle as the token (unknown keys display as-is).
        /// </summary>
        private static class GetTranslationTokenPatch
        {
            public static void Postfix(NPCVendingMachine __instance, ref string __result)
            {
                if (_plugin == null || __instance == null || !_plugin.IsOurShop(__instance))
                    return;
                __result = _plugin.ShopTitle;
            }
        }

        /// <summary>Block vanilla Components reinstall when someone opens the machine.</summary>
        private object OnVendingShopOpen(VendingMachine machine, BasePlayer player)
        {
            NPCVendingMachine npc = machine as NPCVendingMachine;
            if (npc != null && IsOurShop(npc))
                HardenShop(npc, false);
            return null;
        }

        private void OnVendingShopOpened(VendingMachine machine, BasePlayer player)
        {
            NPCVendingMachine npc = machine as NPCVendingMachine;
            if (npc == null || player == null || !IsOurShop(npc))
                return;
            NextTick(() =>
            {
                if (npc == null || npc.IsDestroyed || player == null || !player.IsConnected)
                    return;
                HardenShop(npc, false);
                try { npc.SendSellOrders(player); } catch { /* ignore */ }
            });
        }

        private void CmdPlaceAtPlayer(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            BasePlayer player = arg?.Player();
            Vector3 pos;
            float yaw;

            if (player != null)
            {
                // Aim like Monument Addons /maspawn; else snap feet to ground + match nearby vendor yaw.
                if (!TryGetAimPlacement(player, out pos, out yaw))
                {
                    pos = SnapToGround(player.transform.position);
                    yaw = AlignYawToNearbyVendors(pos, player.eyes.rotation.eulerAngles.y);
                }
            }
            else if (arg != null && arg.Args != null && arg.Args.Length >= 3)
            {
                // Explicit coords = exact (no SnapToGround — admin aims bottom of cabinet).
                pos = new Vector3(arg.GetFloat(0), arg.GetFloat(1), arg.GetFloat(2));
                yaw = arg.Args.Length >= 4 ? arg.GetFloat(3) : AlignYawToNearbyVendors(pos, _config.Yaw);
            }
            else
            {
                arg?.ReplyWith("Usage: hazyavashop.place [x y z [yaw]] (or run as player)");
                return;
            }
            _config.PosX = pos.x;
            _config.PosY = pos.y;
            _config.PosZ = pos.z;
            _config.Yaw = yaw;
            _config.ManualPlacement = true;
            _config.AutoAtOutpostFarming = false;
            SaveConfig();

            EnsureShop(true);
            string msg = "Газява shop at " + pos + " yaw=" + _config.Yaw.ToString("F1") + " (manual)";
            Puts(msg);
            arg.ReplyWith(msg);
        }

        private void CmdRegen(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            EnsureShop(true);
            arg?.ReplyWith(_shop != null ? "Газява shop OK netId=" + _shop.net.ID : "failed");
        }

        /// <summary>RCON: hazyavashop.auto — bind again to Outpost farming vendor (any map).</summary>
        private void CmdAutoOutpost(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            _config.AutoAtOutpostFarming = true;
            _config.ManualPlacement = false;
            SaveConfig();
            EnsureShop(true);
            string where = _shop != null && !_shop.IsDestroyed
                ? _shop.transform.position.ToString()
                : "not found";
            arg?.ReplyWith("Газява auto Outpost farming → " + where);
        }

        /// <summary>RCON: hazyavashop.diag — dump Outpost + NPC vendings (map-relative debug).</summary>
        private void CmdDiag(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            MonumentInfo outpost = FindOutpostMonument();
            if (outpost != null)
            {
                string phrase = outpost.displayPhrase != null
                    ? (outpost.displayPhrase.english ?? "")
                    : "";
                sb.AppendLine("Outpost OK name=" + outpost.name
                    + " phrase=" + phrase
                    + " safe=" + outpost.IsSafeZone
                    + " pos=" + outpost.transform.position
                    + " yaw=" + outpost.transform.eulerAngles.y.ToString("F1"));
            }
            else
            {
                sb.AppendLine("Outpost MonumentInfo: NOT FOUND");
                if (TerrainMeta.Path != null && TerrainMeta.Path.Monuments != null)
                {
                    int n = 0;
                    foreach (MonumentInfo m in TerrainMeta.Path.Monuments)
                    {
                        if (m == null || n >= 40)
                            continue;
                        string phrase = m.displayPhrase != null ? (m.displayPhrase.english ?? "") : "";
                        if (string.IsNullOrWhiteSpace(phrase))
                            continue;
                        sb.AppendLine("  mon: " + (m.name ?? "?") + " | " + phrase + " @ " + m.transform.position);
                        n++;
                    }
                }
            }

            Vector3 cluster;
            sb.AppendLine(TryFindOutpostVendorCluster(out cluster)
                ? "Vendor cluster @ " + cluster
                : "Vendor cluster: NOT FOUND");

            sb.AppendLine("NPC vendings:");
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed)
                    continue;
                sb.AppendLine("  " + (vm.ShortPrefabName ?? "?")
                    + " shop=" + (vm.shopName ?? "")
                    + " @ " + vm.transform.position
                    + " yaw=" + vm.transform.eulerAngles.y.ToString("F1"));
            }

            NPCVendingMachine farm = FindOutpostFarmingVendor();
            sb.AppendLine(farm != null
                ? "Pick farming → " + farm.transform.position
                : "Pick farming → NONE");

            string msg = sb.ToString();
            Puts(msg);
            arg?.ReplyWith(msg.Length > 1800 ? msg.Substring(0, 1800) + "…" : msg);
        }

        /// <summary>RCON: hazyavashop.placefrom &lt;steamid|name&gt; — place at that player's aim (long ray).</summary>
        private void CmdPlaceFromPlayer(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            string who = arg?.GetString(0, null);
            BasePlayer player = arg?.Player();
            if (!string.IsNullOrEmpty(who))
                player = FindPlayer(who);

            if (player == null || !player.IsConnected)
            {
                arg?.ReplyWith("Usage: hazyavashop.placefrom <steamid|name>");
                return;
            }

            Vector3 pos;
            float yaw;
            if (!TryGetAimPlacement(player, out pos, out yaw))
            {
                arg?.ReplyWith("No aim hit within 350m for " + player.displayName);
                return;
            }

            CleanupStraysNear(pos, 4f);
            CleanupStraysNear(new Vector3(_config.PosX, _config.PosY, _config.PosZ), 4f);

            _config.PosX = pos.x;
            _config.PosY = pos.y;
            _config.PosZ = pos.z;
            _config.Yaw = yaw;
            _config.ManualPlacement = true;
            _config.AutoAtOutpostFarming = false;
            SaveConfig();

            EnsureShop(true);
            string msg = "Газява at " + pos + " yaw=" + yaw.ToString("F1") + " (aim of " + player.displayName + ", manual)";
            Puts(msg);
            arg?.ReplyWith(msg);
        }

        private void CmdCleanupStrays(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            int n = CleanupStraysNear(new Vector3(_config.PosX, _config.PosY, _config.PosZ), 5f);
            if (_shop != null && !_shop.IsDestroyed)
                n += CleanupStraysNear(_shop.transform.position, 5f);
            arg?.ReplyWith("Removed stray Components near Газява: " + n);
        }

        private static BasePlayer FindPlayer(string who)
        {
            if (string.IsNullOrEmpty(who))
                return null;

            ulong id;
            if (ulong.TryParse(who, out id))
            {
                BasePlayer byId = BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
                if (byId != null)
                    return byId;
            }

            string lower = who.ToLowerInvariant();
            foreach (BasePlayer p in BasePlayer.activePlayerList)
            {
                if (p == null)
                    continue;
                if (p.displayName != null && p.displayName.ToLowerInvariant().Contains(lower))
                    return p;
                if (p.UserIDString == who)
                    return p;
            }

            return null;
        }

        /// <summary>
        /// Kill non-Газява NPC vendings near a point (orphan Components left by prefab/Flux).
        /// Never touches distant Outpost Components (~hundreds of meters away).
        /// </summary>
        private int CleanupStraysNear(Vector3 center, float radius)
        {
            List<NPCVendingMachine> kill = new List<NPCVendingMachine>();
            float r2 = radius * radius;
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed || IsOurShop(vm))
                    continue;

                Vector3 d = vm.transform.position - center;
                d.y = 0f;
                if (d.sqrMagnitude > r2)
                    continue;

                // Only wipe Components-named leftovers (or empty shopName from raw prefab).
                string name = vm.shopName ?? string.Empty;
                if (name.IndexOf("Component", StringComparison.OrdinalIgnoreCase) < 0
                    && name.Length > 0)
                    continue;

                kill.Add(vm);
            }

            for (int i = 0; i < kill.Count; i++)
            {
                try { kill[i].Kill(); } catch { /* ignore */ }
            }

            return kill.Count;
        }

        private bool TryGetAimPlacement(BasePlayer player, out Vector3 pos, out float yaw)
        {
            yaw = player.eyes.rotation.eulerAngles.y;
            pos = player.transform.position;
            Ray ray = player.eyes.HeadRay();
            RaycastHit hit;
            int mask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default", "Tree", "Vehicle_World");
            // Long range so admin can aim at monument doors from a cliff.
            if (!Physics.Raycast(ray, out hit, 350f, mask, QueryTriggerInteraction.Ignore))
                return false;

            // Face away from wall/floor normal (same idea as flush monument vendors).
            Vector3 flat = hit.normal;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                yaw = Quaternion.LookRotation(-flat.normalized).eulerAngles.y;
            else
                yaw = AlignYawToNearbyVendors(hit.point, yaw);

            // Aim hit is the cabinet feet — do not re-snap up onto a higher collider.
            pos = hit.point + Vector3.up * _config.GroundYOffset;
            return true;
        }

        private Vector3 SnapToGround(Vector3 pos)
        {
            int mask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");
            RaycastHit hit;
            Vector3 from = pos + Vector3.up * 3f;
            if (Physics.Raycast(from, Vector3.down, out hit, 12f, mask, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * _config.GroundYOffset;

            from = pos + Vector3.up * 12f;
            if (Physics.Raycast(from, Vector3.down, out hit, 24f, mask, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * _config.GroundYOffset;

            return pos;
        }

        private float AlignYawToNearbyVendors(Vector3 pos, float fallbackYaw)
        {
            float bestDist = 40f;
            float bestYaw = fallbackYaw;
            bool found = false;
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed || IsOurShop(vm))
                    continue;
                float d = Vector3.Distance(pos, vm.transform.position);
                if (d > bestDist)
                    continue;
                bestDist = d;
                bestYaw = vm.transform.rotation.eulerAngles.y;
                found = true;
            }
            return found ? bestYaw : fallbackYaw;
        }

        private bool IsOurShop(NPCVendingMachine vm)
        {
            if (vm == null || vm.IsDestroyed)
                return false;
            if (_shop != null && vm == _shop)
                return true;

            string name = vm.shopName ?? string.Empty;
            if (string.Equals(name, ShopTitle, StringComparison.OrdinalIgnoreCase))
                return true;
            return name.IndexOf("Hazyava", StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Газява", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Extra1 farming wall in compound.prefab local space (map-independent).
        // Calibrated on VPS seed 12345: Outpost root (92.79,29.79,629.05) yaw 240.7 →
        // Extra world (738.68,25.67,479.22) yaw 225 → local below. Do NOT use monument.origin.
        private static readonly Vector3 DefaultFarmLocalPos = new Vector3(-447.13f, -4.12f, -489.59f);
        private const float DefaultFarmLocalYaw = -15.7f; // worldYaw = monumentYaw + localYaw

        private void EnsureShop(bool log)
        {
            if (!_config.Enabled)
                return;

            // Never kill the monument farming machine — only remove CreateEntity clones.
            DespawnSpawnedClones();

            if (_config.AutoAtOutpostFarming && !_config.ManualPlacement)
            {
                MonumentInfo outpost = FindOutpostMonument();
                if (outpost != null && log)
                {
                    Puts("Газява Outpost @ " + outpost.transform.position
                         + " yaw=" + outpost.transform.eulerAngles.y.ToString("F1")
                         + " name=" + (outpost.name ?? "?"));
                    LogFarmSlotCalibration(outpost);
                }

                Vector3 slotPos;
                float slotYaw;
                if (outpost == null || !TryResolveFarmSlot(outpost, out slotPos, out slotYaw))
                {
                    PrintWarning("Outpost Extra1 slot unresolved — use hazyavashop.place / placefrom.");
                }
                else
                {
                    if (log)
                        Puts("Газява Extra1 slot @ " + slotPos + " yaw=" + slotYaw.ToString("F1"));

                    // Prefer farming already in the wall; else any farming NPC; else Components clone.
                    NPCVendingMachine farm = FindFarmingNear(slotPos, 6f, null) ?? FindAnyFarmingVendor();
                    if (farm != null)
                    {
                        float drift = Vector3.Distance(farm.transform.position, slotPos);
                        if (drift > 1.5f)
                        {
                            TeleportVendor(farm, slotPos, slotYaw);
                            if (log)
                                Puts("Газява snapped farming → Extra1 (was " + drift.ToString("F1") + "m away)");
                        }

                        RememberFarmLocal(outpost, farm);
                        _shop = farm;
                        HardenShop(farm, log);
                        NextTick(() => HardenShop(farm, log));
                        timer.Once(1f, () => HardenShop(farm, false));
                        Vector3 fp = farm.transform.position;
                        _config.PosX = fp.x;
                        _config.PosY = fp.y;
                        _config.PosZ = fp.z;
                        _config.Yaw = farm.transform.rotation.eulerAngles.y;
                        SaveConfig();
                        if (log)
                            Puts("Газява took Over Outpost Extra1 @ " + fp
                                 + " yaw=" + _config.Yaw.ToString("F1"));
                        return;
                    }

                    CleanupStraysNear(slotPos, 4f);
                    SpawnCloneAt(slotPos, slotYaw, log, "Outpost Extra1 clone");
                    return;
                }
            }

            CleanupStraysNear(new Vector3(_config.PosX, _config.PosY, _config.PosZ), 4f);

            Vector3 pos = new Vector3(_config.PosX, _config.PosY, _config.PosZ);
            if (pos.sqrMagnitude < 1f)
            {
                PrintError("No farming vendor and no manual Pos — shop not spawned.");
                return;
            }

            SpawnCloneAt(pos, _config.Yaw, log, "manual clone");
        }

        private void SpawnCloneAt(Vector3 pos, float yaw, bool log, string tag)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            BaseEntity ent = GameManager.server.CreateEntity(Prefab, pos, rot);
            NPCVendingMachine vm = ent as NPCVendingMachine;
            if (vm == null)
            {
                ent?.Kill();
                PrintError("Failed to create NPCVendingMachine.");
                return;
            }

            vm.shopName = _config.ShopName;
            vm.Spawn();
            vm.EnableSaving(true);

            HardenShop(vm, log);
            NextTick(() => HardenShop(vm, log));
            timer.Once(1f, () => HardenShop(vm, false));

            _shop = vm;
            _config.PosX = pos.x;
            _config.PosY = pos.y;
            _config.PosZ = pos.z;
            _config.Yaw = yaw;
            SaveConfig();
            if (log)
                Puts("Газява shop spawned (" + tag + ") @ " + pos + " yaw=" + yaw.ToString("F1"));
        }

        private static void TeleportVendor(NPCVendingMachine vm, Vector3 pos, float yaw)
        {
            if (vm == null || vm.IsDestroyed)
                return;
            try { vm.SetParent(null, true, true); } catch { /* ignore */ }
            vm.transform.position = pos;
            vm.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            vm.TransformChanged();
            try { vm.UpdateNetworkGroup(); } catch { /* ignore */ }
            vm.SendNetworkUpdateImmediate();
        }

        private static NPCVendingMachine FindAnyFarmingVendor()
        {
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm != null && !vm.IsDestroyed && IsFarmingPrefab(vm))
                    return vm;
            }
            return null;
        }

        /// <summary>World pose of Outpost Extra1 farming wall slot (monument-local → world).</summary>
        private bool TryResolveFarmSlot(MonumentInfo outpost, out Vector3 worldPos, out float worldYaw)
        {
            worldPos = Vector3.zero;
            worldYaw = 0f;
            if (outpost == null || outpost.transform == null)
                return false;

            Vector3 local = DefaultFarmLocalPos;
            float localYaw = DefaultFarmLocalYaw;

            // Prefer live calibration stored after a good takeover.
            if (_config.FarmLocalCalibrated)
            {
                local = new Vector3(_config.FarmLocalX, _config.FarmLocalY, _config.FarmLocalZ);
                localYaw = _config.FarmLocalYaw;
            }

            worldPos = outpost.transform.TransformPoint(local);
            worldYaw = outpost.transform.eulerAngles.y + localYaw;
            return true;
        }

        private void RememberFarmLocal(MonumentInfo outpost, NPCVendingMachine farm)
        {
            if (outpost == null || farm == null)
                return;
            Vector3 local = outpost.transform.InverseTransformPoint(farm.transform.position);
            float horiz = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            // Ignore near-origin machines — Extra1 wall is hundreds of units from compound root.
            if (horiz < 200f)
                return;
            float localYaw = farm.transform.eulerAngles.y - outpost.transform.eulerAngles.y;
            _config.FarmLocalX = local.x;
            _config.FarmLocalY = local.y;
            _config.FarmLocalZ = local.z;
            _config.FarmLocalYaw = localYaw;
            _config.FarmLocalCalibrated = true;
        }

        private void LogFarmSlotCalibration(MonumentInfo outpost)
        {
            // Reference Extra pose measured on seed 12345 — logs monument-local for hardcode refine.
            Vector3 probe = new Vector3(738.68f, 25.67f, 479.22f);
            Vector3 local = outpost.transform.InverseTransformPoint(probe);
            float localYaw = 225f - outpost.transform.eulerAngles.y;
            Puts("Газява Extra1 calib local=" + local
                 + " localYaw=" + localYaw.ToString("F1")
                 + " → world=" + outpost.transform.TransformPoint(local));
        }

        /// <summary>Outpost monument (peaceful compound), any map seed/size.</summary>
        private static MonumentInfo FindOutpostMonument()
        {
            if (TerrainMeta.Path == null || TerrainMeta.Path.Monuments == null)
                return null;

            MonumentInfo best = null;
            foreach (MonumentInfo m in TerrainMeta.Path.Monuments)
            {
                if (m == null || m.transform == null)
                    continue;

                string name = m.name ?? string.Empty;
                string goName = m.gameObject != null ? (m.gameObject.name ?? string.Empty) : string.Empty;
                string phrase = m.displayPhrase != null ? (m.displayPhrase.english ?? string.Empty) : string.Empty;
                string blob = name + "|" + goName + "|" + phrase;

                // Never match Bandit Camp.
                if (blob.IndexOf("bandit", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                bool isOutpost =
                    phrase.IndexOf("Outpost", StringComparison.OrdinalIgnoreCase) >= 0
                    || phrase.IndexOf("Форпост", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("compound", StringComparison.OrdinalIgnoreCase) >= 0
                    || goName.IndexOf("compound", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isOutpost)
                    continue;

                // Prefer the monument that actually looks like the safe-zone compound.
                if (best == null)
                    best = m;
                else if (m.IsSafeZone && !best.IsSafeZone)
                    best = m;
            }

            return best;
        }

        /// <summary>
        /// Outpost Extra/Farming NPC (`npcvendingmachine_farming`). Requires Outpost (or
        /// Components+Weapons cluster) — never grabs a random farming machine on the map.
        /// </summary>
        private NPCVendingMachine FindOutpostFarmingVendor()
        {
            MonumentInfo outpost = FindOutpostMonument();
            if (outpost != null)
            {
                // compound.prefab root ≠ courtyard. Match farming to Extra1 wall slot.
                Vector3 slotPos;
                float slotYaw;
                if (TryResolveFarmSlot(outpost, out slotPos, out slotYaw))
                {
                    NPCVendingMachine atSlot = FindFarmingNear(slotPos, 8f, null);
                    if (atSlot != null)
                        return atSlot;
                }

                // Cluster (Components+Weapons) sits in the courtyard — Extra1 is nearby.
                Vector3 cluster;
                if (TryFindOutpostVendorCluster(out cluster))
                {
                    NPCVendingMachine nearCluster = FindFarmingNear(cluster, 90f, null);
                    if (nearCluster != null)
                        return nearCluster;
                }
            }
            else
            {
                Vector3 cluster;
                if (TryFindOutpostVendorCluster(out cluster))
                {
                    NPCVendingMachine nearCluster = FindFarmingNear(cluster, 90f, null);
                    if (nearCluster != null)
                    {
                        Puts("Газява: Outpost via Components/Weapons cluster @ " + cluster
                             + " → farming @ " + nearCluster.transform.position);
                        return nearCluster;
                    }
                }
            }

            return null;
        }

        /// <summary>Farming NPC near a point / inside Outpost bounds.</summary>
        private static NPCVendingMachine FindFarmingNear(Vector3 center, float maxDist, MonumentInfo outpost)
        {
            NPCVendingMachine best = null;
            float bestDist = float.MaxValue;

            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed || !IsFarmingPrefab(vm))
                    continue;

                Vector3 p = vm.transform.position;
                // Distance is mandatory — MonumentInfo.IsInBounds can be huge/wrong on some builds.
                float d = Vector3.Distance(p, center);
                if (d > maxDist)
                    continue;

                if (d < bestDist)
                {
                    bestDist = d;
                    best = vm;
                }
            }

            return best;
        }

        /// <summary>
        /// Outpost plaza always has Components + Weapons NPC vendors close together.
        /// Works when MonumentInfo naming does not contain compound/Outpost.
        /// </summary>
        private static bool TryFindOutpostVendorCluster(out Vector3 center)
        {
            center = Vector3.zero;
            List<NPCVendingMachine> components = new List<NPCVendingMachine>();
            List<NPCVendingMachine> weapons = new List<NPCVendingMachine>();

            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed)
                    continue;
                string prefab = vm.ShortPrefabName ?? string.Empty;
                if (prefab.IndexOf("components", StringComparison.OrdinalIgnoreCase) >= 0)
                    components.Add(vm);
                else if (prefab.IndexOf("weapons", StringComparison.OrdinalIgnoreCase) >= 0)
                    weapons.Add(vm);
            }

            float best = float.MaxValue;
            Vector3 bestCenter = Vector3.zero;
            bool found = false;

            for (int i = 0; i < components.Count; i++)
            {
                Vector3 c = components[i].transform.position;
                for (int j = 0; j < weapons.Count; j++)
                {
                    Vector3 w = weapons[j].transform.position;
                    float d = Vector3.Distance(c, w);
                    if (d > 80f || d >= best)
                        continue;
                    best = d;
                    bestCenter = (c + w) * 0.5f;
                    found = true;
                }
            }

            if (!found)
                return false;
            center = bestCenter;
            return true;
        }

        private static bool IsFarmingPrefab(NPCVendingMachine vm)
        {
            if (vm == null)
                return false;
            string prefab = vm.ShortPrefabName ?? string.Empty;
            return prefab.IndexOf("farming", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HardenShop(NPCVendingMachine vm, bool log)
        {
            if (vm == null || vm.IsDestroyed)
                return;

            // Prevent InstallFromVendingOrders from restoring Components catalog.
            try { vm.vendingOrders = null; } catch { /* ignore */ }
            try { vm.CancelInvoke(vm.InstallFromVendingOrders); } catch { /* ignore */ }
            try { vm.CancelInvoke("InstallFromVendingOrders"); } catch { /* ignore */ }
            try { vm.CancelInvoke("HourCheck"); } catch { /* ignore */ }

            // Keep Phrase non-null (Save→GetTranslationToken NRE). Harmony forces the network token
            // to ShopTitle; also mirror into Phrase/shopName for map marker + consistency.
            string title = ShopTitle;
            vm.IsLocalized = false;
            vm.shopName = title;
            try
            {
                if (vm.Phrase != null)
                {
                    vm.Phrase.token = title;
                    vm.Phrase.english = title;
                }
            }
            catch { /* ignore */ }

            ApplyOffers(vm);
            Restock(vm);

            try
            {
                vm.RefreshSellOrderStockLevel();
                vm.UpdateMapMarker();
                vm.SendNetworkUpdateImmediate();
            }
            catch { /* ignore */ }

            if (log)
            {
                int cap = vm.inventory != null ? vm.inventory.capacity : -1;
                Puts("Газява hardened orders=" + (vm.sellOrders?.sellOrders?.Count ?? 0)
                     + " invCap=" + cap
                     + " currency=Кришка");
            }
        }

        /// <summary>Kill only CreateEntity Components-prefab clones. Never destroy monument farming.</summary>
        private void DespawnSpawnedClones()
        {
            List<NPCVendingMachine> kill = new List<NPCVendingMachine>();
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed)
                    continue;
                if (IsFarmingPrefab(vm))
                    continue;
                if (!IsOurShop(vm))
                    continue;
                kill.Add(vm);
            }

            for (int i = 0; i < kill.Count; i++)
            {
                try { kill[i].Kill(); } catch { /* ignore */ }
            }

            _shop = null;
        }

        private void ApplyOffers(NPCVendingMachine vm)
        {
            if (vm.sellOrders == null)
                vm.sellOrders = new ProtoBuf.VendingMachine.SellOrderContainer();
            if (vm.sellOrders.sellOrders == null)
                vm.sellOrders.sellOrders = new List<ProtoBuf.VendingMachine.SellOrder>();
            vm.sellOrders.sellOrders.Clear();

            for (int i = 0; i < _config.Offers.Count; i++)
            {
                Offer o = _config.Offers[i];
                if (o == null || string.IsNullOrEmpty(o.SellShortname))
                    continue;

                ItemDefinition sell = ItemManager.FindItemDefinition(o.SellShortname);
                ItemDefinition cur = ItemManager.FindItemDefinition(
                    string.IsNullOrEmpty(o.CurrencyShortname) ? CapShortname : o.CurrencyShortname);
                if (sell == null || cur == null)
                {
                    PrintWarning("Offer skip — missing item: " + o.SellShortname + " / " + o.CurrencyShortname);
                    continue;
                }

                int sellAmt = Math.Max(1, o.SellAmount);
                int curAmt = Math.Max(1, o.CurrencyAmount);
                byte bp = o.BpState;
                ulong sellSkin = o.SellSkinId;
                ulong costSkin = o.CurrencySkinId != 0UL ? o.CurrencySkinId : CapSkinId;

                try
                {
                    vm.AddSellOrder(sell.itemid, sellAmt, cur.itemid, curAmt, bp, sellSkin, costSkin);
                }
                catch (Exception ex)
                {
                    try
                    {
                        vm.AddSellOrder(sell.itemid, sellAmt, cur.itemid, curAmt, bp);
                        // Fallback without skins — still glue as currency.
                        if (vm.sellOrders?.sellOrders != null && vm.sellOrders.sellOrders.Count > 0)
                        {
                            var so = vm.sellOrders.sellOrders[vm.sellOrders.sellOrders.Count - 1];
                            if (so != null)
                            {
                                so.costSkinId = costSkin;
                                so.sellSkinId = sellSkin;
                            }
                        }
                    }
                    catch (Exception ex2)
                    {
                        PrintWarning("AddSellOrder failed for " + o.SellShortname + ": " + ex.Message + " / " + ex2.Message);
                    }
                }
            }
        }

        private void Restock(NPCVendingMachine vm)
        {
            if (vm?.inventory == null)
                return;

            bool wasActive = vm.transactionActive;
            vm.transactionActive = true;
            try
            {
                for (int i = vm.inventory.itemList.Count - 1; i >= 0; i--)
                {
                    Item it = vm.inventory.itemList[i];
                    if (it == null) continue;
                    it.RemoveFromContainer();
                    it.Remove();
                }

                for (int i = 0; i < _config.Offers.Count; i++)
                {
                    Offer o = _config.Offers[i];
                    if (o == null)
                        continue;
                    if (o.BpState == 1 || o.BpState == 3)
                        continue;

                    ItemDefinition def = ItemManager.FindItemDefinition(o.SellShortname);
                    if (def == null)
                        continue;

                    int stock = Math.Max(1, o.Stock);
                    Item stack = ItemManager.Create(def, stock, o.SellSkinId);
                    if (stack != null && !stack.MoveToContainer(vm.inventory))
                        stack.Remove();
                }
            }
            finally
            {
                vm.transactionActive = wasActive;
            }

            if (vm.sellOrders?.sellOrders == null)
                return;

            for (int i = 0; i < vm.sellOrders.sellOrders.Count && i < _config.Offers.Count; i++)
            {
                Offer o = _config.Offers[i];
                ProtoBuf.VendingMachine.SellOrder so = vm.sellOrders.sellOrders[i];
                if (o == null || so == null)
                    continue;
                if (o.BpState == 1 || o.BpState == 3)
                    so.inStock = Math.Max(1, o.Stock);
            }

            try { vm.RefreshSellOrderStockLevel(); } catch { /* ignore */ }

            for (int i = 0; i < vm.sellOrders.sellOrders.Count && i < _config.Offers.Count; i++)
            {
                Offer o = _config.Offers[i];
                ProtoBuf.VendingMachine.SellOrder so = vm.sellOrders.sellOrders[i];
                if (o == null || so == null)
                    continue;
                if (o.BpState == 1 || o.BpState == 3)
                    so.inStock = Math.Max(1, o.Stock);
            }
        }
    }
}
