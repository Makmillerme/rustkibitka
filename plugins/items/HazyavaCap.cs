using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Cap", "Hazyava", "1.0.0")]
    [Description("Кришка Газяви (skinned glue). API для пляшки / магазину.")]
    public class HazyavaCap : RustPlugin
    {
        private const string PermAdmin = "hazyavacap.admin";

        private Configuration _config;

        private class Configuration
        {
            public bool Enabled = true;
            public string CapShortname = "glue";
            public ulong CapSkinId = 3847465403UL;
            public string CapDisplayName = "Кришка Газяви";
            public bool BlockRecycler = true;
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

            if (string.IsNullOrEmpty(_config.CapShortname))
                _config.CapShortname = "glue";
            if (_config.CapSkinId == 0)
                _config.CapSkinId = 3847465403UL;
            if (string.IsNullOrEmpty(_config.CapDisplayName))
                _config.CapDisplayName = "Кришка Газяви";

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("hazyavacap", this, nameof(CmdGiveCap));
        }

        private void OnServerInitialized()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                RepairPlayerItems(player);
            foreach (BasePlayer player in BasePlayer.sleepingPlayerList)
                RepairPlayerItems(player);

            Puts("HazyavaCap v1.0.0: skin=" + _config.CapSkinId + " name=" + _config.CapDisplayName);
        }

        private void OnPlayerConnected(BasePlayer player) => RepairPlayerItems(player);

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

            ItemDefinition capInfo = ItemManager.FindItemDefinition(_config.CapShortname);
            if (capInfo == null)
                return;

            for (int i = 0; i < container.itemList.Count; i++)
            {
                Item item = container.itemList[i];
                if (item == null || item.skin != _config.CapSkinId)
                    continue;
                item.info = capInfo;
                ApplyName(item, _config.CapDisplayName);
            }
        }

        #region API (Plugin.Call)

        private bool IsCap(Item item)
        {
            return item?.info != null
                   && item.skin == _config.CapSkinId
                   && string.Equals(item.info.shortname, _config.CapShortname, System.StringComparison.OrdinalIgnoreCase);
        }

        private Item API_Create(int amount) => CreateCap(amount);

        /// <summary>AdmPanel spawn catalog entry.</summary>
        private Dictionary<string, object> API_AdminSpawn()
        {
            return new Dictionary<string, object>
            {
                ["id"] = "hazyavacap",
                ["title"] = _config.CapDisplayName,
                ["shortname"] = _config.CapShortname,
                ["skin"] = _config.CapSkinId,
                ["amount"] = 10
            };
        }

        private Item CreateCap(int amount = 1)
        {
            Item item = ItemManager.CreateByName(_config.CapShortname, Mathf.Max(1, amount), _config.CapSkinId);
            if (item == null)
            {
                PrintError("Failed to create cap shortname=" + _config.CapShortname);
                return null;
            }

            ApplyName(item, _config.CapDisplayName);
            return item;
        }

        /// <summary>Called by HazyavaBottle after drink.</summary>
        private void GiveCaps(BasePlayer player, int amount)
        {
            if (!_config.Enabled || player == null || player.IsDestroyed || !player.IsConnected)
                return;

            int n = Mathf.Max(1, amount);
            Item cap = CreateCap(n);
            if (cap == null)
                return;

            GiveToPlayer(player, cap);
            player.ChatMessage("Газява: +" + n + "× " + _config.CapDisplayName);
        }

        private string GetCapDisplayName() => _config?.CapDisplayName ?? "Кришка Газяви";

        private ulong GetCapSkinId() => _config?.CapSkinId ?? 3847465403UL;

        #endregion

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

        private void OnItemAddedToContainer(ItemContainer container, Item item)
        {
            if (!_config.Enabled || item == null)
                return;
            if (IsCap(item))
                ApplyName(item, _config.CapDisplayName);
        }

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            if (!_config.Enabled || !_config.BlockRecycler)
                return null;
            if (IsCap(item))
                return false;
            return null;
        }

        private object CanRecycle(Recycler recycler, Item item)
        {
            if (!_config.Enabled || !_config.BlockRecycler)
                return null;
            if (IsCap(item))
                return false;
            return null;
        }

        private void CmdGiveCap(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;
            if (!player.IsAdmin && !permission.UserHasPermission(player.UserIDString, PermAdmin))
            {
                player.ChatMessage("Немає доступу.");
                return;
            }

            int amount = 1;
            if (args != null && args.Length >= 1)
                int.TryParse(args[0], out amount);
            amount = Mathf.Clamp(amount, 1, 100);

            Item item = CreateCap(amount);
            if (item == null)
            {
                player.ChatMessage("Не вдалося створити кришку.");
                return;
            }

            GiveToPlayer(player, item);
            player.ChatMessage("Видано: " + _config.CapDisplayName + " ×" + amount);
        }
    }
}
