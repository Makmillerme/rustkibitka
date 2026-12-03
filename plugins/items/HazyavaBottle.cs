using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bottle", "Hazyava", "1.2.1")]
    [Description("Газява (skinned healingtea) + лут; кришку видає HazyavaCap.")]
    public class HazyavaBottle : RustPlugin
    {
        private const string PermAdmin = "hazyavabottle.admin";

        [PluginReference] private Plugin HazyavaCap;

        private Configuration _config;
        private readonly Dictionary<ulong, float> _capGrantAt = new Dictionary<ulong, float>();

        private class Configuration
        {
            public bool Enabled = true;

            public string BottleShortname = "healingtea";
            public ulong BottleSkinId = 3847464049UL;
            public string BottleDisplayName = "Газява";

            public bool GiveCapOnDrink = true;
            public int CapsPerBottle = 1;
            public bool BlockRecycler = true;

            public bool InjectLoot = true;

            /// <summary>TEMP test: 100% in target/food crates. Keep false on public VPS.</summary>
            public bool TestGuaranteedLoot = false;

            /// <summary>Only basic + food. Cap every chance at 15% (when TestGuaranteedLoot=false).</summary>
            public float MilitaryChance = 0f;
            public float EliteChance = 0f;
            public float TopChance = 0f;
            /// <summary>Базовий ящик crate_normal_2 (дерев'яний з ременями) — 8%.</summary>
            public float NormalChance = 0.08f;
            /// <summary>Медичний ящик crate_normal_2_medical (червоний хрест) — 12%.</summary>
            public float MedicalChance = 0.12f;
            /// <summary>Food crates (foodbox, crate_normal_2_food) — 15%.</summary>
            public float FoodChance = 0.15f;
            /// <summary>Supermarket loot fridge — 20%.</summary>
            public float FridgeChance = 0.20f;
            /// <summary>Bottles injected into fridge on success.</summary>
            public int FridgeBottleAmount = 2;

            /// <summary>Заборонені «мілітарі/еліт» імена — без crate_normal_2 (він цільовий).</summary>
            public List<string> MilitaryPrefabs = new List<string>
            {
                "crate_military", "military_box"
            };

            public List<string> ElitePrefabs = new List<string>
            {
                "crate_elite", "elite"
            };

            public List<string> TopPrefabs = new List<string>
            {
                "codelockedhackablecrate", "hackablecrate", "heli_crate", "bradley_crate",
                "supply_drop", "diveresults", "lockedcrate"
            };

            public List<string> NormalPrefabs = new List<string>
            {
                "crate_normal", "crate_basic"
            };

            public List<string> FoodPrefabs = new List<string>
            {
                // Supermarket / gas station food crates + fridge
                "foodbox",
                "crate_normal_2_food",
                "crate_food",
                "crate_food_1",
                "crate_food_2",
                "fridge_respawnableloot",
                "respawnableloot"
            };

            public List<string> MedicalPrefabs = new List<string>
            {
                "crate_normal_2_medical",
                "crate_medical"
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
                    throw new System.Exception("null");
            }
            catch
            {
                PrintWarning("Config invalid — writing defaults.");
                LoadDefaultConfig();
            }

            if (string.IsNullOrEmpty(_config.BottleShortname))
                _config.BottleShortname = "healingtea";
            if (_config.BottleSkinId == 0)
                _config.BottleSkinId = 3847464049UL;
            if (_config.CapsPerBottle < 1)
                _config.CapsPerBottle = 1;
            if (string.IsNullOrEmpty(_config.BottleDisplayName))
                _config.BottleDisplayName = "Газява";

            // Policy: normal 8%, medical 12%, food 15%, fridge 20%×2. Rest off.
            _config.MilitaryChance = 0f;
            _config.EliteChance = 0f;
            _config.TopChance = 0f;
            if (_config.FridgeBottleAmount < 1)
                _config.FridgeBottleAmount = 2;
            // Do not force TestGuaranteedLoot — config/default controls it (false on VPS).
            if (_config.TestGuaranteedLoot)
            {
                _config.NormalChance = 1f;
                _config.MedicalChance = 1f;
                _config.FoodChance = 1f;
                _config.FridgeChance = 1f;
            }
            else
            {
                _config.NormalChance = 0.08f;
                _config.MedicalChance = 0.12f;
                _config.FoodChance = 0.15f;
                _config.FridgeChance = 0.20f;
            }

            _config.MilitaryPrefabs = new List<string> { "crate_military", "military_box" };
            _config.ElitePrefabs = new List<string> { "crate_elite", "elite" };
            _config.TopPrefabs = new List<string>
            {
                "codelockedhackablecrate", "hackablecrate", "heli_crate", "bradley_crate",
                "supply_drop", "diveresults", "lockedcrate"
            };
            // Target roadside crate is crate_normal_2 (NOT brown crate_normal).
            _config.NormalPrefabs = new List<string> { "crate_normal_2" };
            _config.FoodPrefabs = new List<string>
            {
                "foodbox", "crate_normal_2_food", "crate_food", "crate_food_1", "crate_food_2",
                "fridge_respawnableloot", "respawnableloot"
            };
            _config.MedicalPrefabs = new List<string> { "crate_normal_2_medical", "crate_medical" };

            SaveConfig();
        }

        private static List<string> DedupeList(List<string> list, List<string> fallback)
        {
            if (list == null || list.Count == 0)
                return fallback;

            var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                string s = list[i];
                if (string.IsNullOrEmpty(s) || !seen.Add(s))
                    continue;
                result.Add(s);
            }

            return result.Count > 0 ? result : fallback;
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("hazyava", this, nameof(CmdHazyava));
            cmd.AddChatCommand("газява", this, nameof(CmdHazyava));
        }

        private void OnServerInitialized()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                RepairPlayerItems(player);
            foreach (BasePlayer player in BasePlayer.sleepingPlayerList)
                RepairPlayerItems(player);

            Puts("HazyavaBottle v1.2.1: crate_normal_2=" + _config.NormalChance
                 + " medical=" + _config.MedicalChance
                 + " food=" + _config.FoodChance
                 + " fridge=" + _config.FridgeChance + "x" + _config.FridgeBottleAmount
                 + " test100%=" + _config.TestGuaranteedLoot);

            // Purge leftover bottles from green military after previous mis-match.
            timer.Once(2f, () => StripBottlesFromDeniedCrates());
        }

        private void OnPlayerConnected(BasePlayer player) => RepairPlayerItems(player);

        /// <summary>Fix items left with destroyed cloned ItemDefinition from v1.0.1.</summary>
        private void RepairPlayerItems(BasePlayer player)
        {
            if (player?.inventory == null)
                return;

            RepairContainer(player.inventory.containerMain);
            RepairContainer(player.inventory.containerBelt);
            RepairContainer(player.inventory.containerWear);
        }

        private void RepairContainer(ItemContainer container)
        {
            if (container?.itemList == null)
                return;

            ItemDefinition bottleInfo = ItemManager.FindItemDefinition(_config.BottleShortname);
            if (bottleInfo == null)
                return;

            for (int i = 0; i < container.itemList.Count; i++)
            {
                Item item = container.itemList[i];
                if (item == null)
                    continue;

                if (item.skin == _config.BottleSkinId)
                {
                    item.info = bottleInfo;
                    ApplyName(item, _config.BottleDisplayName);
                }
            }
        }

        #region Item helpers

        private bool IsBottle(Item item)
        {
            return item?.info != null
                   && item.skin == _config.BottleSkinId
                   && string.Equals(item.info.shortname, _config.BottleShortname, System.StringComparison.OrdinalIgnoreCase);
        }

        private bool CapPluginIsCap(Item item)
        {
            if (HazyavaCap == null || !HazyavaCap.IsLoaded || item == null)
                return false;
            object r = HazyavaCap.Call("IsCap", item);
            return r is bool b && b;
        }

        private Item API_Create(int amount) => CreateBottle(amount);

        /// <summary>AdmPanel spawn catalog entry.</summary>
        private Dictionary<string, object> API_AdminSpawn()
        {
            return new Dictionary<string, object>
            {
                ["id"] = "hazyavabottle",
                ["title"] = _config.BottleDisplayName,
                ["shortname"] = _config.BottleShortname,
                ["skin"] = _config.BottleSkinId,
                ["amount"] = 5
            };
        }

        private Item CreateBottle(int amount = 1)
        {
            Item item = ItemManager.CreateByName(_config.BottleShortname, Mathf.Max(1, amount), _config.BottleSkinId);
            if (item == null)
            {
                PrintError("Failed to create bottle shortname=" + _config.BottleShortname);
                return null;
            }

            ApplyName(item, _config.BottleDisplayName);
            return item;
        }

        private static void ApplyName(Item item, string name)
        {
            if (item == null || string.IsNullOrEmpty(name))
                return;
            item.name = name;
            item.MarkDirty();
        }

        private void GiveToPlayer(BasePlayer player, Item item)
        {
            if (player == null || item == null)
                return;

            if (!player.inventory.GiveItem(item))
                item.Drop(player.GetDropPosition(), player.GetDropVelocity());
        }

        private BasePlayer ResolveOwner(Item item)
        {
            if (item == null)
                return null;

            BasePlayer owner = item.GetOwnerPlayer();
            if (owner != null)
                return owner;

            if (item.parent?.playerOwner != null)
                return item.parent.playerOwner;

            return null;
        }

        #endregion

        #region Drink → cap

        private object OnItemUse(Item item, int amountToConsume)
        {
            if (!_config.Enabled || !_config.GiveCapOnDrink || !IsBottle(item))
                return null;

            TryGrantCap(ResolveOwner(item));
            return null;
        }

        private object OnPlayerAddModifiers(BasePlayer player, Item item, ItemModConsumable consumable)
        {
            if (!_config.Enabled || !_config.GiveCapOnDrink || player == null || !IsBottle(item))
                return null;

            TryGrantCap(player);
            return null;
        }

        private void TryGrantCap(BasePlayer player)
        {
            if (player == null || player.IsDestroyed || !player.IsConnected)
                return;

            float now = Time.realtimeSinceStartup;
            float last;
            if (_capGrantAt.TryGetValue(player.userID, out last) && now - last < 0.75f)
                return;
            _capGrantAt[player.userID] = now;

            int caps = _config.CapsPerBottle;
            timer.Once(0.15f, () =>
            {
                if (player == null || player.IsDestroyed || !player.IsConnected)
                    return;

                if (HazyavaCap == null || !HazyavaCap.IsLoaded)
                {
                    PrintWarning("HazyavaCap not loaded — cannot grant cap");
                    return;
                }

                HazyavaCap.Call("GiveCaps", player, caps);
            });
        }

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || item == null)
                return;

            if (IsBottle(item))
                ApplyName(item, _config.BottleDisplayName);
        }

        #endregion

        #region Recycler block

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !_config.BlockRecycler)
                return null;
            if (IsBottle(item))
                return false;
            return null;
        }

        private object CanRecycle(Recycler recycler, Item item)
        {
            if (!_config.Enabled || !_config.BlockRecycler)
                return null;
            if (IsBottle(item))
                return false;
            return null;
        }

        #endregion

        #region Loot

        private void OnLootSpawn(LootContainer container)
        {
            if (!_config.Enabled || !_config.InjectLoot || container == null || container.IsDestroyed)
                return;

            // Delay: SpawnLoot/loot fill can wipe inventory if we inject too early.
            BaseEntity ent = container;
            timer.Once(0.25f, () => TryInjectBottle(ent, container != null ? container.inventory : null));
            timer.Once(1.0f, () => TryInjectBottle(ent, container != null ? container.inventory : null));
        }

        /// <summary>Supermarket fridge is Fridge/RespawnableLootFridge, not LootContainer.</summary>
        private void OnEntitySpawned(BaseNetworkable entity)
        {
            if (!_config.Enabled || !_config.InjectLoot || entity == null || entity.IsDestroyed)
                return;

            Fridge fridge = entity as Fridge;
            if (fridge == null)
                return;

            // Loot fills shortly after spawn / power.
            timer.Once(1f, () => TryInjectBottle(fridge, GetFridgeInventory(fridge)));
            timer.Once(5f, () => TryInjectBottle(fridge, GetFridgeInventory(fridge)));
        }

        private static ItemContainer GetFridgeInventory(Fridge fridge)
        {
            if (fridge == null)
                return null;
            try
            {
                return fridge.inventory;
            }
            catch
            {
                return null;
            }
        }

        private void TryInjectBottle(BaseEntity entity, ItemContainer inventory)
        {
            if (entity == null || entity.IsDestroyed || inventory == null)
                return;

            float chance = ChanceForEntity(entity);
            if (chance <= 0f)
                return;

            if (UnityEngine.Random.value > chance)
                return;

            if (ContainerHasBottle(inventory))
                return;

            int amount = BottleAmountForEntity(entity);
            Item bottle = CreateBottle(amount);
            if (bottle == null)
                return;

            if (!TryMoveBottleIntoLoot(inventory, bottle))
            {
                bottle.Remove();
                return;
            }

            inventory.MarkDirty();
        }

        private int BottleAmountForEntity(BaseEntity entity)
        {
            if (entity == null)
                return 1;
            if (entity is Fridge || IsFridgeLootPrefab(GetPrefabKey(entity)))
                return Mathf.Max(1, _config.FridgeBottleAmount);
            return 1;
        }

        /// <summary>Normal crates are often full — free one slot if needed.</summary>
        private bool TryMoveBottleIntoLoot(ItemContainer inventory, Item bottle)
        {
            if (inventory == null || bottle == null)
                return false;

            if (bottle.MoveToContainer(inventory))
                return true;

            // Free a slot (crates are often full after SpawnLoot).
            while (inventory.itemList != null && inventory.itemList.Count > 0)
            {
                Item victim = FindReplaceableLootItem(inventory) ?? inventory.itemList[inventory.itemList.Count - 1];
                if (victim == null)
                    break;
                victim.RemoveFromContainer();
                victim.Remove();
                if (bottle.MoveToContainer(inventory))
                    return true;
                // safety: don't strip entire crate forever
                if (inventory.itemList.Count <= 1)
                    break;
            }

            return bottle.parent == inventory;
        }

        private static Item FindReplaceableLootItem(ItemContainer inventory)
        {
            if (inventory?.itemList == null || inventory.itemList.Count == 0)
                return null;

            // Prefer low-value food/junk stacks.
            for (int i = inventory.itemList.Count - 1; i >= 0; i--)
            {
                Item item = inventory.itemList[i];
                if (item?.info == null)
                    continue;
                if (item.info.category == ItemCategory.Food
                    || item.info.shortname == "apple"
                    || item.info.shortname == "corn"
                    || item.info.shortname == "can.beans"
                    || item.info.shortname == "can.tuna"
                    || item.info.shortname == "granolabar"
                    || item.info.shortname == "chocolate"
                    || item.info.shortname == "cloth"
                    || item.info.shortname == "rope")
                    return item;
            }

            return inventory.itemList[inventory.itemList.Count - 1];
        }

        private bool ContainerHasBottle(ItemContainer inv)
        {
            if (inv?.itemList == null)
                return false;

            for (int i = 0; i < inv.itemList.Count; i++)
            {
                if (IsBottle(inv.itemList[i]))
                    return true;
            }

            return false;
        }

        private float ChanceForEntity(BaseEntity entity)
        {
            if (entity == null)
                return 0f;

            string prefab = GetPrefabKey(entity);

            // Supermarket loot fridge — separate higher chance.
            if (entity is Fridge || IsFridgeLootPrefab(prefab))
            {
                return _config.TestGuaranteedLoot ? 1f : Mathf.Clamp01(_config.FridgeChance);
            }

            // Food crates (not fridge).
            if (IsFoodLootPrefab(prefab))
            {
                float food = _config.TestGuaranteedLoot ? 1f : Mathf.Min(0.15f, _config.FoodChance);
                return food;
            }

            // Medical crate (red cross) — swamp shacks / monuments.
            if (IsMedicalLootPrefab(prefab))
            {
                float med = _config.TestGuaranteedLoot ? 1f : Mathf.Min(0.15f, _config.MedicalChance);
                return med;
            }

            if (MatchesAny(prefab, _config.TopPrefabs))
                return 0f;
            if (MatchesAny(prefab, _config.ElitePrefabs))
                return 0f;
            if (MatchesAny(prefab, _config.MilitaryPrefabs))
                return 0f;

            // Target: roadside wooden-with-straps = crate_normal_2 (confirmed by raycast).
            // Do NOT use crate_normal / crate_basic.
            if (IsTargetBasicCrate(prefab))
            {
                float normal = _config.TestGuaranteedLoot ? 1f : Mathf.Min(0.15f, _config.NormalChance);
                return normal;
            }

            return 0f;
        }

        private static string GetPrefabKey(BaseEntity entity)
        {
            string prefab = (entity.ShortPrefabName ?? string.Empty).ToLowerInvariant();
            if (string.IsNullOrEmpty(prefab))
                prefab = (entity.PrefabName ?? string.Empty).ToLowerInvariant();
            return prefab;
        }

        /// <summary>Target roadside crate under OPEN prompt: crate_normal_2 (not *_food / *_medical).</summary>
        private static bool IsTargetBasicCrate(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
                return false;
            if (prefab.IndexOf("crate_normal_2_food", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (prefab.IndexOf("medical", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            return prefab.IndexOf("crate_normal_2", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Medical crate with red cross (crate_normal_2_medical).</summary>
        private bool IsMedicalLootPrefab(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
                return false;
            if (prefab.IndexOf("crate_normal_2_medical", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (prefab.IndexOf("crate_medical", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return MatchesAny(prefab, _config.MedicalPrefabs);
        }

        /// <summary>Wrong brown/basic crates we previously filled — strip these.</summary>
        private static bool IsWrongWoodenCrate(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
                return false;
            if (IsTargetBasicCrate(prefab))
                return false;
            if (prefab.IndexOf("medical", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (prefab == "crate_basic" || prefab.EndsWith("/crate_basic") || prefab.EndsWith("crate_basic.prefab"))
                return true;
            if (prefab == "crate_normal" || prefab.EndsWith("/crate_normal") || prefab.EndsWith("crate_normal.prefab"))
                return true;
            if (prefab.IndexOf("crate_basic", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (prefab.IndexOf("crate_normal", System.StringComparison.OrdinalIgnoreCase) >= 0
                && prefab.IndexOf("crate_normal_2", System.StringComparison.OrdinalIgnoreCase) < 0)
                return true;
            return false;
        }

        private bool IsFoodLootPrefab(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
                return false;
            if (IsFridgeLootPrefab(prefab))
                return false;
            if (prefab.IndexOf("crate_normal_2_food", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return MatchesAny(prefab, _config.FoodPrefabs);
        }

        private static bool IsFridgeLootPrefab(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
                return false;
            if (prefab.IndexOf("fridge", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return prefab.IndexOf("fridge_respawnableloot", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private int StripBottlesFromDeniedCrates()
        {
            int removed = 0;
            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                LootContainer box = ent as LootContainer;
                if (box == null || box.IsDestroyed || box.inventory?.itemList == null)
                    continue;

                string prefab = GetPrefabKey(box);
                if (IsFoodLootPrefab(prefab) || IsMedicalLootPrefab(prefab) || IsTargetBasicCrate(prefab))
                    continue;

                // Strip from wrong wooden + elite/top/other denied.
                bool deny = IsWrongWoodenCrate(prefab)
                            || MatchesAny(prefab, _config.ElitePrefabs)
                            || MatchesAny(prefab, _config.TopPrefabs)
                            || MatchesAny(prefab, _config.MilitaryPrefabs);
                if (!deny)
                    continue;

                for (int i = box.inventory.itemList.Count - 1; i >= 0; i--)
                {
                    Item item = box.inventory.itemList[i];
                    if (!IsBottle(item))
                        continue;
                    item.RemoveFromContainer();
                    item.Remove();
                    removed++;
                }

                box.inventory.MarkDirty();
            }

            Puts("Stripped Hazyava from denied crates: " + removed);
            return removed;
        }

        private static bool MatchesAny(string prefab, List<string> patterns)
        {
            if (patterns == null || string.IsNullOrEmpty(prefab))
                return false;

            for (int i = 0; i < patterns.Count; i++)
            {
                string p = patterns[i];
                if (string.IsNullOrEmpty(p))
                    continue;
                if (prefab.IndexOf(p, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        #endregion

        #region Commands

        private void CmdHazyava(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            if (!player.IsAdmin && !permission.UserHasPermission(player.UserIDString, PermAdmin))
            {
                player.ChatMessage("Немає доступу.");
                return;
            }

            if (args == null || args.Length < 1)
            {
                player.ChatMessage("Використання: /hazyava bottle|refresh|…  (кришка: /hazyavacap)");
                return;
            }

            string what = args[0].ToLowerInvariant();
            if (what == "refresh" || what == "respawn" || what == "loot")
            {
                int stripped = StripBottlesFromDeniedCrates();
                int refreshed = RefreshAllLootContainers();
                player.ChatMessage("Переспавнено лут у " + refreshed + " ящиках (прибрано з мілітарі: " + stripped + ").");
                return;
            }

            if (what == "forcefill" || what == "fill")
            {
                string report = ForceFillEligible(true);
                player.ChatMessage(report);
                return;
            }

            if (what == "diagnose" || what == "diag")
            {
                player.ChatMessage(DiagnoseLoot());
                return;
            }

            if (what == "tpfridge" || what == "fridge")
            {
                if (!TeleportToSupermarketFridge(player))
                    player.ChatMessage("Холодильник супермаркету на карті не знайдено.");
                return;
            }

            if (what == "here" || what == "near" || what == "ящик")
            {
                player.ChatMessage(DescribeNearestCrates(player, 6f));
                return;
            }

            int amount = 1;
            if (args.Length >= 2)
                int.TryParse(args[1], out amount);
            amount = Mathf.Clamp(amount, 1, 100);

            if (what == "cap" || what == "кришка" || what == "lid")
            {
                if (HazyavaCap == null || !HazyavaCap.IsLoaded)
                {
                    player.ChatMessage("HazyavaCap не завантажено. Спробуй /hazyavacap");
                    return;
                }
                HazyavaCap.Call("GiveCaps", player, amount);
                return;
            }

            if (what != "bottle" && what != "soda" && what != "газява" && what != "drink")
            {
                player.ChatMessage("Використання: /hazyava bottle|refresh|…  (кришка: /hazyavacap)");
                return;
            }

            Item item = CreateBottle(amount);
            if (item == null)
            {
                player.ChatMessage("Не вдалося створити предмет.");
                return;
            }

            GiveToPlayer(player, item);
            player.ChatMessage("Видано: " + _config.BottleDisplayName + " ×" + amount);
        }

        [ConsoleCommand("hazyava.refreshloot")]
        private void ConsolRefreshLoot(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            int stripped = StripBottlesFromDeniedCrates();
            int refreshed = RefreshAllLootContainers();
            arg.ReplyWith("stripped=" + stripped + " refreshed=" + refreshed);
            Puts("hazyava.refreshloot: stripped=" + stripped + " refreshed=" + refreshed);
        }

        private int RefreshAllLootContainers()
        {
            int refreshed = 0;
            int fridges = 0;

            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                if (ent == null || ent.IsDestroyed)
                    continue;

                LootContainer box = ent as LootContainer;
                if (box != null)
                {
                    try
                    {
                        box.SpawnLoot();
                        refreshed++;
                        LootContainer captured = box;
                        timer.Once(0.35f, () =>
                        {
                            if (captured != null && !captured.IsDestroyed)
                                TryInjectBottle(captured, captured.inventory);
                        });
                        timer.Once(1.25f, () =>
                        {
                            if (captured != null && !captured.IsDestroyed)
                                TryInjectBottle(captured, captured.inventory);
                        });
                    }
                    catch (System.Exception e)
                    {
                        PrintWarning("SpawnLoot failed on " + box.ShortPrefabName + ": " + e.Message);
                    }

                    continue;
                }

                Fridge fridge = ent as Fridge;
                if (fridge == null)
                    continue;

                string prefab = (fridge.ShortPrefabName ?? string.Empty).ToLowerInvariant();
                if (prefab.IndexOf("fridge_respawnableloot", System.StringComparison.Ordinal) < 0
                    && prefab.IndexOf("respawnableloot", System.StringComparison.Ordinal) < 0)
                    continue;

                ItemContainer inv = GetFridgeInventory(fridge);
                if (inv == null)
                    continue;

                TryInjectBottle(fridge, inv);
                fridges++;
            }

            Puts("refreshloot: crates=" + refreshed + " supermarketFridges=" + fridges);
            return refreshed + fridges;
        }

        private string ForceFillEligible(bool log)
        {
            int tried = 0;
            int ok = 0;
            int fail = 0;
            int already = 0;
            int fridgeOk = 0;

            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                if (ent == null || ent.IsDestroyed)
                    continue;

                BaseEntity be = ent as BaseEntity;
                if (be == null)
                    continue;

                float chance = ChanceForEntity(be);
                if (chance <= 0f)
                    continue;

                ItemContainer inv = null;
                LootContainer box = be as LootContainer;
                if (box != null)
                    inv = box.inventory;
                else
                {
                    Fridge fridge = be as Fridge;
                    if (fridge != null)
                        inv = GetFridgeInventory(fridge);
                }

                if (inv == null)
                    continue;

                tried++;
                if (ContainerHasBottle(inv))
                {
                    already++;
                    continue;
                }

                Item bottle = CreateBottle(BottleAmountForEntity(be));
                if (bottle == null)
                {
                    fail++;
                    continue;
                }

                if (TryMoveBottleIntoLoot(inv, bottle))
                {
                    inv.MarkDirty();
                    ok++;
                    if (be is Fridge)
                        fridgeOk++;
                }
                else
                {
                    bottle.Remove();
                    fail++;
                    if (log && fail <= 8)
                        PrintWarning("forcefill FAIL prefab=" + be.ShortPrefabName + " slots=" + inv.capacity + " items=" + inv.itemList.Count);
                }
            }

            string msg = "forcefill tried=" + tried + " ok=" + ok + " already=" + already + " fail=" + fail + " fridgeOk=" + fridgeOk;
            Puts(msg);
            return msg;
        }

        private string DiagnoseLoot()
        {
            int crates = 0;
            int eligible = 0;
            int withBottle = 0;
            int foodbox = 0;
            int medical = 0;
            int normal = 0;
            int targetBasic = 0;
            int wrongWooden = 0;
            int wrongWithBottle = 0;
            int deniedWithBottle = 0;
            int fridge = 0;
            Vector3 fridgePos = Vector3.zero;
            var bottleSamples = new List<string>();

            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                if (ent == null || ent.IsDestroyed)
                    continue;

                Fridge fr = ent as Fridge;
                if (fr != null)
                {
                    string fp = GetPrefabKey(fr);
                    if (fp.IndexOf("fridge_respawnableloot", System.StringComparison.Ordinal) >= 0
                        || fp.IndexOf("respawnableloot", System.StringComparison.Ordinal) >= 0)
                    {
                        fridge++;
                        fridgePos = fr.transform.position;
                        ItemContainer finv = GetFridgeInventory(fr);
                        if (finv != null && ContainerHasBottle(finv))
                            withBottle++;
                    }
                }

                LootContainer box = ent as LootContainer;
                if (box == null)
                    continue;

                crates++;
                string prefab = GetPrefabKey(box);
                bool hasBottle = box.inventory != null && ContainerHasBottle(box.inventory);

                if (IsTargetBasicCrate(prefab))
                    targetBasic++;
                if (IsWrongWoodenCrate(prefab))
                {
                    wrongWooden++;
                    if (hasBottle)
                    {
                        wrongWithBottle++;
                        deniedWithBottle++;
                        if (bottleSamples.Count < 8)
                            bottleSamples.Add("WRONG:" + prefab);
                    }
                }

                float chance = ChanceForEntity(box);
                if (chance <= 0f)
                {
                    if (hasBottle && !IsFoodLootPrefab(prefab) && !IsMedicalLootPrefab(prefab) && !IsTargetBasicCrate(prefab))
                    {
                        deniedWithBottle++;
                        if (bottleSamples.Count < 8)
                            bottleSamples.Add("DEN:" + prefab);
                    }
                    continue;
                }

                eligible++;
                if (IsFoodLootPrefab(prefab))
                    foodbox++;
                else if (IsMedicalLootPrefab(prefab))
                    medical++;
                else
                    normal++;

                if (hasBottle)
                {
                    withBottle++;
                    if (bottleSamples.Count < 8)
                        bottleSamples.Add("OK:" + prefab);
                }
            }

            string msg = "diag crates=" + crates
                         + " eligible=" + eligible
                         + " foodEligible=" + foodbox
                         + " medicalEligible=" + medical
                         + " targetBasicEligible=" + normal
                         + " targetBasicTotal=" + targetBasic
                         + " wrongWooden=" + wrongWooden
                         + " wrongWithBottle=" + wrongWithBottle
                         + " deniedWithBottle=" + deniedWithBottle
                         + " withBottle=" + withBottle
                         + " supermarketFridges=" + fridge
                         + (fridge > 0 ? (" fridgePos=" + fridgePos) : "")
                         + (bottleSamples.Count > 0 ? (" samples=" + string.Join(",", bottleSamples.ToArray())) : "");
            Puts(msg);
            return msg;
        }

        private bool TeleportToSupermarketFridge(BasePlayer player)
        {
            if (player == null)
                return false;

            Fridge best = null;
            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                Fridge fr = ent as Fridge;
                if (fr == null || fr.IsDestroyed)
                    continue;
                string fp = (fr.ShortPrefabName ?? string.Empty).ToLowerInvariant();
                if (fp.IndexOf("fridge_respawnableloot", System.StringComparison.Ordinal) < 0
                    && fp.IndexOf("respawnableloot", System.StringComparison.Ordinal) < 0)
                    continue;
                best = fr;
                break;
            }

            if (best == null)
                return false;

            Vector3 pos = best.transform.position + best.transform.forward * 1.5f + Vector3.up * 0.2f;
            player.Teleport(pos);
            player.ChatMessage("ТП до холодильника супермаркету: " + best.transform.position
                               + " (для луту потрібне живлення / heavy fuse).");
            Puts("Teleported " + player.displayName + " to supermarket fridge at " + best.transform.position);
            return true;
        }

        [ConsoleCommand("hazyava.forcefill")]
        private void ConsolForceFill(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            arg.ReplyWith(ForceFillEligible(true));
        }

        [ConsoleCommand("hazyava.diagnose")]
        private void ConsolDiagnose(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            arg.ReplyWith(DiagnoseLoot());
        }

        [ConsoleCommand("hazyava.here")]
        private void ConsolHere(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            BasePlayer player = arg.Player();
            if (player == null)
            {
                ulong sid = arg.GetULong(0, 76561198614871048UL);
                player = BasePlayer.FindByID(sid) ?? BasePlayer.FindSleeping(sid);
            }

            if (player == null)
            {
                arg.ReplyWith("player not found");
                return;
            }

            arg.ReplyWith(DescribeNearestCrates(player, 15f));
        }

        private string DescribeNearestCrates(BasePlayer player, float radius)
        {
            if (player == null)
                return "no player";

            Vector3 pos = player.transform.position;
            Vector3 eyes = player.eyes.position;
            Vector3 forward = player.eyes.BodyForward();
            var hits = new List<string>();
            float bestDist = float.MaxValue;
            string best = null;
            string look = "none";

            // What the player is aiming at (OPEN prompt).
            RaycastHit hitInfo;
            if (Physics.Raycast(eyes, forward, out hitInfo, 6f, LayerMask.GetMask("Deployed", "Default", "Prevent Building", "Deployable", "Ragdoll", "Construction", "World", "Terrain")))
            {
                BaseEntity lookEnt = hitInfo.GetEntity();
                if (lookEnt != null)
                {
                    look = "hit=" + GetPrefabKey(lookEnt)
                           + " type=" + lookEnt.GetType().Name
                           + " short=" + (lookEnt.ShortPrefabName ?? "")
                           + " full=" + (lookEnt.PrefabName ?? "");
                    LootContainer lookBox = lookEnt as LootContainer;
                    if (lookBox == null)
                        lookBox = lookEnt.GetComponentInParent<LootContainer>();
                    if (lookBox != null)
                    {
                        look += " loot=" + GetPrefabKey(lookBox)
                                + " chance=" + ChanceForEntity(lookBox).ToString("0.##")
                                + " bottle=" + ContainerHasBottle(lookBox.inventory);
                    }
                }
                else
                {
                    look = "hitCollider=" + (hitInfo.collider != null ? hitInfo.collider.name : "?");
                }
            }

            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                BaseEntity be = ent as BaseEntity;
                if (be == null || be.IsDestroyed)
                    continue;

                LootContainer box = be as LootContainer;
                Fridge fridge = box == null ? be as Fridge : null;
                if (box == null && fridge == null)
                    continue;

                float d = Vector3.Distance(pos, be.transform.position);
                if (d > radius)
                    continue;

                string prefab = GetPrefabKey(be);
                string line;
                if (box != null)
                {
                    bool has = box.inventory != null && ContainerHasBottle(box.inventory);
                    float chance = ChanceForEntity(box);
                    line = string.Format("{0:0.0}m {1} chance={2:0.##} bottle={3}", d, prefab, chance, has);
                }
                else
                {
                    line = string.Format("{0:0.0}m FRIDGE {1}", d, prefab);
                }

                hits.Add(line);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = line;
                }
            }

            hits.Sort();
            string msg = "player@" + pos
                         + " look=[" + look + "]"
                         + " nearest=" + (best ?? "none")
                         + (hits.Count > 0 ? (" all=[" + string.Join(" | ", hits.ToArray()) + "]") : "");
            Puts(msg);
            return msg;
        }

        [ConsoleCommand("hazyava.tpfridge")]
        private void ConsolTpFridge(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            BasePlayer player = arg.Player();
            if (player == null)
            {
                // RCON: teleport owner by steamid if provided
                ulong sid = arg.GetULong(0, 76561198614871048UL);
                player = BasePlayer.FindByID(sid) ?? BasePlayer.FindSleeping(sid);
            }

            if (player == null)
            {
                arg.ReplyWith("player not found");
                return;
            }

            arg.ReplyWith(TeleportToSupermarketFridge(player) ? "ok" : "fridge not found");
        }

        [ConsoleCommand("hazyava")]
        private void ConsolHazyava(ConsoleSystem.Arg arg)
        {
            if (arg == null || (!arg.IsAdmin && (arg.Connection == null || arg.Connection.authLevel < 1)))
            {
                arg?.ReplyWith("denied");
                return;
            }

            string what = arg.GetString(0, "bottle");
            if (what.Equals("refresh", System.StringComparison.OrdinalIgnoreCase)
                || what.Equals("refreshloot", System.StringComparison.OrdinalIgnoreCase))
            {
                int stripped = StripBottlesFromDeniedCrates();
                int refreshed = RefreshAllLootContainers();
                arg.ReplyWith("stripped=" + stripped + " refreshed=" + refreshed);
                return;
            }

            int amount = arg.GetInt(1, 1);
            ulong targetId = arg.GetULong(2, 0UL);

            BasePlayer target = null;
            if (targetId != 0)
                target = BasePlayer.FindByID(targetId) ?? BasePlayer.FindSleeping(targetId);
            else if (arg.Player() != null)
                target = arg.Player();

            if (target == null)
            {
                arg.ReplyWith("Usage: hazyava bottle|cap [amount] [steamid]");
                return;
            }

            amount = Mathf.Clamp(amount, 1, 100);
            if (what.ToLowerInvariant().StartsWith("cap"))
            {
                if (HazyavaCap == null || !HazyavaCap.IsLoaded)
                {
                    arg.ReplyWith("HazyavaCap missing");
                    return;
                }
                HazyavaCap.Call("GiveCaps", target, amount);
                arg.ReplyWith("ok cap x" + amount + " -> " + target.displayName);
                return;
            }

            Item item = CreateBottle(amount);
            if (item == null)
            {
                arg.ReplyWith("create failed");
                return;
            }

            GiveToPlayer(target, item);
            arg.ReplyWith("ok bottle x" + amount + " -> " + target.displayName);
        }

        #endregion
    }
}
