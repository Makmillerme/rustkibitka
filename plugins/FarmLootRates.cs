using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Farm Loot Rates", "FarmKibitka", "1.1.0")]
    [Description("1.5x components from barrels/crates + blueprint caps by container tier.")]
    public class FarmLootRates : RustPlugin
    {
        private Configuration _config;

        private enum LootTier
        {
            Ignore = 0,
            Barrel = 1,
            NormalCrate = 2,
            MilitaryCrate = 3,
            EliteCrate = 4,
            TopCrate = 5
        }

        private class BlueprintCaps
        {
            /// <summary>Workbench 0–1 blueprints.</summary>
            public int MaxSmall = 0;
            /// <summary>Workbench 2 blueprints.</summary>
            public int MaxLarge = 0;
            /// <summary>Workbench 3 blueprints.</summary>
            public int MaxTier3 = 0;
            /// <summary>If WB2/WB3 present, tighten small BP count.</summary>
            public bool PreferLargeWhenPresent = false;
        }

        private class Configuration
        {
            public bool Enabled = true;
            public float ComponentMultiplier = 1.5f;
            public bool ScaleComponents = true;
            public bool CapBlueprints = true;
            public int MinComponentAmount = 1;

            public BlueprintCaps Barrel = new BlueprintCaps { MaxSmall = 1, MaxLarge = 0, MaxTier3 = 0 };
            public BlueprintCaps NormalCrate = new BlueprintCaps { MaxSmall = 4, MaxLarge = 0, MaxTier3 = 0 };
            // Military: up to 5 small / 2× WB2 / max 1× WB3
            public BlueprintCaps MilitaryCrate = new BlueprintCaps { MaxSmall = 5, MaxLarge = 2, MaxTier3 = 1, PreferLargeWhenPresent = true };
            // Elite: up to 6 small / 2× WB2 / 2–3× WB3 (cap 3)
            public BlueprintCaps EliteCrate = new BlueprintCaps { MaxSmall = 6, MaxLarge = 2, MaxTier3 = 3, PreferLargeWhenPresent = true };
            // Locked / Bradley / Heli / supply: up to 8 small / 3× WB2 / 3× WB3
            public BlueprintCaps TopCrate = new BlueprintCaps { MaxSmall = 8, MaxLarge = 3, MaxTier3 = 3, PreferLargeWhenPresent = true };

            /// <summary>Substring match on prefab shortname (lowercase).</summary>
            public List<string> BarrelPrefabs = new List<string>
            {
                "loot_barrel", "loot-barrel", "oil_barrel", "oil-barrel"
            };

            public List<string> NormalCratePrefabs = new List<string>
            {
                "crate_normal", "crate_basic", "crate_tools", "crate_food", "crate_medical",
                "trash-pile", "loot_trash", "minecart", "wagon_crate", "underwater_loot"
            };

            public List<string> MilitaryCratePrefabs = new List<string>
            {
                "crate_normal_2", "crate_military", "military"
            };

            public List<string> EliteCratePrefabs = new List<string>
            {
                "crate_elite", "elite"
            };

            public List<string> TopCratePrefabs = new List<string>
            {
                "codelockedhackablecrate", "hackablecrate", "heli_crate", "bradley_crate",
                "supply_drop", "diveresults", "lockedcrate"
            };

            /// <summary>Extra shortnames treated as components even if category differs.</summary>
            public List<string> ExtraComponentShortnames = new List<string>
            {
                "gears", "metalblade", "metalpipe", "metalspring", "sewingkit",
                "sheetmetal", "roadsigns", "rope", "tarp", "techparts",
                "riflebody", "smgbody", "semibody", "targeting.computer", "cctv.camera"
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

            if (_config.ComponentMultiplier < 0.1f)
                _config.ComponentMultiplier = 1.5f;
            if (_config.MinComponentAmount < 1)
                _config.MinComponentAmount = 1;

            _config.Barrel = _config.Barrel ?? new BlueprintCaps { MaxSmall = 1 };
            _config.NormalCrate = _config.NormalCrate ?? new BlueprintCaps { MaxSmall = 4 };
            _config.MilitaryCrate = _config.MilitaryCrate ?? new BlueprintCaps { MaxSmall = 5, MaxLarge = 2, MaxTier3 = 1, PreferLargeWhenPresent = true };
            _config.EliteCrate = _config.EliteCrate ?? new BlueprintCaps { MaxSmall = 6, MaxLarge = 2, MaxTier3 = 3, PreferLargeWhenPresent = true };
            _config.TopCrate = _config.TopCrate ?? new BlueprintCaps { MaxSmall = 8, MaxLarge = 3, MaxTier3 = 3, PreferLargeWhenPresent = true };

            // Enforce T3 caps even if an older config JSON omitted MaxTier3.
            EnsureTier3Defaults(_config.Barrel, 0);
            EnsureTier3Defaults(_config.NormalCrate, 0);
            EnsureTier3Defaults(_config.MilitaryCrate, 1);
            EnsureTier3Defaults(_config.EliteCrate, 3);
            EnsureTier3Defaults(_config.TopCrate, 3);

            SaveConfig();
        }

        private static void EnsureTier3Defaults(BlueprintCaps caps, int defaultMax)
        {
            if (caps == null)
                return;
            caps.MaxTier3 = Mathf.Max(0, defaultMax);
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            Puts("FarmLootRates v1.1.0: components x" + _config.ComponentMultiplier + " + BP caps (T3 military/elite/top)");
        }

        private void OnLootSpawn(LootContainer container)
        {
            if (!_config.Enabled || container == null || container.IsDestroyed)
                return;

            // Loot fills the same frame — adjust next tick.
            NextTick(() => ProcessContainer(container));
        }

        private void ProcessContainer(LootContainer container)
        {
            if (container == null || container.IsDestroyed)
                return;

            ItemContainer inv = container.inventory;
            if (inv?.itemList == null || inv.itemList.Count == 0)
                return;

            LootTier tier = Classify(container);
            if (tier == LootTier.Ignore)
                return;

            if (_config.ScaleComponents)
                ScaleComponents(inv);

            if (_config.CapBlueprints)
                CapBlueprints(inv, CapsFor(tier));

            inv.MarkDirty();
        }

        private BlueprintCaps CapsFor(LootTier tier)
        {
            switch (tier)
            {
                case LootTier.Barrel: return _config.Barrel;
                case LootTier.NormalCrate: return _config.NormalCrate;
                case LootTier.MilitaryCrate: return _config.MilitaryCrate;
                case LootTier.EliteCrate: return _config.EliteCrate;
                case LootTier.TopCrate: return _config.TopCrate;
                default: return new BlueprintCaps();
            }
        }

        private LootTier Classify(LootContainer container)
        {
            string prefab = (container.ShortPrefabName ?? string.Empty).ToLowerInvariant();
            if (string.IsNullOrEmpty(prefab))
                prefab = (container.PrefabName ?? string.Empty).ToLowerInvariant();

            if (MatchesAny(prefab, _config.TopCratePrefabs))
                return LootTier.TopCrate;
            if (MatchesAny(prefab, _config.EliteCratePrefabs))
                return LootTier.EliteCrate;
            if (MatchesAny(prefab, _config.MilitaryCratePrefabs))
                return LootTier.MilitaryCrate;
            if (MatchesAny(prefab, _config.BarrelPrefabs))
                return LootTier.Barrel;
            if (MatchesAny(prefab, _config.NormalCratePrefabs))
                return LootTier.NormalCrate;

            // Generic crate_/barrel fallback.
            if (prefab.Contains("barrel"))
                return LootTier.Barrel;
            if (prefab.Contains("crate") || prefab.Contains("loot"))
                return LootTier.NormalCrate;

            return LootTier.Ignore;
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
                if (prefab.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private bool IsComponentItem(Item item)
        {
            if (item?.info == null)
                return false;

            if (item.info.category == ItemCategory.Component)
                return true;

            string sn = item.info.shortname;
            if (string.IsNullOrEmpty(sn) || _config.ExtraComponentShortnames == null)
                return false;

            for (int i = 0; i < _config.ExtraComponentShortnames.Count; i++)
            {
                if (string.Equals(sn, _config.ExtraComponentShortnames[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private void ScaleComponents(ItemContainer inv)
        {
            float mult = _config.ComponentMultiplier;
            if (mult <= 0f || Mathf.Approximately(mult, 1f))
                return;

            // Copy list — we only change amounts.
            List<Item> items = inv.itemList.ToList();
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item == null || IsBlueprint(item) || !IsComponentItem(item))
                    continue;

                int scaled = Mathf.Max(_config.MinComponentAmount, Mathf.RoundToInt(item.amount * mult));
                if (scaled == item.amount)
                    continue;

                item.amount = scaled;
                item.MarkDirty();
            }
        }

        private static bool IsBlueprint(Item item)
        {
            if (item == null)
                return false;
            if (item.IsBlueprint())
                return true;
            return item.blueprintTarget != 0;
        }

        private static int BlueprintWorkbenchLevel(Item item)
        {
            if (!IsBlueprint(item))
                return 0;

            ItemDefinition target = ItemManager.FindItemDefinition(item.blueprintTarget);
            if (target?.Blueprint == null)
                return 0;

            return target.Blueprint.workbenchLevelRequired;
        }

        private void CapBlueprints(ItemContainer inv, BlueprintCaps caps)
        {
            if (caps == null)
                return;

            List<Item> small = new List<Item>();
            List<Item> mid = new List<Item>();   // WB2
            List<Item> tier3 = new List<Item>(); // WB3

            foreach (Item item in inv.itemList.ToList())
            {
                if (!IsBlueprint(item))
                    continue;

                int wb = BlueprintWorkbenchLevel(item);
                if (wb >= 3)
                    tier3.Add(item);
                else if (wb >= 2)
                    mid.Add(item);
                else
                    small.Add(item);
            }

            int maxSmall = Mathf.Max(0, caps.MaxSmall);
            int maxMid = Mathf.Max(0, caps.MaxLarge);
            int maxT3 = Mathf.Max(0, caps.MaxTier3);

            // Always enforce T3 / WB2 caps first.
            TrimList(tier3, maxT3);
            TrimList(mid, maxMid);

            bool hasHigher = mid.Count > 0 || tier3.Count > 0;
            if (caps.PreferLargeWhenPresent && hasHigher)
            {
                int smallWhenHigher = Mathf.Max(0, maxSmall / 2);
                TrimList(small, smallWhenHigher);
                return;
            }

            TrimList(small, maxSmall);
        }

        private static void TrimList(List<Item> list, int keep)
        {
            if (list == null || list.Count <= keep)
                return;

            // Remove from the end (later loot slots) first.
            for (int i = list.Count - 1; i >= keep; i--)
            {
                Item item = list[i];
                list.RemoveAt(i);
                item?.RemoveFromContainer();
                item?.Remove();
            }
        }
    }
}
