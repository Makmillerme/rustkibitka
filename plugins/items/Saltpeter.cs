using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Saltpeter", "rustkibitka", "1.5.5")]
    [Description("Селітра і порох у меню /craft. Нативний вихід пороху лишається ×10.")]
    public class Saltpeter : RustPlugin
    {
        private const string PermAdmin = "saltpeter.admin";
        private const string DefaultShortname = "coal";
        private const ulong DefaultSkinId = 3848576658UL;
        private const int CarrierStack = 1000;

        private const int VanillaGunpowderYield = 10;

        private ConfigData _config;
        private ItemDefinition _carrierDef;
        private int _carrierStackVanilla = -1;

        #region Config

        private class ConfigData
        {
            public bool Enabled = true;
            public string Shortname = DefaultShortname;
            public ulong SkinId = DefaultSkinId;
            public string DisplayNameUk = "Селітра";
            public string DisplayNameEn = "Saltpeter";
            public bool BlockRecycler = true;

            public int SaltpeterFertilizer = 30;
            public int SaltpeterCharcoal = 10;
            public int SaltpeterOutput = 10;
            public float SaltpeterMixSeconds = 1f;
            public int SaltpeterWorkbench = 1;

            public int GunpowderCharcoal = 30;
            public int GunpowderSulfur = 20;
            public int GunpowderSaltpeter = 20;
            public int GunpowderOutput = 10;
            public float GunpowderMixSeconds = 1f;
            public int GunpowderWorkbench = 1;
        }

        protected override void LoadDefaultConfig()
        {
            _config = new ConfigData();
            SaveConfig();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                _config = Config.ReadObject<ConfigData>() ?? new ConfigData();
            }
            catch
            {
                PrintWarning("Config broken — recreating defaults.");
                _config = new ConfigData();
            }

            if (string.IsNullOrEmpty(_config.Shortname) || _config.Shortname.Equals("paper", StringComparison.OrdinalIgnoreCase))
            {
                if (_config.Shortname != null && _config.Shortname.Equals("paper", StringComparison.OrdinalIgnoreCase))
                    PrintWarning("Saltpeter carrier paper → coal.");
                _config.Shortname = DefaultShortname;
            }
            if (_config.SkinId == 0)
                _config.SkinId = DefaultSkinId;

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        #endregion

        #region Lifecycle

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("giveselitra", this, nameof(CmdGive));
            cmd.AddChatCommand("givesaltpeter", this, nameof(CmdGive));
        }

        private void OnServerInitialized()
        {
            EnsureNativeGunpowderYield();
            ApplyCarrierStack();
            MigratePaperSaltpeter();
            RestoreMixingTables();
        }

        private void Unload()
        {
            RestoreCarrierStack();
        }

        #endregion

        #region Native gunpowder yield

        private void EnsureNativeGunpowderYield()
        {
            ItemDefinition def = ItemManager.FindItemDefinition("gunpowder");
            ItemBlueprint bp = def != null ? (def.Blueprint ?? def.GetComponent<ItemBlueprint>()) : null;
            if (bp != null && bp.amountToCreate != VanillaGunpowderYield)
            {
                int was = bp.amountToCreate;
                bp.amountToCreate = VanillaGunpowderYield;
                Puts("Gunpowder craft yield " + was + " → " + VanillaGunpowderYield + " (native).");
            }

            int fixedRecipes = 0;
            var seen = new HashSet<Recipe>();
            foreach (BaseNetworkable entity in BaseNetworkable.serverEntities)
            {
                MixingTable table = entity as MixingTable;
                if (table?.Recipes == null)
                    continue;
                fixedRecipes += RestoreMixingGunpowder(table.Recipes, seen, 0);
            }

            if (fixedRecipes > 0)
                Puts("Mixing table gunpowder yield restored to " + VanillaGunpowderYield + " on " + fixedRecipes + " recipe(s). Ingredients were not changed.");
            else
                Puts("Native gunpowder yield is " + VanillaGunpowderYield + ". Mixing table recipes were left as they are.");
        }

        private int RestoreMixingGunpowder(RecipeList list, HashSet<Recipe> seen, int depth)
        {
            if (list == null || depth > 4)
                return 0;

            int fixedRecipes = 0;
            Recipe[] recipes = list.Recipes;
            if (recipes != null)
            {
                for (int i = 0; i < recipes.Length; i++)
                {
                    Recipe recipe = recipes[i];
                    if (recipe == null || !seen.Add(recipe))
                        continue;
                    if (recipe.ProducedItem == null || recipe.ProducedItem.shortname != "gunpowder")
                        continue;
                    if (recipe.ProducedItemCount == VanillaGunpowderYield)
                        continue;
                    recipe.ProducedItemCount = VanillaGunpowderYield;
                    fixedRecipes++;
                }
            }

            if (list.AdditionalRecipeLists == null)
                return fixedRecipes;
            for (int i = 0; i < list.AdditionalRecipeLists.Length; i++)
                fixedRecipes += RestoreMixingGunpowder(list.AdditionalRecipeLists[i], seen, depth + 1);
            return fixedRecipes;
        }

        #endregion

        #region Item helpers

        private bool IsCarrier(Item item)
        {
            return item?.info != null
                   && string.Equals(item.info.shortname, _config.Shortname, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsSaltpeter(Item item)
        {
            return IsCarrier(item) && item.skin == _config.SkinId;
        }

        private Item CreateSaltpeter(int amount = 1)
        {
            Item item = ItemManager.CreateByName(_config.Shortname, Mathf.Max(1, amount), _config.SkinId);
            if (item == null)
            {
                PrintError("Failed to create saltpeter shortname=" + _config.Shortname);
                return null;
            }

            ApplyName(item);
            return item;
        }

        private void ApplyName(Item item)
        {
            if (item == null)
                return;
            item.name = _config.DisplayNameUk;
            item.MarkDirty();
        }

        #endregion

        #region Mixing table cleanup

        private void RestoreMixingTables()
        {
            ItemDefinition fertilizer = ItemManager.FindItemDefinition("fertilizer");
            ItemDefinition carrier = ItemManager.FindItemDefinition(_config.Shortname);
            if (fertilizer == null && carrier == null)
                return;

            int n = 0;
            foreach (BaseNetworkable entity in BaseNetworkable.serverEntities)
            {
                MixingTable table = entity as MixingTable;
                ItemDefinition[] allowed = table?.inventory?.onlyAllowedItems;
                if (allowed == null || allowed.Length == 0)
                    continue;

                var keep = new List<ItemDefinition>(allowed.Length);
                bool changed = false;
                for (int i = 0; i < allowed.Length; i++)
                {
                    ItemDefinition def = allowed[i];
                    if (def == null)
                        continue;
                    if (def == fertilizer || def == carrier)
                    {
                        changed = true;
                        continue;
                    }
                    keep.Add(def);
                }

                if (!changed)
                    continue;

                table.inventory.onlyAllowedItems = keep.ToArray();
                n++;
            }

            if (n > 0)
                Puts("Mixing tables returned to the vanilla allow-list: " + n);
        }

        #endregion

        #region Hooks

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || !IsSaltpeter(item))
                return;
            if (!string.Equals(item.name, _config.DisplayNameUk, StringComparison.Ordinal))
                ApplyName(item);
        }

        private object CanStackItem(Item item, Item targetItem)
        {
            if (!_config.Enabled || item == null || targetItem == null)
                return null;

            bool a = IsSaltpeter(item);
            bool b = IsSaltpeter(targetItem);
            if (a != b)
                return false;
            return null;
        }

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !_config.BlockRecycler || !IsSaltpeter(item))
                return null;
            return false;
        }

        private object CanRecycle(Recycler recycler, Item item)
        {
            if (!_config.Enabled || !_config.BlockRecycler || !IsSaltpeter(item))
                return null;
            return false;
        }

        private object OnItemAction(Item item, string action, BasePlayer player)
        {
            if (!_config.Enabled || !IsSaltpeter(item))
                return null;
            if (action != null && action.Equals("drop", StringComparison.OrdinalIgnoreCase))
                return null;
            return false;
        }

        #endregion

        #region Carrier

        private void ApplyCarrierStack()
        {
            _carrierDef = ItemManager.FindItemDefinition(_config.Shortname);
            if (_carrierDef == null)
            {
                PrintWarning("Carrier item not found: " + _config.Shortname);
                return;
            }

            _carrierStackVanilla = _carrierDef.stackable;
            if (_carrierDef.stackable < CarrierStack)
            {
                _carrierDef.stackable = CarrierStack;
                Puts(_config.Shortname + " stack " + _carrierStackVanilla + " → " + CarrierStack);
            }
        }

        private void RestoreCarrierStack()
        {
            if (_carrierDef != null && _carrierStackVanilla > 0)
                _carrierDef.stackable = _carrierStackVanilla;
            _carrierDef = null;
            _carrierStackVanilla = -1;
        }

        private void MigratePaperSaltpeter()
        {
            int moved = 0;
            foreach (BasePlayer player in BasePlayer.allPlayerList)
            {
                if (player?.inventory == null) continue;
                moved += MigrateContainer(player.inventory.containerMain);
                moved += MigrateContainer(player.inventory.containerBelt);
                moved += MigrateContainer(player.inventory.containerWear);
            }

            if (moved > 0)
                Puts("Migrated " + moved + " paper saltpeter stacks onto " + _config.Shortname + ".");
        }

        private int MigrateContainer(ItemContainer container)
        {
            if (container?.itemList == null) return 0;
            var copy = new List<Item>(container.itemList);
            int moved = 0;
            for (int i = 0; i < copy.Count; i++)
            {
                Item item = copy[i];
                if (item?.info == null) continue;
                if (!item.info.shortname.Equals("paper", StringComparison.OrdinalIgnoreCase)) continue;
                if (item.skin != _config.SkinId) continue;

                int amount = item.amount;
                int slot = item.position;
                item.RemoveFromContainer();
                item.Remove();

                Item neu = CreateSaltpeter(amount);
                if (neu == null) continue;
                if (!neu.MoveToContainer(container, slot) && !neu.MoveToContainer(container))
                    neu.Drop(container.dropPosition, Vector3.zero);
                moved++;
            }
            return moved;
        }

        #endregion

        #region Craft menu API

        private List<Dictionary<string, object>> API_Recipes()
        {
            var list = new List<Dictionary<string, object>>();
            ItemDefinition carrier = ItemManager.FindItemDefinition(_config.Shortname);
            ItemDefinition gunpowder = ItemManager.FindItemDefinition("gunpowder");

            list.Add(new Dictionary<string, object>
            {
                ["key"] = "saltpeter",
                ["itemid"] = carrier != null ? carrier.itemid : 0,
                ["skin"] = _config.SkinId,
                ["name"] = _config.DisplayNameUk,
                ["description"] = "Кристалічна сіль. Хімічний компонент для виготовлення пороху.",
                ["info"] = "Разом із сіркою та деревним вугіллям дає повну порцію пороху. Креслення не потрібне.",
                ["time"] = _config.SaltpeterMixSeconds,
                ["amount"] = _config.SaltpeterOutput,
                ["workbench"] = _config.SaltpeterWorkbench,
                ["category"] = "resources",
                ["replaces"] = false,
                ["create"] = "saltpeter",
                ["ingredients"] = new List<Dictionary<string, object>>
                {
                    Ingredient("fertilizer", _config.SaltpeterFertilizer, 0UL, null),
                    Ingredient("charcoal", _config.SaltpeterCharcoal, 0UL, null)
                }
            });

            if (gunpowder != null)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["key"] = "gunpowder",
                    ["itemid"] = gunpowder.itemid,
                    ["skin"] = 0UL,
                    ["name"] = "Порох",
                    ["description"] = "Створюється на верстаку з деревного вугілля, сірки та селітри. Ключовий елемент усіх боєприпасів.",
                    ["info"] = "Креслення не потрібне.",
                    ["time"] = _config.GunpowderMixSeconds,
                    ["amount"] = _config.GunpowderOutput,
                    ["workbench"] = _config.GunpowderWorkbench,
                    ["category"] = "resources",
                    ["replaces"] = true,
                    ["create"] = "item",
                    ["ingredients"] = new List<Dictionary<string, object>>
                    {
                        Ingredient("charcoal", _config.GunpowderCharcoal, 0UL, null),
                        Ingredient("sulfur", _config.GunpowderSulfur, 0UL, null),
                        Ingredient(_config.Shortname, _config.GunpowderSaltpeter, _config.SkinId, _config.DisplayNameUk)
                    }
                });
            }

            return list;
        }

        private static Dictionary<string, object> Ingredient(string shortname, int amount, ulong skin, string name)
        {
            var row = new Dictionary<string, object>
            {
                ["shortname"] = shortname,
                ["amount"] = amount,
                ["skin"] = skin
            };
            if (!string.IsNullOrEmpty(name))
                row["name"] = name;
            return row;
        }

        private Item API_Create(int amount) => CreateSaltpeter(amount);

        /// <summary>AdmPanel spawn catalog entry.</summary>
        private Dictionary<string, object> API_AdminSpawn()
        {
            return new Dictionary<string, object>
            {
                ["id"] = "saltpeter",
                ["title"] = _config.DisplayNameUk,
                ["shortname"] = _config.Shortname,
                ["skin"] = _config.SkinId,
                ["amount"] = 10
            };
        }

        #endregion

        #region Commands

        private void CmdGive(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;
            if (!permission.UserHasPermission(player.UserIDString, PermAdmin) && !player.IsAdmin)
            {
                player.ChatMessage("Немає прав.");
                return;
            }

            int amount = 10;
            if (args != null && args.Length > 0)
                int.TryParse(args[0], out amount);
            amount = Mathf.Clamp(amount, 1, 1000);

            BasePlayer target = player;
            if (args != null && args.Length > 1)
            {
                BasePlayer found = BasePlayer.FindAwakeOrSleeping(args[1]);
                if (found != null)
                    target = found;
            }

            Item item = CreateSaltpeter(amount);
            if (item == null)
            {
                player.ChatMessage("Не вдалося створити селітру.");
                return;
            }

            if (!target.inventory.GiveItem(item))
                item.Drop(target.GetDropPosition(), target.GetDropVelocity());

            player.ChatMessage("Видано " + amount + "× " + _config.DisplayNameUk + " → " + target.displayName);
        }

        #endregion
    }
}
