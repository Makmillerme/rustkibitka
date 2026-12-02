using System;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Blueprint Flux", "Hazyava", "1.6.8")]
    [Description("Page→book at Outpost Components vendor (10 page = 1 book). Keep RegisterServerCraftRecipes=false.")]
    public class BlueprintFlux : RustPlugin
    {
        private const string ShortFragment = "blueprintfragment";
        private const string ShortPage = "blueprintpage";
        private const string ShortBook = "blueprintbook";

        private Configuration _config;
        private ItemDefinition _fragDef;
        private ItemDefinition _pageDef;
        private ItemDefinition _bookDef;
        private ItemDefinition _scrapDef;
        private ItemCategory _bookCategoryVanilla = ItemCategory.Component;
        private ItemCategory _pageCategoryVanilla = ItemCategory.Component;

        private class Configuration
        {
            public bool Enabled = true;
            public int PagesPerBook = 10;
            public int FragmentsPerPage = 10;
            public float SafezoneRecyclerEfficiency = 0.5f;
            public float RadtownRecyclerEfficiency = 0.7f;
            public bool AllowPageToBookUpgrade = true;
            public bool AllowRecyclerBreakdown = true;
            /// <summary>Flat scrap per Blueprint Fragment (small).</summary>
            public int FragmentScrapYield = 20;
            /// <summary>Attempt vanilla craft recipes (client UI usually hides them — keep false).</summary>
            public bool CraftInResourcesCategory = false;
            public bool CraftInMiscCategory = false;
            public bool AllowFragmentToPageCraft = false;
            /// <summary>Never enable — vanilla client craft UI hides server ItemBlueprints. Use Craft Menu for WB UI.</summary>
            public bool RegisterServerCraftRecipes = false;
            /// <summary>Auto-convert pages in inventory (/bpup backup). Prefer Bandit vending when enabled.</summary>
            public bool AutoCombinePages = false;

            /// <summary>Add 10× blueprintpage → 1× blueprintbook to the Outpost Components NPC shop.</summary>
            public bool BanditCampPageBookOffer = true;
            /// <summary>Substring match on shopName (case-insensitive). Default: Outpost "Components".</summary>
            public string BanditShopNameContains = "Components";
            /// <summary>How many books to keep stocked in the machine inventory.</summary>
            public int BanditBookStock = 40;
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

            if (_config.PagesPerBook < 1) _config.PagesPerBook = 10;
            if (_config.FragmentsPerPage < 1) _config.FragmentsPerPage = 10;
            if (_config.SafezoneRecyclerEfficiency <= 0f) _config.SafezoneRecyclerEfficiency = 0.5f;
            if (_config.RadtownRecyclerEfficiency <= 0f) _config.RadtownRecyclerEfficiency = 0.7f;
            // Migrate pre-1.2.0 defaults (40%/60%) to new 50%/70%.
            if (Mathf.Approximately(_config.SafezoneRecyclerEfficiency, 0.4f))
                _config.SafezoneRecyclerEfficiency = 0.5f;
            if (Mathf.Approximately(_config.RadtownRecyclerEfficiency, 0.6f))
                _config.RadtownRecyclerEfficiency = 0.7f;
            if (_config.FragmentScrapYield < 1) _config.FragmentScrapYield = 20;
            if (_config.BanditBookStock < 1) _config.BanditBookStock = 40;
            // Force Outpost Components only (strip legacy Bandit multi-shop targets).
            _config.BanditShopNameContains = "Components";
            // Vanilla craft menu is client-driven — server recipes for blueprint* do not appear in UI.
            _config.CraftInMiscCategory = false;
            _config.CraftInResourcesCategory = false;
            _config.AllowFragmentToPageCraft = false;
            _config.RegisterServerCraftRecipes = false;
            SaveConfig();
        }

        private void Unload()
        {
            if (_bookDef != null)
                _bookDef.category = _bookCategoryVanilla;
            if (_pageDef != null)
                _pageDef.category = _pageCategoryVanilla;
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            // Page→book UX is Outpost Components vending only (/bpup removed).
            cmd.AddConsoleCommand("farm.bpflux.regen", this, nameof(CmdRegenBanditShops));
            cmd.AddConsoleCommand("farm.bpflux.shops", this, nameof(CmdListBanditShops));
        }

        private void OnServerInitialized()
        {
            _fragDef = ItemManager.FindItemDefinition(ShortFragment);
            _pageDef = ItemManager.FindItemDefinition(ShortPage);
            _bookDef = ItemManager.FindItemDefinition(ShortBook);
            _scrapDef = ItemManager.FindItemDefinition("scrap");

            if (_fragDef == null || _pageDef == null || _bookDef == null)
            {
                PrintError("Blueprint items missing — plugin idle.");
                _config.Enabled = false;
                return;
            }

            _bookCategoryVanilla = _bookDef.category;
            _pageCategoryVanilla = _pageDef.category;
            TryAttachPageUpgradeMod();
            if (_config.RegisterServerCraftRecipes || _config.CraftInResourcesCategory)
                TryEnableBlueprintCrafts();
            UnlockBookForOnlinePlayers();
            timer.Once(3f, () => RegenerateAllBanditShops(true));
            timer.Every(60f, () => RegenerateAllBanditShops(false));
            Puts("BlueprintFlux v1.6.8: shopOffer=" + _config.BanditCampPageBookOffer
                + " (Outpost Components 10 page→1 book); autoCombine=" + _config.AutoCombinePages
                + "; fragment→" + _config.FragmentScrapYield + " scrap");
        }

        private void OnEntitySpawned(NPCVendingMachine vending)
        {
            if (!_config.Enabled || !_config.BanditCampPageBookOffer || vending == null)
                return;
            NextTick(() => RegenerateBanditShop(vending, false));
        }

        /// <summary>Before UI opens — keep Components offer fresh; strip leftovers from other shops.</summary>
        private object OnVendingShopOpen(VendingMachine machine, BasePlayer player)
        {
            NPCVendingMachine npc = machine as NPCVendingMachine;
            if (npc == null)
                return null;
            if (IsTargetBanditShop(npc))
                RegenerateBanditShop(npc, false);
            else
                StripPageBookOffer(npc, false);
            return null;
        }

        private void OnVendingShopOpened(VendingMachine machine, BasePlayer player)
        {
            NPCVendingMachine npc = machine as NPCVendingMachine;
            if (npc == null || player == null || !IsTargetBanditShop(npc))
                return;
            // NextTick: InstallFromVendingOrders can finish after open; re-push orders to client.
            NextTick(() =>
            {
                if (npc == null || npc.IsDestroyed || player == null || !player.IsConnected)
                    return;
                RegenerateBanditShop(npc, true);
                try
                {
                    npc.SendSellOrders(player);
                    npc.ClientRPC(RpcTarget.Player("RefreshVendingMachineScreen", player));
                }
                catch
                {
                    try { npc.SendNetworkUpdateImmediate(); }
                    catch { /* ignore */ }
                }
            });
        }

        private void CmdRegenBanditShops(ConsoleSystem.Arg arg)
        {
            if (arg != null && arg.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            int n = RegenerateAllBanditShops(true);
            string msg = "Regenerated Outpost Components page→book shops: " + n;
            Puts(msg);
            arg?.ReplyWith(msg);
        }

        private void CmdListBanditShops(ConsoleSystem.Arg arg)
        {
            if (arg != null && arg.Connection != null && arg.Connection.authLevel < 1)
            {
                arg.ReplyWith("denied");
                return;
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int i = 0;
            foreach (NPCVendingMachine vm in BaseNetworkable.serverEntities.OfType<NPCVendingMachine>())
            {
                if (vm == null || vm.IsDestroyed)
                    continue;
                string shop = vm.shopName ?? "?";
                int orders = vm.sellOrders?.sellOrders?.Count ?? 0;
                bool match = IsTargetBanditShop(vm);
                bool hasBook = HasPageBookSellOrder(vm);
                i++;
                int bookStock = CountBooksInShop(vm);
                int bookSlots = vm.inventory != null ? vm.inventory.itemList.Count : -1;
                int bookInStockOrder = GetBookOrderInStock(vm);
                sb.Append(i).Append(". '").Append(shop).Append("' type=")
                    .Append(vm.GetType().Name)
                    .Append(" orders=").Append(orders)
                    .Append(" match=").Append(match)
                    .Append(" hasBook=").Append(hasBook)
                    .Append(" invBooks=").Append(bookStock)
                    .Append(" orderStock=").Append(bookInStockOrder)
                    .Append(" slots=").Append(bookSlots)
                    .Append('/').Append(vm.inventory != null ? vm.inventory.capacity : -1)
                    .Append(" @ ").Append(vm.transform.position);
                if (match || hasBook)
                {
                    sb.Append(" ids=");
                    if (vm.sellOrders?.sellOrders != null)
                    {
                        for (int o = 0; o < vm.sellOrders.sellOrders.Count; o++)
                        {
                            var so = vm.sellOrders.sellOrders[o];
                            if (so == null) continue;
                            sb.Append('[').Append(so.itemToSellID).Append('x').Append(so.itemToSellAmount)
                                .Append('/').Append(so.currencyID).Append('x').Append(so.currencyAmountPerItem)
                                .Append(" stock=").Append(so.inStock).Append(']');
                        }
                    }
                }
                sb.AppendLine();
            }

            string msg = sb.Length > 0 ? sb.ToString() : "no NPC shops found";
            Puts(msg);
            arg?.ReplyWith(msg);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (!_config.Enabled || !_config.AllowPageToBookUpgrade || player == null || _bookDef == null)
                return;
            NextTick(() => UnlockBookForPlayer(player));
        }

        /// <summary>Outpost Components: rebuild vanilla orders, then put 10 page → 1 book first.</summary>
        private bool IsTargetBanditShop(NPCVendingMachine vm)
        {
            if (vm == null)
                return false;
            string shop = vm.shopName ?? string.Empty;
            string needle = (_config.BanditShopNameContains ?? "Components").Trim();
            if (needle.Length == 0)
                needle = "Components";
            return shop.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private int RegenerateAllBanditShops(bool log)
        {
            if (!_config.Enabled || !_config.BanditCampPageBookOffer || _bookDef == null || _pageDef == null)
                return 0;

            int n = 0;
            foreach (NPCVendingMachine vm in BaseNetworkable.serverEntities.OfType<NPCVendingMachine>())
            {
                if (vm == null || vm.IsDestroyed)
                    continue;
                if (IsTargetBanditShop(vm))
                {
                    if (RegenerateBanditShop(vm, log))
                        n++;
                }
                else
                {
                    StripPageBookOffer(vm, log);
                }
            }

            if (log)
                Puts("Components shop regen done: " + n + " machine(s).");
            return n;
        }

        /// <summary>Remove leftover page→book rows from non-target shops and restore vanilla orders.</summary>
        private void StripPageBookOffer(NPCVendingMachine vm, bool log)
        {
            if (vm == null || vm.IsDestroyed || _bookDef == null)
                return;
            // Never touch custom shops (e.g. Газява) — only strip our page→book sell row.
            string shop = vm.shopName ?? string.Empty;
            if (shop.IndexOf("Газява", StringComparison.OrdinalIgnoreCase) >= 0
                || shop.IndexOf("Hazyava", StringComparison.OrdinalIgnoreCase) >= 0)
                return;
            // Inventory books alone are NOT our offer (Hazyava stocks books for scrap/caps).
            if (!HasPageBookSellOrder(vm))
                return;

            try
            {
                if (vm.vendingOrders != null)
                    vm.InstallFromVendingOrders();
            }
            catch (Exception ex)
            {
                PrintWarning("Strip InstallFromVendingOrders '" + shop + "': " + ex.Message);
            }

            ClearBooksFromInventory(vm);
            try
            {
                vm.RefreshSellOrderStockLevel();
                vm.UpdateMapMarker();
                vm.SendNetworkUpdate();
            }
            catch { /* ignore */ }

            if (log)
                Puts("Stripped page→book from '" + shop + "' @ " + vm.transform.position);
        }

        private void ClearBooksFromInventory(NPCVendingMachine vm)
        {
            if (vm?.inventory == null || _bookDef == null)
                return;

            bool wasActive = vm.transactionActive;
            vm.transactionActive = true;
            try
            {
                for (int i = vm.inventory.itemList.Count - 1; i >= 0; i--)
                {
                    Item it = vm.inventory.itemList[i];
                    if (it?.info == null || it.info.itemid != _bookDef.itemid)
                        continue;
                    it.RemoveFromContainer();
                    it.Remove();
                }
            }
            finally
            {
                vm.transactionActive = wasActive;
            }
        }

        private bool RegenerateBanditShop(NPCVendingMachine vm, bool log)
        {
            if (vm == null || vm.IsDestroyed || _bookDef == null || _pageDef == null)
                return false;
            if (!IsTargetBanditShop(vm))
                return false;

            string shop = vm.shopName ?? string.Empty;

            // 1) Rebuild vanilla profile (like crate loot refresh).
            try
            {
                if (vm.vendingOrders != null)
                    vm.InstallFromVendingOrders();
            }
            catch (Exception ex)
            {
                PrintWarning("InstallFromVendingOrders '" + shop + "': " + ex.Message);
            }

            // 2) Stop further vanilla refreshes from wiping the custom row.
            try { vm.CancelInvoke(vm.InstallFromVendingOrders); } catch { /* ignore */ }
            try { vm.CancelInvoke("InstallFromVendingOrders"); } catch { /* ignore */ }

            // 3) Ensure page→book exists at index 0 (top of Components list).
            if (!EnsurePageBookSellOrderFirst(vm))
                return false;

            RestockBooks(vm);
            try
            {
                vm.RefreshSellOrderStockLevel();
                vm.UpdateMapMarker();
                vm.SendNetworkUpdate();
            }
            catch { /* ignore */ }

            if (log)
            {
                Puts("Regenerated '" + shop + "' (" + vm.GetType().Name + ") orders="
                     + (vm.sellOrders?.sellOrders?.Count ?? 0)
                     + " hasBook=" + HasPageBookSellOrder(vm)
                     + " @ " + vm.transform.position);
            }

            return true;
        }

        private bool EnsurePageBookSellOrderFirst(NPCVendingMachine vm)
        {
            if (vm == null || _bookDef == null || _pageDef == null)
                return false;

            if (vm.sellOrders == null)
                vm.sellOrders = new ProtoBuf.VendingMachine.SellOrderContainer();
            if (vm.sellOrders.sellOrders == null)
                vm.sellOrders.sellOrders = new List<ProtoBuf.VendingMachine.SellOrder>();

            List<ProtoBuf.VendingMachine.SellOrder> list = vm.sellOrders.sellOrders;

            // Drop any existing page→book rows (we'll re-insert at top).
            for (int i = list.Count - 1; i >= 0; i--)
            {
                ProtoBuf.VendingMachine.SellOrder o = list[i];
                if (o == null)
                    continue;
                if (o.itemToSellID == _bookDef.itemid && o.currencyID == _pageDef.itemid)
                    list.RemoveAt(i);
            }

            ProtoBuf.VendingMachine.SellOrder bookOrder = new ProtoBuf.VendingMachine.SellOrder
            {
                itemToSellID = _bookDef.itemid,
                itemToSellAmount = 1,
                currencyID = _pageDef.itemid,
                currencyAmountPerItem = _config.PagesPerBook,
                currencyIsBP = false,
                itemToSellIsBP = false,
                inStock = 0
            };
            list.Insert(0, bookOrder);
            return true;
        }

        private bool AddPageBookSellOrder(NPCVendingMachine vm)
        {
            return EnsurePageBookSellOrderFirst(vm);
        }

        private bool HasPageBookSellOrder(NPCVendingMachine vm)
        {
            if (vm?.sellOrders?.sellOrders == null || _bookDef == null || _pageDef == null)
                return false;

            for (int i = 0; i < vm.sellOrders.sellOrders.Count; i++)
            {
                ProtoBuf.VendingMachine.SellOrder o = vm.sellOrders.sellOrders[i];
                if (o == null)
                    continue;
                if (o.itemToSellID == _bookDef.itemid
                    && o.itemToSellAmount == 1
                    && o.currencyID == _pageDef.itemid
                    && o.currencyAmountPerItem == _config.PagesPerBook)
                    return true;
            }

            return false;
        }

        private int CountBooksInShop(NPCVendingMachine vm)
        {
            if (vm?.inventory == null || _bookDef == null)
                return 0;
            int have = 0;
            for (int i = 0; i < vm.inventory.itemList.Count; i++)
            {
                Item it = vm.inventory.itemList[i];
                if (it?.info != null && it.info.itemid == _bookDef.itemid)
                    have += it.amount;
            }
            return have;
        }

        private int GetBookOrderInStock(NPCVendingMachine vm)
        {
            if (vm?.sellOrders?.sellOrders == null || _bookDef == null || _pageDef == null)
                return -1;
            for (int i = 0; i < vm.sellOrders.sellOrders.Count; i++)
            {
                ProtoBuf.VendingMachine.SellOrder o = vm.sellOrders.sellOrders[i];
                if (o == null)
                    continue;
                if (o.itemToSellID == _bookDef.itemid && o.currencyID == _pageDef.itemid)
                    return o.inStock;
            }
            return -1;
        }

        /// <summary>Free a slot when the shop inventory is full.</summary>
        private void EnsureInventorySpaceForBooks(NPCVendingMachine vm)
        {
            if (vm?.inventory == null || _bookDef == null)
                return;
            if (CountBooksInShop(vm) > 0)
                return;
            if (vm.inventory.itemList.Count < vm.inventory.capacity)
                return;

            // Prefer removing a scrap stack to make room for books.
            for (int i = vm.inventory.itemList.Count - 1; i >= 0; i--)
            {
                Item it = vm.inventory.itemList[i];
                if (it?.info == null)
                    continue;
                if (_scrapDef != null && it.info.itemid == _scrapDef.itemid)
                {
                    it.RemoveFromContainer();
                    it.Remove();
                    return;
                }
            }

            // Last resort: remove any non-book stack.
            for (int i = vm.inventory.itemList.Count - 1; i >= 0; i--)
            {
                Item it = vm.inventory.itemList[i];
                if (it?.info == null || it.info.itemid == _bookDef.itemid)
                    continue;
                it.RemoveFromContainer();
                it.Remove();
                return;
            }
        }

        private void RestockBooks(NPCVendingMachine vm)
        {
            if (vm?.inventory == null || _bookDef == null)
                return;

            EnsureInventorySpaceForBooks(vm);

            int have = CountBooksInShop(vm);
            int need = _config.BanditBookStock - have;
            if (need <= 0)
                return;

            bool wasActive = vm.transactionActive;
            vm.transactionActive = true;
            try
            {
                // Keep freeing scrap slots until books fit or no scrap left.
                for (int attempt = 0; attempt < 8 && CountBooksInShop(vm) < _config.BanditBookStock; attempt++)
                {
                    int stillNeed = _config.BanditBookStock - CountBooksInShop(vm);
                    Item stack = ItemManager.Create(_bookDef, stillNeed);
                    if (stack == null)
                        return;
                    if (stack.MoveToContainer(vm.inventory))
                        break;

                    stack.Remove();
                    EnsureInventorySpaceForBooks(vm);
                    Item one = ItemManager.Create(_bookDef, 1);
                    if (one == null)
                        break;
                    if (!one.MoveToContainer(vm.inventory))
                    {
                        one.Remove();
                        break;
                    }
                }
            }
            finally
            {
                vm.transactionActive = wasActive;
            }
        }

        /// <summary>
        /// Attach ItemModUpgrade page→book (same fields as fragment→page).
        /// Note: the inventory "Покращити" button is drawn by the client from its local
        /// ItemDefinition — a server plugin cannot add that button. Server mod still
        /// handles ServerCommand if a client sends upgrade; UI paths: craft + /bpup.
        /// </summary>
        private void TryAttachPageUpgradeMod()
        {
            if (!_config.AllowPageToBookUpgrade)
                return;

            try
            {
                ItemModUpgrade fragUpgrade = _fragDef.GetComponent<ItemModUpgrade>();
                ItemModUpgrade pageUpgrade = _pageDef.GetComponent<ItemModUpgrade>();
                if (pageUpgrade == null && _pageDef.gameObject != null)
                    pageUpgrade = _pageDef.gameObject.AddComponent<ItemModUpgrade>();

                if (pageUpgrade == null)
                {
                    PrintWarning("Could not create ItemModUpgrade on page — use craft or /bpup.");
                    return;
                }

                // Copy VFX refs from fragment upgrade when available.
                if (fragUpgrade != null)
                {
                    pageUpgrade.successEffect = fragUpgrade.successEffect;
                    pageUpgrade.failEffect = fragUpgrade.failEffect;
                }

                pageUpgrade.numForUpgrade = _config.PagesPerBook;
                pageUpgrade.upgradedItem = _bookDef;
                pageUpgrade.numUpgradedItem = 1;
                pageUpgrade.upgradeSuccessChance = 1f;
                pageUpgrade.numToLoseOnFail = 0;

                EnsureItemModListed(_pageDef, pageUpgrade);
                Puts("Page→book ItemModUpgrade ready (server). Craft menu + /bpup for UI.");
            }
            catch (Exception ex)
            {
                PrintWarning("Could not attach ItemModUpgrade: " + ex.Message + " — use craft or /bpup.");
            }
        }

        private static void EnsureItemModListed(ItemDefinition def, ItemMod mod)
        {
            if (def == null || mod == null)
                return;

            ItemMod[] existing = def.itemMods;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    if (existing[i] == mod)
                        return;
                }
            }

            int len = existing?.Length ?? 0;
            var next = new ItemMod[len + 1];
            if (len > 0)
                Array.Copy(existing, next, len);
            next[len] = mod;
            def.itemMods = next;
        }

        /// <summary>Craft under Resources: 10 frag→page, 10 page→book.</summary>
        private void TryEnableBlueprintCrafts()
        {
            if (!_config.AllowPageToBookUpgrade)
                return;

            if (_config.CraftInResourcesCategory)
            {
                if (_pageDef != null) _pageDef.category = ItemCategory.Resources;
                if (_bookDef != null) _bookDef.category = ItemCategory.Resources;
            }

            if (_config.AllowFragmentToPageCraft && _fragDef != null && _pageDef != null)
            {
                if (SetupCraftRecipe(_pageDef, _fragDef, _config.FragmentsPerPage))
                    Puts("Craft unlocked: " + _config.FragmentsPerPage + " fragment → 1 page (category=" + _pageDef.category + ").");
            }

            if (_pageDef != null && _bookDef != null)
            {
                if (SetupCraftRecipe(_bookDef, _pageDef, _config.PagesPerBook))
                    Puts("Craft unlocked: " + _config.PagesPerBook + " page → 1 book (category=" + _bookDef.category + ").");
            }
        }

        private bool SetupCraftRecipe(ItemDefinition resultDef, ItemDefinition ingredientDef, int ingredientAmount)
        {
            if (resultDef == null || ingredientDef == null || ingredientAmount < 1)
                return false;

            try
            {
                ItemBlueprint bp = resultDef.Blueprint;
                if (bp == null)
                    bp = resultDef.GetComponent<ItemBlueprint>();
                if (bp == null && resultDef.gameObject != null)
                    bp = resultDef.gameObject.AddComponent<ItemBlueprint>();
                if (bp == null)
                {
                    PrintWarning("No ItemBlueprint on " + resultDef.shortname);
                    return false;
                }

                bp.userCraftable = true;
                bp.defaultBlueprint = true;
                bp.isResearchable = false;
                bp.workbenchLevelRequired = 0;
                bp.amountToCreate = 1;
                bp.time = 1f;
                if (bp.ingredients == null)
                    bp.ingredients = new List<ItemAmount>();
                else
                    bp.ingredients.Clear();
                bp.ingredients.Add(new ItemAmount(ingredientDef, ingredientAmount));

                try
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    typeof(ItemBlueprint).GetField("_targetItem", flags)?.SetValue(bp, resultDef);

                    var mapField = typeof(ItemManager).GetField("itemToBlueprint",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (mapField?.GetValue(null) is System.Collections.IDictionary map)
                        map[resultDef] = bp;

                    var ingMapField = typeof(ItemManager).GetField("ingredientToBlueprints",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (ingMapField?.GetValue(null) is System.Collections.IDictionary ingMap)
                    {
                        List<ItemBlueprint> list;
                        if (ingMap.Contains(ingredientDef))
                            list = ingMap[ingredientDef] as List<ItemBlueprint> ?? new List<ItemBlueprint>();
                        else
                            list = new List<ItemBlueprint>();
                        if (!list.Contains(bp))
                            list.Add(bp);
                        ingMap[ingredientDef] = list;
                    }
                }
                catch
                {
                    // non-fatal
                }

                if (ItemManager.bpList != null && !ItemManager.bpList.Contains(bp))
                    ItemManager.bpList.Add(bp);

                EnsureDefaultBlueprint(resultDef.itemid);
                return true;
            }
            catch (Exception ex)
            {
                PrintWarning("SetupCraftRecipe " + resultDef.shortname + ": " + ex.Message);
                return false;
            }
        }

        private static void EnsureDefaultBlueprint(int itemId)
        {
            if (ItemManager.defaultBlueprints == null)
                return;
            for (int i = 0; i < ItemManager.defaultBlueprints.Length; i++)
            {
                if (ItemManager.defaultBlueprints[i] == itemId)
                    return;
            }
            var arr = new int[ItemManager.defaultBlueprints.Length + 1];
            Array.Copy(ItemManager.defaultBlueprints, arr, ItemManager.defaultBlueprints.Length);
            arr[arr.Length - 1] = itemId;
            ItemManager.defaultBlueprints = arr;
        }

        private void UnlockBookForOnlinePlayers()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                UnlockBookForPlayer(player);
        }

        private void UnlockBookForPlayer(BasePlayer player)
        {
            if (player == null || player.blueprints == null)
                return;
            try
            {
                if (_pageDef != null) player.blueprints.Unlock(_pageDef);
                if (_bookDef != null) player.blueprints.Unlock(_bookDef);
            }
            catch { /* ignore */ }
        }

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || !_config.AllowPageToBookUpgrade || !_config.AutoCombinePages)
                return;
            if (item?.info == null || item.info.shortname != ShortPage)
                return;

            BasePlayer player = container?.GetOwnerPlayer();
            if (player == null && container != null)
                player = container.playerOwner;
            if (player == null || player.inventory == null)
                return;

            // Defer so stacking finishes first.
            NextTick(() => TryAutoCombinePages(player));
        }

        private void TryAutoCombinePages(BasePlayer player)
        {
            if (player == null || player.inventory == null || _pageDef == null)
                return;

            int made = 0;
            while (player.inventory.GetAmount(_pageDef.itemid) >= _config.PagesPerBook)
            {
                if (!TryUpgradePagesToBook(player))
                    break;
                made++;
                if (made > 50)
                    break;
            }

            if (made > 0)
                player.ChatMessage("Авто: " + made + "× Blueprint Book з " + (made * _config.PagesPerBook) + " page.");
        }

        private void CmdUpgrade(BasePlayer player, string command, string[] args)
        {
            if (!_config.Enabled || !_config.AllowPageToBookUpgrade || player == null)
                return;

            if (!TryUpgradePagesToBook(player))
                player.ChatMessage("Потрібно " + _config.PagesPerBook + " Blueprint Page (середніх).");
            else
                player.ChatMessage("Створено Blueprint Book (великий).");
        }

        /// <summary>Vanilla right-click upgrade path (same action as fragment→page).</summary>
        private object OnItemAction(Item item, string action, BasePlayer player)
        {
            if (!_config.Enabled || !_config.AllowPageToBookUpgrade)
                return null;
            if (player == null || item?.info == null || string.IsNullOrEmpty(action))
                return null;
            if (item.info.shortname != ShortPage)
                return null;

            string a = action.ToLowerInvariant();
            if (a.IndexOf("upgrade", StringComparison.Ordinal) < 0)
                return null;

            if (TryUpgradePagesToBook(player, preferItem: item))
            {
                player.ChatMessage("Створено Blueprint Book (великий).");
                return true;
            }

            player.ChatMessage("Потрібно " + _config.PagesPerBook + " Blueprint Page.");
            return true;
        }

        private bool TryUpgradePagesToBook(BasePlayer player, Item preferItem = null)
        {
            if (player == null || player.inventory == null || _pageDef == null || _bookDef == null)
                return false;

            int need = _config.PagesPerBook;
            int have = player.inventory.GetAmount(_pageDef.itemid);
            if (have < need)
                return false;

            // Prefer consuming from the clicked stack first.
            int left = need;
            if (preferItem != null && preferItem.info == _pageDef && preferItem.amount > 0)
            {
                int take = Mathf.Min(left, preferItem.amount);
                preferItem.amount -= take;
                left -= take;
                if (preferItem.amount <= 0)
                {
                    preferItem.RemoveFromContainer();
                    preferItem.Remove();
                }
                else
                {
                    preferItem.MarkDirty();
                }
            }

            if (left > 0)
            {
                int taken = player.inventory.Take(null, _pageDef.itemid, left);
                if (taken < left)
                {
                    // Refund what we already took from preferItem if Take failed (rare).
                    if (taken > 0)
                        player.GiveItem(ItemManager.Create(_pageDef, taken));
                    return false;
                }
            }

            Item book = ItemManager.Create(_bookDef, 1);
            if (book == null)
                return false;

            player.GiveItem(book);
            return true;
        }

        private static bool IsFluxBlueprint(Item item)
        {
            if (item?.info == null)
                return false;
            string sn = item.info.shortname;
            return sn == ShortFragment || sn == ShortPage || sn == ShortBook;
        }

        private static bool IsRecyclerInventory(ItemContainer container)
        {
            return container != null && container.entityOwner is Recycler;
        }

        /// <summary>
        /// Vanilla blocks BP items from recycler slots.
        /// Allow input (0–5) for players and output (6–11) for recycle results (page/fragment).
        /// </summary>
        private object CanAcceptItem(ItemContainer container, Item item, int targetPos)
        {
            if (!_config.Enabled || !_config.AllowRecyclerBreakdown)
                return null;
            if (!IsFluxBlueprint(item) || !IsRecyclerInventory(container))
                return null;

            return ItemContainer.CanAcceptResult.CanAccept;
        }

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !_config.AllowRecyclerBreakdown || !IsFluxBlueprint(item))
                return null;
            return true;
        }

        private object CanRecycle(Recycler recycler, Item item)
        {
            if (!_config.Enabled || !_config.AllowRecyclerBreakdown || !IsFluxBlueprint(item))
                return null;
            return true;
        }

        private object OnItemRecycle(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !_config.AllowRecyclerBreakdown)
                return null;
            if (recycler == null || item?.info == null)
                return null;

            string sn = item.info.shortname;
            if (sn != ShortFragment && sn != ShortPage && sn != ShortBook)
                return null;

            // Consume 1 input.
            if (item.amount <= 1)
            {
                item.RemoveFromContainer();
                item.Remove();
            }
            else
            {
                item.amount -= 1;
                item.MarkDirty();
            }

            if (sn == ShortFragment)
            {
                int scrapAmount = _config.FragmentScrapYield;
                if (scrapAmount > 0 && _scrapDef != null)
                {
                    Item scrap = ItemManager.Create(_scrapDef, scrapAmount);
                    if (scrap != null && !TryMoveRecyclerOutput(recycler, scrap))
                        scrap.Drop(recycler.transform.position + Vector3.up * 0.5f, Vector3.zero);
                }

                return true;
            }

            float efficiency = GetRecyclerEfficiency(recycler);
            int inputRatio = sn == ShortBook ? _config.PagesPerBook : _config.FragmentsPerPage;
            ItemDefinition outputDef = sn == ShortBook ? _pageDef : _fragDef;
            if (outputDef == null)
                return true;

            int give = RollRecyclerYield(inputRatio, efficiency);
            if (give > 0)
            {
                Item output = ItemManager.Create(outputDef, give);
                if (output != null && !TryMoveRecyclerOutput(recycler, output))
                    output.Drop(recycler.transform.position + Vector3.up * 0.5f, Vector3.zero);
            }

            return true;
        }

        private float GetRecyclerEfficiency(Recycler recycler)
        {
            // Prefer live vanilla stats (FarmRecyclerRates mutates RecyclerConfig → UI + yield).
            try
            {
                float eff, dur;
                recycler.GetRecyclerStats(out eff, out dur);
                if (eff > 0.01f && eff <= 1f)
                    return eff;
            }
            catch
            {
                // fall through
            }

            if (recycler != null && recycler.IsSafezoneRecycler())
                return _config.SafezoneRecyclerEfficiency;
            return _config.RadtownRecyclerEfficiency;
        }

        private static int RollRecyclerYield(int fullAmount, float efficiency)
        {
            float exact = fullAmount * Mathf.Clamp01(efficiency);
            int give = Mathf.FloorToInt(exact);
            float frac = exact - give;
            if (frac > 0f && UnityEngine.Random.value < frac)
                give++;
            return Mathf.Max(0, give);
        }

        private static bool TryMoveRecyclerOutput(Recycler recycler, Item output)
        {
            if (recycler == null || output == null)
                return false;

            ItemContainer inv = recycler.inventory;
            if (inv == null)
                return false;

            // Prefer output slots 6–11 so results do not re-enter the input side.
            for (int slot = 6; slot < inv.capacity && slot < 12; slot++)
            {
                if (output.MoveToContainer(inv, slot))
                    return true;
            }

            try
            {
                var method = recycler.GetType().GetMethod("MoveItemToOutput", new[] { typeof(Item) });
                if (method != null)
                {
                    object result = method.Invoke(recycler, new object[] { output });
                    if (result is bool b && b)
                        return true;
                    if (output.parent == inv)
                        return true;
                }
            }
            catch
            {
                // fall through
            }

            return output.MoveToContainer(inv);
        }
    }
}
