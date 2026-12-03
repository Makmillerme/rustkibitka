using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Bow Rockets", "Hazyava", "1.1.2")]
    [Description("Fun: hunting/compound/crossbow fire a volley of rockets.")]
    public class BowRockets : RustPlugin
    {
        private const string PrefabRocket = "assets/prefabs/ammo/rocket/rocket_basic.prefab";
        private const string PermUse = "bowrockets.use";

        private Configuration _config;
        private readonly HashSet<ulong> _disabled = new HashSet<ulong>();
        private readonly HashSet<ulong> _admTool = new HashSet<ulong>();
        private readonly HashSet<ulong> _optIn = new HashSet<ulong>();
        private HashSet<string> _bows;

        private class Configuration
        {
            // Global fun mode off — use /admtool on (or /br) to enable per player.
            public bool Enabled = true;
            public bool RequirePermission = false;
            public bool DefaultOffUntilToggle = true;
            public int RocketCount = 5;
            public float Spread = 0.05f;
            public float Speed = 40f;
            public float SpawnForward = 1.2f;
            public List<string> BowShortnames = new List<string>
            {
                "bow.hunting",
                "bow.compound",
                "crossbow"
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

            if (_config.RocketCount < 1)
                _config.RocketCount = 5;
            if (_config.Speed < 1f)
                _config.Speed = 40f;

            _bows = new HashSet<string>(_config.BowShortnames ?? new List<string>());
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            permission.RegisterPermission(PermUse, this);
            cmd.AddChatCommand("bowrockets", this, nameof(CmdToggle));
            cmd.AddChatCommand("br", this, nameof(CmdToggle));
        }

        private void OnServerInitialized()
        {
            Puts("BowRockets v1.1.2: count=" + _config.RocketCount + " (session gate + /admin or /br)");
        }

        private static ulong Pid(BasePlayer player) => player == null ? 0UL : (ulong)player.userID;

        /// <summary>Called by AdmTool via Plugin.Call(userId, on) — session membership only.</summary>
        private void AdmToolSet(ulong userId, bool on)
        {
            if (on)
            {
                _admTool.Add(userId);
                // Session ON must NOT auto-enable rockets (defaults OFF).
                _disabled.Add(userId);
                _optIn.Remove(userId);
            }
            else
            {
                _admTool.Remove(userId);
                _disabled.Remove(userId);
            }
        }

        /// <summary>API for AdmPanel while session active.</summary>
        private void SetSessionBow(ulong userId, bool on)
        {
            if (!_admTool.Contains(userId))
            {
                // Panel toggle before NotifyBowPlugin raced — still honor explicit ON.
                if (!on)
                    return;
                _admTool.Add(userId);
            }
            if (on)
                _disabled.Remove(userId);
            else
                _disabled.Add(userId);
        }

        private bool IsSessionBowOn(ulong userId)
        {
            return _admTool.Contains(userId) && !_disabled.Contains(userId);
        }

        private void CmdToggle(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            if (_config.RequirePermission && !permission.UserHasPermission(player.UserIDString, PermUse)
                && (player.Connection == null || player.Connection.authLevel < 1))
            {
                player.ChatMessage("Bow Rockets: немає прав");
                return;
            }

            // With DefaultOffUntilToggle: first /br enables; then toggles off via _disabled.
            ulong id = Pid(player);
            if (_admTool.Contains(id))
            {
                if (_disabled.Contains(id))
                {
                    _disabled.Remove(id);
                    player.ChatMessage("Bow Rockets: ON (адмін-сесія)");
                }
                else
                {
                    _disabled.Add(id);
                    player.ChatMessage("Bow Rockets: OFF (адмін-сесія)");
                }
                return;
            }

            if (IsPlayerEnabled(player))
            {
                _optIn.Remove(id);
                _disabled.Add(id);
                player.ChatMessage("Bow Rockets: OFF");
            }
            else
            {
                _disabled.Remove(id);
                _optIn.Add(id);
                player.ChatMessage("Bow Rockets: ON (лук стріляє " + _config.RocketCount + " ракетами)");
            }
        }

        private bool IsPlayerEnabled(BasePlayer player)
        {
            if (player == null)
                return false;
            ulong id = Pid(player);
            if (_admTool.Contains(id))
                return !_disabled.Contains(id);
            if (_disabled.Contains(id))
                return false;
            if (_config.DefaultOffUntilToggle)
                return _optIn.Contains(id);
            return true;
        }

        private bool IsAllowed(BasePlayer player)
        {
            if (!_config.Enabled || player == null || player.IsNpc)
                return false;
            if (!IsPlayerEnabled(player))
                return false;
            if (!_config.RequirePermission)
                return true;
            if (player.Connection != null && player.Connection.authLevel >= 1)
                return true;
            return permission.UserHasPermission(player.UserIDString, PermUse);
        }

        private bool IsBow(BaseProjectile weapon)
        {
            if (weapon == null || _bows == null || _bows.Count == 0)
                return false;

            Item item = weapon.GetItem();
            string sn = item != null && item.info != null ? item.info.shortname : weapon.ShortPrefabName;
            if (string.IsNullOrEmpty(sn))
                return false;

            if (_bows.Contains(sn))
                return true;

            // Prefab names sometimes omit the item shortname prefix.
            return sn.IndexOf("bow", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || sn.IndexOf("crossbow", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnWeaponFired(BaseProjectile weapon, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot shoot)
        {
            if (!IsAllowed(player) || !IsBow(weapon))
                return;

            FireRocketVolley(player);
        }

        private void FireRocketVolley(BasePlayer player)
        {
            Vector3 forward = player.eyes.HeadForward();
            Vector3 origin = player.eyes.position + forward * _config.SpawnForward;
            int count = _config.RocketCount;
            float spread = _config.Spread;
            float speed = _config.Speed;

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = forward;
                if (spread > 0f && count > 1)
                {
                    dir.x += UnityEngine.Random.Range(-spread, spread);
                    dir.y += UnityEngine.Random.Range(-spread, spread);
                    dir.z += UnityEngine.Random.Range(-spread, spread);
                    dir.Normalize();
                }

                BaseEntity entity = GameManager.server.CreateEntity(PrefabRocket, origin, Quaternion.LookRotation(dir));
                if (entity == null)
                    continue;

                entity.creatorEntity = player;
                entity.OwnerID = player.userID;
                entity.Spawn();

                ServerProjectile projectile = entity.GetComponent<ServerProjectile>();
                if (projectile != null)
                {
                    projectile.InitializeVelocity(dir * speed);
                }
                else
                {
                    entity.SendMessage("InitializeVelocity", (object)(dir * speed));
                }
            }
        }
    }
}
