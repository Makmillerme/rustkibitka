using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Loot Rates", "Hazyava", "1.2.0")]
    [Description("1.5x components + random blueprint counts/chances by container tier.")]
    public class LootRates : RustPlugin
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

        /// <summary>WB0–1 = small, WB2 = mid, WB3 = tier3 (\"books\").</summary>
        private class BlueprintRules
        {
            public int MinSmall = 0;
            public int MaxSmall = 0;
            /// <summary>If any small BP spawned: P to keep (else strip all small).</summary>
            public float ChanceSmall = 1f;

            public int MinMid = 0;
            public int MaxMid = 0;
            public float ChanceMid = 0f;

            public int MinTier3 = 0;
            public int MaxTier3 = 0;
            public float ChanceTier3 = 0f;

            /// <summary>Elite/top: keep either mid OR tier3 packs, not both.</summary>
            public bool ExclusiveMidOrTier3 = false;
            /// <summary>When mid/T3 kept, strip or heavily limit smalls.</summary>
            public bool PreferNoSmallWhenHigher = false;
        }

        private class Configuration
        {
            // Vanilla crate/barrel loot (2026-12-01). Gazyava bottles are injected by HazyavaBottle, independent of this plugin.
            public bool Enabled = false;
            public float ComponentMultiplier = 1.5f;
            public bool ScaleComponents = true;
            public bool CapBlueprints = true;
            public int MinComponentAmount = 1;

            // ~1.5× vanilla feel: random counts in ranges below.
            public BlueprintRules Barrel = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 1, ChanceSmall = 1f
            };

            public BlueprintRules NormalCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 3, ChanceSmall = 1f,
                MinMid = 1, MaxMid = 1, ChanceMid = 0.22f
            };

            public BlueprintRules MilitaryCrate = new BlueprintRules
            {
                MinSmall = 2, MaxSmall = 5, ChanceSmall = 1f,
                MinMid = 1, MaxMid = 3, ChanceMid = 0.40f,
                MinTier3 = 1, MaxTier3 = 1, ChanceTier3 = 0.28f,
                PreferNoSmallWhenHigher = true
            };

            public BlueprintRules EliteCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 2, ChanceSmall = 0.12f,
                MinMid = 2, MaxMid = 5, ChanceMid = 1f,
                MinTier3 = 2, MaxTier3 = 3, ChanceTier3 = 1f,
                ExclusiveMidOrTier3 = true,
                PreferNoSmallWhenHigher = true
            };

            public BlueprintRules TopCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 2, ChanceSmall = 0.08f,
                MinMid = 2, MaxMid = 5, ChanceMid = 1f,
                MinTier3 = 2, MaxTier3 = 3, ChanceTier3 = 1f,
                ExclusiveMidOrTier3 = true,
                PreferNoSmallWhenHigher = true
            };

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

            // Force new balance (old MaxSmall-only caps produced fixed vanilla stacks).
            _config.Barrel = new BlueprintRules { MinSmall = 1, MaxSmall = 1, ChanceSmall = 1f };
            _config.NormalCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 3, ChanceSmall = 1f,
                MinMid = 1, MaxMid = 1, ChanceMid = 0.22f
            };
            _config.MilitaryCrate = new BlueprintRules
            {
                MinSmall = 2, MaxSmall = 5, ChanceSmall = 1f,
                MinMid = 1, MaxMid = 3, ChanceMid = 0.40f,
                MinTier3 = 1, MaxTier3 = 1, ChanceTier3 = 0.28f,
                PreferNoSmallWhenHigher = true
            };
            _config.EliteCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 2, ChanceSmall = 0.12f,
                MinMid = 2, MaxMid = 5, ChanceMid = 1f,
                MinTier3 = 2, MaxTier3 = 3, ChanceTier3 = 1f,
                ExclusiveMidOrTier3 = true,
                PreferNoSmallWhenHigher = true
            };
            _config.TopCrate = new BlueprintRules
            {
                MinSmall = 1, MaxSmall = 2, ChanceSmall = 0.08f,
                MinMid = 2, MaxMid = 5, ChanceMid = 1f,
                MinTier3 = 2, MaxTier3 = 3, ChanceTier3 = 1f,
                ExclusiveMidOrTier3 = true,
                PreferNoSmallWhenHigher = true
            };

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            Puts("LootRates v1.2.0: components x" + _config.ComponentMultiplier
                 + " + BP random ranges (normal 1-3, mil 2-5, top mid XOR books)");
        }

        private void OnLootSpawn(LootContainer container)
        {
            if (!_config.Enabled || container == null || container.IsDestroyed)
                return;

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
                ApplyBlueprintRules(inv, RulesFor(tier));

            inv.MarkDirty();
        }

        private BlueprintRules RulesFor(LootTier tier)
        {
            switch (tier)
            {
                case LootTier.Barrel: return _config.Barrel;
                case LootTier.NormalCrate: return _config.NormalCrate;
                case LootTier.MilitaryCrate: return _config.MilitaryCrate;
                case LootTier.EliteCrate: return _config.EliteCrate;
                case LootTier.TopCrate: return _config.TopCrate;
                default: return new BlueprintRules();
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

        private void ApplyBlueprintRules(ItemContainer inv, BlueprintRules rules)
        {
            if (rules == null || inv?.itemList == null)
                return;

            List<Item> small = new List<Item>();
            List<Item> mid = new List<Item>();
            List<Item> tier3 = new List<Item>();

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

            if (rules.ExclusiveMidOrTier3)
            {
                ApplyExclusiveMidOrTier3(inv, small, mid, tier3, rules);
                return;
            }

            ReshapeCategory(inv, small, rules.MinSmall, rules.MaxSmall, rules.ChanceSmall);
            ReshapeCategory(inv, mid, rules.MinMid, rules.MaxMid, rules.ChanceMid);
            ReshapeCategory(inv, tier3, rules.MinTier3, rules.MaxTier3, rules.ChanceTier3);

            if (rules.PreferNoSmallWhenHigher)
            {
                // Re-scan after reshape.
                bool hasHigher = CategoryStillPresent(inv, 2) || CategoryStillPresent(inv, 3);
                if (hasHigher)
                    StripCategory(inv, 0, 1);
            }
        }

        private void ApplyExclusiveMidOrTier3(
            ItemContainer inv,
            List<Item> small,
            List<Item> mid,
            List<Item> tier3,
            BlueprintRules rules)
        {
            bool hasMid = mid.Count > 0;
            bool hasT3 = tier3.Count > 0;

            // Prefer mid OR books (WB3), not both. If neither spawned, nothing to do for higher tiers.
            bool pickTier3;
            if (hasMid && hasT3)
                pickTier3 = UnityEngine.Random.value < 0.55f; // slight bias to "books" on top loot
            else if (hasT3)
                pickTier3 = true;
            else if (hasMid)
                pickTier3 = false;
            else
                pickTier3 = false;

            if (pickTier3)
            {
                StripList(mid);
                ReshapeCategory(inv, tier3, rules.MinTier3, rules.MaxTier3, rules.ChanceTier3);
            }
            else if (hasMid)
            {
                StripList(tier3);
                ReshapeCategory(inv, mid, rules.MinMid, rules.MaxMid, rules.ChanceMid);
            }
            else
            {
                StripList(mid);
                StripList(tier3);
            }

            // Smalls rare on elite/top.
            if (rules.PreferNoSmallWhenHigher && (CategoryStillPresent(inv, 2) || CategoryStillPresent(inv, 3)))
            {
                if (UnityEngine.Random.value > rules.ChanceSmall)
                    StripList(small);
                else
                    ReshapeCategory(inv, small, rules.MinSmall, rules.MaxSmall, 1f);
            }
            else
            {
                ReshapeCategory(inv, small, rules.MinSmall, rules.MaxSmall, rules.ChanceSmall);
            }
        }

        private bool CategoryStillPresent(ItemContainer inv, int minWb)
        {
            if (inv?.itemList == null)
                return false;
            for (int i = 0; i < inv.itemList.Count; i++)
            {
                Item item = inv.itemList[i];
                if (!IsBlueprint(item))
                    continue;
                int wb = BlueprintWorkbenchLevel(item);
                if (minWb >= 3)
                {
                    if (wb >= 3) return true;
                }
                else if (minWb >= 2)
                {
                    if (wb == 2) return true;
                }
                else
                {
                    if (wb <= 1) return true;
                }
            }
            return false;
        }

        private void StripCategory(ItemContainer inv, int wbMin, int wbMaxInclusive)
        {
            if (inv?.itemList == null)
                return;
            foreach (Item item in inv.itemList.ToList())
            {
                if (!IsBlueprint(item))
                    continue;
                int wb = BlueprintWorkbenchLevel(item);
                if (wb < wbMin || wb > wbMaxInclusive)
                    continue;
                item.RemoveFromContainer();
                item.Remove();
            }
        }

        private static void StripList(List<Item> list)
        {
            if (list == null)
                return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Item item = list[i];
                list.RemoveAt(i);
                item?.RemoveFromContainer();
                item?.Remove();
            }
        }

        /// <summary>
        /// If category spawned: with Chance keep and reshape count into [min,max]; else strip.
        /// Expanding clones an existing BP (same blueprintTarget).
        /// </summary>
        private void ReshapeCategory(ItemContainer inv, List<Item> list, int min, int max, float chance)
        {
            if (list == null || list.Count == 0)
                return;

            min = Mathf.Max(0, min);
            max = Mathf.Max(min, max);
            chance = Mathf.Clamp01(chance);

            if (max <= 0 || UnityEngine.Random.value > chance)
            {
                StripList(list);
                return;
            }

            int target = UnityEngine.Random.Range(min, max + 1);
            if (target <= 0)
            {
                StripList(list);
                return;
            }

            if (list.Count > target)
            {
                for (int i = list.Count - 1; i >= target; i--)
                {
                    Item item = list[i];
                    list.RemoveAt(i);
                    item?.RemoveFromContainer();
                    item?.Remove();
                }
                return;
            }

            while (list.Count < target)
            {
                Item donor = list[UnityEngine.Random.Range(0, list.Count)];
                Item clone = CloneBlueprint(donor);
                if (clone == null)
                    break;
                if (!clone.MoveToContainer(inv))
                {
                    clone.Remove();
                    break;
                }
                list.Add(clone);
            }
        }

        private static Item CloneBlueprint(Item donor)
        {
            if (donor?.info == null)
                return null;

            Item clone = ItemManager.Create(donor.info, 1, donor.skin);
            if (clone == null)
                return null;

            clone.blueprintTarget = donor.blueprintTarget;
            if (donor.instanceData != null)
                clone.instanceData = donor.instanceData;
            return clone;
        }
    }
}
