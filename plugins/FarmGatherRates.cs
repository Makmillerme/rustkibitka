using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Farm Gather Rates", "FarmKibitka", "1.0.0")]
    [Description("Server-wide gather multiplier for ore, wood, cloth, collectibles, crops.")]
    public class FarmGatherRates : RustPlugin
    {
        private Configuration _config;

        private class Configuration
        {
            public bool Enabled = true;
            /// <summary>Global multiplier when shortname is not listed below.</summary>
            public float DefaultMultiplier = 2f;
            public int MinAmount = 1;
            public bool ScaleDispenserGather = true;
            public bool ScaleDispenserBonus = true;
            public bool ScaleCollectibles = true;
            public bool ScaleGrowables = true;
            public bool ScaleQuarry = true;
            /// <summary>Optional per-item overrides (shortname → multiplier).</summary>
            public Dictionary<string, float> PerResource = new Dictionary<string, float>
            {
                { "wood", 2f },
                { "stones", 2f },
                { "metal.ore", 2f },
                { "hq.metal.ore", 2f },
                { "sulfur.ore", 2f },
                { "cloth", 2f },
                { "leather", 2f },
                { "fat.animal", 2f },
                { "bone.fragments", 2f },
                { "crude.oil", 2f },
                { "diesel_barrel", 2f }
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

            if (_config.DefaultMultiplier < 0.01f)
                _config.DefaultMultiplier = 2f;
            if (_config.MinAmount < 1)
                _config.MinAmount = 1;
            if (_config.PerResource == null)
                _config.PerResource = new Dictionary<string, float>();

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            Puts("FarmGatherRates v1.0.0: default x" + _config.DefaultMultiplier + " enabled=" + _config.Enabled);
        }

        private void Init()
        {
            cmd.AddChatCommand("gatherrate", this, nameof(CmdStatus));
            cmd.AddChatCommand("grate", this, nameof(CmdStatus));
        }

        private void CmdStatus(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            player.ChatMessage(
                "Gather rates: " + (_config.Enabled ? "ON" : "OFF") +
                " | default x" + _config.DefaultMultiplier);
        }

        private float MultiplierFor(Item item)
        {
            if (item?.info == null)
                return _config.DefaultMultiplier;

            string sn = item.info.shortname;
            float mult;
            if (!string.IsNullOrEmpty(sn) && _config.PerResource.TryGetValue(sn, out mult))
                return mult;

            return _config.DefaultMultiplier;
        }

        private float MultiplierForShortname(string shortname)
        {
            float mult;
            if (!string.IsNullOrEmpty(shortname) && _config.PerResource.TryGetValue(shortname, out mult))
                return mult;
            return _config.DefaultMultiplier;
        }

        private void ScaleItem(Item item)
        {
            if (item == null || !_config.Enabled)
                return;

            float mult = MultiplierFor(item);
            if (mult <= 0f || Mathf.Approximately(mult, 1f))
                return;

            int scaled = Mathf.Max(_config.MinAmount, Mathf.RoundToInt(item.amount * mult));
            item.amount = scaled;
            item.MarkDirty();
        }

        // Trees, ore nodes, animal corpses, etc.
        private void OnDispenserGather(ResourceDispenser dispenser, BasePlayer player, Item item)
        {
            if (!_config.Enabled || !_config.ScaleDispenserGather)
                return;
            ScaleItem(item);
        }

        // Bonus drop when a node/tree is finished.
        private void OnDispenserBonus(ResourceDispenser dispenser, BasePlayer player, Item item)
        {
            if (!_config.Enabled || !_config.ScaleDispenserBonus)
                return;
            ScaleItem(item);
        }

        // Hemp, mushrooms, berries, stone piles on ground, etc.
        private object OnCollectiblePickup(CollectibleEntity collectible, BasePlayer player)
        {
            if (!_config.Enabled || !_config.ScaleCollectibles || collectible?.itemList == null)
                return null;

            foreach (ItemAmount entry in collectible.itemList)
            {
                if (entry == null || entry.itemDef == null)
                    continue;

                float mult = MultiplierForShortname(entry.itemDef.shortname);
                if (mult <= 0f || Mathf.Approximately(mult, 1f))
                    continue;

                entry.amount = Mathf.Max(_config.MinAmount, Mathf.RoundToInt(entry.amount * mult));
            }

            return null;
        }

        // Planter / wild growables (corn, pumpkin, hemp plants, etc.).
        private void OnGrowableGathered(GrowableEntity plant, Item item, BasePlayer player)
        {
            if (!_config.Enabled || !_config.ScaleGrowables)
                return;
            ScaleItem(item);
        }

        // Mining quarries / excavator output.
        private void OnQuarryGather(MiningQuarry quarry, Item item)
        {
            if (!_config.Enabled || !_config.ScaleQuarry)
                return;
            ScaleItem(item);
        }
    }
}
