using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("AntiradSyringe", "rustkibitka", "1.0.4")]
    [Description("Антирадіаційний шприц: скін звичайного шприца і крафт у /craft.")]
    public class AntiradSyringe : RustPlugin
    {
        private const string PermAdmin = "antiradsyringe.admin";
        private const string SyringeShortname = "syringe.medical";
        private const string PillsShortname = "antiradpills";
        private const ulong DefaultSkinId = 3849050205UL;

        private ConfigData _config;

        private class ConfigData
        {
            public bool Enabled = true;
            public ulong SkinId = DefaultSkinId;
            public string DisplayName = "Антирадіаційний шприц";
            public int SyringeCost = 1;
            public int PillsCost = 2;
            public int Output = 1;
            public float CraftSeconds = 5f;
            public int Workbench = 2;
        }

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
                PrintWarning("Config broken — recreating defaults.");
                _config = new ConfigData();
            }

            if (_config.SkinId == 0)
                _config.SkinId = DefaultSkinId;
            if (string.IsNullOrEmpty(_config.DisplayName))
                _config.DisplayName = "Антирадіаційний шприц";
            _config.SyringeCost = Mathf.Max(1, _config.SyringeCost);
            _config.PillsCost = Mathf.Max(1, _config.PillsCost);
            _config.Output = Mathf.Max(1, _config.Output);
            _config.CraftSeconds = Mathf.Max(0.1f, _config.CraftSeconds);
            _config.Workbench = Mathf.Max(0, _config.Workbench);
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("giveantirad", this, nameof(CmdGive));
        }

        private bool IsAntirad(Item item)
        {
            return item?.info != null
                   && item.info.shortname.Equals(SyringeShortname, StringComparison.OrdinalIgnoreCase)
                   && item.skin == _config.SkinId;
        }

        private Item CreateSyringe(int amount)
        {
            ItemDefinition def = ItemManager.FindItemDefinition(SyringeShortname);
            int stack = def != null && def.stackable > 0 ? def.stackable : 1;
            int give = Mathf.Clamp(amount, 1, stack);
            Item item = ItemManager.CreateByName(SyringeShortname, give, _config.SkinId);
            if (item == null)
            {
                PrintError("Failed to create antirad syringe.");
                return null;
            }

            item.name = _config.DisplayName;
            item.MarkDirty();
            return item;
        }

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || !IsAntirad(item))
                return;
            if (!string.Equals(item.name, _config.DisplayName, StringComparison.Ordinal))
            {
                item.name = _config.DisplayName;
                item.MarkDirty();
            }
        }

        private object CanStackItem(Item item, Item targetItem)
        {
            if (!_config.Enabled || item == null || targetItem == null)
                return null;
            if (IsAntirad(item) != IsAntirad(targetItem))
                return false;
            return null;
        }

        private List<Dictionary<string, object>> API_Recipes()
        {
            ItemDefinition syringe = ItemManager.FindItemDefinition(SyringeShortname);
            if (syringe == null)
                return new List<Dictionary<string, object>>();

            return new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>
                {
                    ["key"] = "antirad-syringe",
                    ["itemid"] = syringe.itemid,
                    ["skin"] = _config.SkinId,
                    ["name"] = _config.DisplayName,
                    ["description"] = "Шприц із червоним маркуванням. Лікує так само, як звичайний.",
                    ["info"] = "Креслення не потрібне.",
                    ["time"] = _config.CraftSeconds,
                    ["amount"] = _config.Output,
                    ["workbench"] = _config.Workbench,
                    ["category"] = "medical",
                    ["replaces"] = false,
                    ["create"] = "AntiradSyringe",
                    ["ingredients"] = new List<Dictionary<string, object>>
                    {
                        Ingredient(SyringeShortname, _config.SyringeCost, 0UL, null, true),
                        Ingredient(PillsShortname, _config.PillsCost, 0UL, null, true)
                    }
                }
            };
        }

        private static Dictionary<string, object> Ingredient(string shortname, int amount, ulong skin, string name, bool strict)
        {
            var row = new Dictionary<string, object>
            {
                ["shortname"] = shortname,
                ["amount"] = amount,
                ["skin"] = skin,
                ["strict"] = strict
            };
            if (!string.IsNullOrEmpty(name))
                row["name"] = name;
            return row;
        }

        private Item API_Create(int amount) => CreateSyringe(amount);

        /// <summary>AdmPanel spawn catalog entry.</summary>
        private Dictionary<string, object> API_AdminSpawn()
        {
            return new Dictionary<string, object>
            {
                ["id"] = "antirad",
                ["title"] = _config.DisplayName,
                ["shortname"] = SyringeShortname,
                ["skin"] = _config.SkinId,
                ["amount"] = 1
            };
        }

        private void CmdGive(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;
            if (!permission.UserHasPermission(player.UserIDString, PermAdmin) && !player.IsAdmin)
            {
                player.ChatMessage("Немає прав.");
                return;
            }

            int amount = 1;
            if (args != null && args.Length > 0)
                int.TryParse(args[0], out amount);
            amount = Mathf.Clamp(amount, 1, 20);

            Item item = CreateSyringe(amount);
            if (item == null)
            {
                player.ChatMessage("Не вдалося створити шприц.");
                return;
            }

            if (!player.inventory.GiveItem(item))
                item.Drop(player.GetDropPosition(), player.GetDropVelocity());
            player.ChatMessage("Видано " + item.amount + "× " + _config.DisplayName);
        }
    }
}
