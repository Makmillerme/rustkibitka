using System;
using System.Collections.Generic;

namespace Oxide.Plugins
{
    [Info("Farm Stacks", "FarmKibitka", "1.0.0")]
    [Description("Raises stack sizes for farm resources (wood, ores, cloth) to 5000.")]
    public class FarmStacks : RustPlugin
    {
        private Configuration _config;
        private readonly Dictionary<string, int> _original = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private class Configuration
        {
            public bool Enabled = true;
            public int DefaultStack = 5000;
            public Dictionary<string, int> Stacks = new Dictionary<string, int>
            {
                { "wood", 5000 },
                { "stones", 5000 },
                { "metal.ore", 5000 },
                { "sulfur.ore", 5000 },
                { "hq.metal.ore", 5000 },
                { "cloth", 5000 }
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
            if (_config.Stacks == null)
                _config.Stacks = new Dictionary<string, int>();

            EnsureStack("wood", _config.DefaultStack);
            EnsureStack("stones", _config.DefaultStack);
            EnsureStack("metal.ore", _config.DefaultStack);
            EnsureStack("sulfur.ore", _config.DefaultStack);
            EnsureStack("hq.metal.ore", _config.DefaultStack);
            EnsureStack("cloth", _config.DefaultStack);

            SaveConfig();
        }

        private void EnsureStack(string shortname, int stack)
        {
            if (!_config.Stacks.ContainsKey(shortname))
                _config.Stacks[shortname] = stack;
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            if (!_config.Enabled)
            {
                Puts("FarmStacks disabled in config.");
                return;
            }

            ApplyStacks();
            Puts("FarmStacks v1.0.0: applied " + _original.Count + " resource stack(s) → " + _config.DefaultStack);
        }

        private void Unload()
        {
            RestoreStacks();
        }

        private void ApplyStacks()
        {
            _original.Clear();

            foreach (KeyValuePair<string, int> pair in _config.Stacks)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value < 1)
                    continue;

                ItemDefinition def = ItemManager.FindItemDefinition(pair.Key);
                if (def == null)
                {
                    PrintWarning("Unknown item shortname: " + pair.Key);
                    continue;
                }

                if (!_original.ContainsKey(pair.Key))
                    _original[pair.Key] = def.stackable;

                def.stackable = pair.Value;
            }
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
