using System;
using System.Collections.Generic;

namespace Oxide.Plugins
{
    [Info("Stacks", "Hazyava", "1.1.4")]
    [Description("Farm stacks: MF 5000; HQM 1000; med 2x; fuels; components 50.")]
    public class Stacks : RustPlugin
    {
        private Configuration _config;
        private readonly Dictionary<string, int> _original = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private class Configuration
        {
            public bool Enabled = true;
            public int DefaultStack = 5000;
            public int ComponentStack = 50;
            public Dictionary<string, int> Stacks = new Dictionary<string, int>
            {
                { "wood", 5000 },
                { "stones", 5000 },
                { "metal.ore", 5000 },
                { "sulfur.ore", 5000 },
                { "hq.metal.ore", 1000 },
                { "cloth", 2000 },
                { "metal.fragments", 5000 },
                { "metal.refined", 1000 },
                { "sulfur", 5000 },
                { "charcoal", 5000 },
                { "lowgradefuel", 1000 },
                { "crude.oil", 500 },
                { "diesel_barrel", 100 },
                { "bandage", 6 },
                { "medical.honey.bandage", 6 },
                { "syringe.medical", 4 }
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

            if (_config.DefaultStack < 1)
                _config.DefaultStack = 5000;
            if (_config.ComponentStack < 1)
                _config.ComponentStack = 50;
            if (_config.Stacks == null)
                _config.Stacks = new Dictionary<string, int>();

            EnsureStack("wood", _config.DefaultStack);
            EnsureStack("stones", _config.DefaultStack);
            EnsureStack("charcoal", _config.DefaultStack);
            EnsureStack("sulfur", _config.DefaultStack);

            // Always migrate these (do not leave stale values from older Stacks configs).
            ForceStack("metal.ore", 5000);
            ForceStack("sulfur.ore", 5000);
            ForceStack("hq.metal.ore", 1000);
            ForceStack("metal.refined", 1000);
            ForceStack("metal.fragments", 5000);
            ForceStack("cloth", 2000);
            ForceStack("lowgradefuel", 1000);
            ForceStack("crude.oil", 500);
            ForceStack("diesel_barrel", 100);
            // Vanilla bandage 3 / syringe 2 → ×2
            ForceStack("bandage", 6);
            ForceStack("medical.honey.bandage", 6);
            ForceStack("syringe.medical", 4);

            SaveConfig();
        }

        private void EnsureStack(string shortname, int stack)
        {
            if (!_config.Stacks.ContainsKey(shortname))
                _config.Stacks[shortname] = stack;
        }

        private void ForceStack(string shortname, int stack)
        {
            _config.Stacks[shortname] = stack;
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            if (!_config.Enabled)
            {
                Puts("Stacks disabled in config.");
                return;
            }

            ApplyStacks();
            Puts("Stacks v1.1.4: mf=" + StackOf("metal.fragments")
                + " hq.ore/refined=" + StackOf("hq.metal.ore") + "/" + StackOf("metal.refined")
                + " bandage/syringe=" + StackOf("bandage") + "/" + StackOf("syringe.medical")
                + " lgf/crude/diesel=" + StackOf("lowgradefuel") + "/" + StackOf("crude.oil") + "/" + StackOf("diesel_barrel")
                + " cloth=" + StackOf("cloth")
                + " components=" + CountAppliedComponents() + "→" + _config.ComponentStack);
        }

        private int StackOf(string shortname)
        {
            int v;
            return _config.Stacks != null && _config.Stacks.TryGetValue(shortname, out v) ? v : 0;
        }

        private void Unload()
        {
            RestoreStacks();
        }

        private void ApplyStacks()
        {
            _original.Clear();

            foreach (KeyValuePair<string, int> pair in _config.Stacks)
                ApplyOne(pair.Key, pair.Value);

            if (ItemManager.itemList == null)
                return;

            foreach (ItemDefinition def in ItemManager.itemList)
            {
                if (def == null || string.IsNullOrEmpty(def.shortname))
                    continue;
                if (def.category != ItemCategory.Component)
                    continue;
                if (IsVehiclePart(def.shortname))
                    continue;
                if (_config.Stacks.ContainsKey(def.shortname))
                    continue;
                ApplyOne(def.shortname, _config.ComponentStack);
            }
        }

        private static bool IsVehiclePart(string shortname)
        {
            if (string.IsNullOrEmpty(shortname))
                return false;
            return shortname.StartsWith("vehicle.", StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyOne(string shortname, int stack)
        {
            if (string.IsNullOrEmpty(shortname) || stack < 1)
                return;

            ItemDefinition def = ItemManager.FindItemDefinition(shortname);
            if (def == null)
            {
                PrintWarning("Unknown item shortname: " + shortname);
                return;
            }

            if (!_original.ContainsKey(shortname))
                _original[shortname] = def.stackable;

            def.stackable = stack;
        }

        private int CountAppliedComponents()
        {
            int n = 0;
            foreach (KeyValuePair<string, int> pair in _original)
            {
                if (_config.Stacks.ContainsKey(pair.Key))
                    continue;
                n++;
            }
            return n;
        }

        private void RestoreStacks()
        {
            foreach (KeyValuePair<string, int> pair in _original)
            {
                ItemDefinition def = ItemManager.FindItemDefinition(pair.Key);
                if (def != null)
                    def.stackable = pair.Value;
            }

            _original.Clear();
        }
    }
}
