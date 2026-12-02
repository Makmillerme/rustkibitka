using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Shop", "Hazyava", "1.2.2")]
    [Description("Outpost shop Hazyava — gear for Kryzhka Hazyavy (glue skin).")]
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
            // Outpost Extra/Farming slot (seed 12345 / size 3500). Old (55/31/623) was open field.
            public float PosX = 738.68f;
            public float PosY = 25.67f;
            public float PosZ = 479.22f;
            /// <summary>Outpost Extra/Farming row facing.</summary>
            public float Yaw = 225f;
            /// <summary>Lift after ground hit so feet sit on asphalt (not buried / not floating).</summary>
            public float GroundYOffset = 0.02f;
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
            SaveConfig();

            EnsureShop(true);
            string msg = "Газява shop at " + pos + " yaw=" + _config.Yaw.ToString("F1");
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
            SaveConfig();

            EnsureShop(true);
            string msg = "Газява at " + pos + " yaw=" + yaw.ToString("F1") + " (aim of " + player.displayName + ")";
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

        private void EnsureShop(bool log)
        {
            if (!_config.Enabled)
                return;

            DespawnOurShops();
            CleanupStraysNear(new Vector3(_config.PosX, _config.PosY, _config.PosZ), 4f);

            // Trust saved admin placement (exact feet Y / yaw).
            Vector3 pos = new Vector3(_config.PosX, _config.PosY, _config.PosZ);

            Quaternion rot = Quaternion.Euler(0f, _config.Yaw, 0f);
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
            if (log)
            {
                Puts("Газява shop spawned @ " + pos + " yaw=" + _config.Yaw.ToString("F1"));
            }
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

        private void DespawnOurShops()
        {
            List<NPCVendingMachine> kill = new List<NPCVendingMachine>();
            foreach (BaseNetworkable bn in BaseNetworkable.serverEntities)
            {
                NPCVendingMachine vm = bn as NPCVendingMachine;
                if (vm == null || vm.IsDestroyed)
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
