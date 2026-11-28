using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Farm Blueprint Flux", "FarmKibitka", "1.5.1")]
    [Description("Page/book via /bpup + AutoCombine; optional Craft Menu at WB for UI recipes. Keep RegisterServerCraftRecipes=false.")]
    public class FarmBlueprintFlux : RustPlugin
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
            /// <summary>Auto-convert every PagesPerBook pages in inventory into 1 book (/bpup backup).</summary>
            public bool AutoCombinePages = true;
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
            cmd.AddChatCommand("bpup", this, nameof(CmdUpgrade));
            cmd.AddChatCommand("bpbook", this, nameof(CmdUpgrade));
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
            Puts("FarmBlueprintFlux v1.5.1: use /bpup or autoCombine (" + _config.AutoCombinePages
                + ") — vanilla craft UI cannot show server-added BP recipes; fragment→"
                + _config.FragmentScrapYield + " scrap");
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (!_config.Enabled || !_config.AllowPageToBookUpgrade || player == null || _bookDef == null)
                return;
            NextTick(() => UnlockBookForPlayer(player));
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
                player.ChatMessage("Авто: " + made + "× Blueprint Book з " + (made * _config.PagesPerBook) + " page. Також /bpup.");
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
