using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("GoldNugget", "rustkibitka", "1.0.0")]
    [Description("Золотий самородок — окремий скін вуглинки. Селітру не змінює.")]
    public class GoldNugget : RustPlugin
    {
        private const string PermAdmin = "goldnugget.admin";
        private const string CarrierShortname = "coal";
        private const ulong DefaultSkinId = 3849049352UL;

        private ConfigData _config;

        private class ConfigData
        {
            public bool Enabled = true;
            public ulong SkinId = DefaultSkinId;
            public string DisplayName = "Золотий самородок";
            public float ChancePercent = 1.5f;
            public List<string> Ores = new List<string> { "metal.ore", "sulfur.ore", "stones" };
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
                _config.DisplayName = "Золотий самородок";
            if (_config.Ores == null || _config.Ores.Count == 0)
                _config.Ores = new List<string> { "metal.ore", "sulfur.ore", "stones" };
            _config.ChancePercent = Mathf.Clamp(_config.ChancePercent, 0f, 100f);
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("givenugget", this, nameof(CmdGive));
            cmd.AddChatCommand("givegold", this, nameof(CmdGive));
        }

        private bool IsNugget(Item item)
        {
            return item?.info != null
                   && item.info.shortname.Equals(CarrierShortname, StringComparison.OrdinalIgnoreCase)
                   && item.skin == _config.SkinId;
        }

        private bool IsOre(Item item)
        {
            if (item?.info == null || _config.Ores == null)
                return false;
            for (int i = 0; i < _config.Ores.Count; i++)
            {
                if (item.info.shortname.Equals(_config.Ores[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private Item API_Create(int amount) => CreateNugget(amount);

        /// <summary>AdmPanel spawn catalog entry.</summary>
        private Dictionary<string, object> API_AdminSpawn()
        {
            return new Dictionary<string, object>
            {
                ["id"] = "goldnugget",
                ["title"] = _config.DisplayName,
                ["shortname"] = CarrierShortname,
                ["skin"] = _config.SkinId,
                ["amount"] = 1
            };
        }

        private Item CreateNugget(int amount)
        {
            Item item = ItemManager.CreateByName(CarrierShortname, Mathf.Max(1, amount), _config.SkinId);
            if (item == null)
            {
                PrintError("Failed to create gold nugget.");
                return null;
            }

            item.name = _config.DisplayName;
            item.MarkDirty();
            return item;
        }

        private void GiveNugget(BasePlayer player, int amount)
        {
            Item item = CreateNugget(amount);
            if (item == null || player == null)
                return;
            if (!player.inventory.GiveItem(item))
                item.Drop(player.GetDropPosition(), player.GetDropVelocity());
        }

        private void TryDrop(BasePlayer player, Item gathered)
        {
            if (!_config.Enabled || player == null || !IsOre(gathered))
                return;
            if (_config.ChancePercent <= 0f)
                return;
            if (UnityEngine.Random.Range(0f, 100f) >= _config.ChancePercent)
                return;

            GiveNugget(player, 1);
            player.ChatMessage("У руді блиснув " + _config.DisplayName.ToLower() + ".");
        }

        private void OnDispenserGather(ResourceDispenser dispenser, BasePlayer player, Item item) => TryDrop(player, item);

        private void OnDispenserBonus(ResourceDispenser dispenser, BasePlayer player, Item item) => TryDrop(player, item);

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || !IsNugget(item))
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
            if (IsNugget(item) != IsNugget(targetItem))
                return false;
            return null;
        }

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !IsNugget(item))
                return null;
            return false;
        }

        private object CanRecycle(Recycler recycler, Item item)
        {
            if (!_config.Enabled || !IsNugget(item))
                return null;
            return false;
        }

        private object OnItemAction(Item item, string action, BasePlayer player)
        {
            if (!_config.Enabled || !IsNugget(item))
                return null;
            if (action != null && action.Equals("drop", StringComparison.OrdinalIgnoreCase))
                return null;
            return false;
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
            amount = Mathf.Clamp(amount, 1, 100);

            BasePlayer target = player;
            if (args != null && args.Length > 1)
            {
                BasePlayer found = BasePlayer.FindAwakeOrSleeping(args[1]);
                if (found != null)
                    target = found;
            }

            GiveNugget(target, amount);
            player.ChatMessage("Видано " + amount + "× " + _config.DisplayName + " → " + target.displayName);
        }
    }
}
