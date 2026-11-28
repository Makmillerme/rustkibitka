using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Farm Adm Tool", "FarmKibitka", "1.1.0")]
    [Description("Admin toolkit: god + ammo + noreload + bow rockets + bots ignore. /admtool on|off")]
    public class FarmAdmTool : RustPlugin
    {
        private const string PrefabRocket = "assets/prefabs/ammo/rocket/rocket_basic.prefab";

        [PluginReference] private Plugin LocalGod;
        [PluginReference] private Plugin LocalAmmo;
        [PluginReference] private Plugin FarmBowRockets;

        private readonly HashSet<ulong> _active = new HashSet<ulong>();
        private Configuration _config;

        private class Configuration
        {
            public int BowRocketCount = 5;
            public float BowSpread = 0.05f;
            public float BowSpeed = 40f;
            public float BowSpawnForward = 1.2f;
            public bool FallbackGod = true;
            public bool FallbackAmmo = true;
            public bool FallbackBowRockets = true;
            /// <summary>When admtool ON — scientists/animals/NPCs do not target the admin.</summary>
            public bool BotsIgnoreAdmin = true;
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

            if (_config.BowRocketCount < 1)
                _config.BowRocketCount = 5;
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            cmd.AddChatCommand("admtool", this, nameof(CmdAdmTool));
            cmd.AddChatCommand("at", this, nameof(CmdAdmTool));
        }

        private void OnServerInitialized()
        {
            Puts("FarmAdmTool v1.1.0: /admtool on|off (god+ammo+noreload+bow+bots ignore)");
        }

        private bool IsServerAdmin(BasePlayer player)
        {
            return player != null
                   && !player.IsNpc
                   && player.Connection != null
                   && player.Connection.authLevel >= 1;
        }

        private bool IsActive(BasePlayer player)
        {
            return player != null && _active.Contains(player.userID);
        }

        private void CmdAdmTool(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("AdmTool: лише адмін");
                return;
            }

            string mode = args != null && args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;

            if (mode == "on" || mode == "1" || mode == "enable")
            {
                SetActive(player, true);
                return;
            }

            if (mode == "off" || mode == "0" || mode == "disable")
            {
                SetActive(player, false);
                return;
            }

            if (mode == "status" || mode == "?")
            {
                player.ChatMessage("AdmTool: " + (IsActive(player) ? "ON" : "OFF"));
                return;
            }

            SetActive(player, !IsActive(player));
        }

        private void SetActive(BasePlayer player, bool on)
        {
            if (player == null)
                return;

            if (on)
                _active.Add(player.userID);
            else
                _active.Remove(player.userID);

            NotifyPlugins(player.userID, on);

            if (on)
            {
                player.health = player.MaxHealth();
                RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
                player.ChatMessage("AdmTool: ON — god + ammo + no reload + bow rockets + bots ignore");
            }
            else
            {
                player.ChatMessage("AdmTool: OFF");
            }
        }

        private void NotifyPlugins(ulong userId, bool on)
        {
            try { LocalGod?.Call("AdmToolSet", userId, on); } catch { /* optional */ }
            try { LocalAmmo?.Call("AdmToolSet", userId, on); } catch { /* optional */ }
            try { FarmBowRockets?.Call("AdmToolSet", userId, on); } catch { /* optional */ }
        }

        /// <summary>Scientists / animals / Gen2 AI — do not target admtool-active admin.</summary>
        private object OnNpcTarget(BaseEntity owner, BaseEntity entity)
        {
            return ShouldBotsIgnore(entity as BasePlayer) ? (object)true : null;
        }

        private object OnNpcTarget(BaseNpc npc, BaseEntity entity)
        {
            return ShouldBotsIgnore(entity as BasePlayer) ? (object)true : null;
        }

        private object OnNpcTarget(HumanNPC humanNpc, BaseEntity entity)
        {
            return ShouldBotsIgnore(entity as BasePlayer) ? (object)true : null;
        }

        private bool ShouldBotsIgnore(BasePlayer player)
        {
            if (!_config.BotsIgnoreAdmin)
                return false;
            if (player == null || player.IsNpc)
                return false;
            return IsActive(player);
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (!_config.FallbackGod)
                return null;

            var player = entity as BasePlayer;
            if (player == null || !IsActive(player))
                return null;

            if (LocalGod != null && LocalGod.IsLoaded)
                return null;

            info?.damageTypes?.ScaleAll(0f);
            return true;
        }

        private object OnRunPlayerMetabolism(PlayerMetabolism metabolism, BaseCombatEntity entity)
        {
            if (!_config.FallbackGod)
                return null;
            if (LocalGod != null && LocalGod.IsLoaded)
                return null;

            var player = entity as BasePlayer;
            if (player == null || !IsActive(player))
                return null;

            metabolism.calories.value = metabolism.calories.max;
            metabolism.hydration.value = metabolism.hydration.max;
            metabolism.poison.value = 0f;
            metabolism.radiation_level.value = 0f;
            metabolism.radiation_poison.value = 0f;
            metabolism.oxygen.value = metabolism.oxygen.max;
            metabolism.bleeding.value = 0f;
            metabolism.wetness.value = 0f;
            return null;
        }

        private void OnWeaponFired(BaseProjectile projectile, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot projectiles)
        {
            if (!IsActive(player))
                return;

            if (_config.FallbackAmmo && (LocalAmmo == null || !LocalAmmo.IsLoaded))
                RefillSelectedAmmo(player, projectile);

            if (_config.FallbackBowRockets && IsBow(projectile))
            {
                if (FarmBowRockets == null || !FarmBowRockets.IsLoaded)
                    FireRocketVolley(player);
            }
        }

        private void OnRocketLaunched(BasePlayer player, BaseEntity entity)
        {
            if (!IsActive(player))
                return;
            if (!_config.FallbackAmmo || (LocalAmmo != null && LocalAmmo.IsLoaded))
                return;

            RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
            NextFrame(() =>
            {
                if (player == null || player.IsDestroyed || !IsActive(player))
                    return;
                RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
            });
        }

        private object OnReloadWeapon(BasePlayer player, BaseProjectile projectile)
        {
            if (!IsActive(player))
                return null;
            if (!_config.FallbackAmmo || (LocalAmmo != null && LocalAmmo.IsLoaded))
                return null;

            RefillSelectedAmmo(player, projectile);
            return true;
        }

        private object OnReloadMagazine(BasePlayer player, BaseProjectile projectile, int desiredAmount)
        {
            if (!IsActive(player))
                return null;
            if (!_config.FallbackAmmo || (LocalAmmo != null && LocalAmmo.IsLoaded))
                return null;

            RefillSelectedAmmo(player, projectile);
            return false;
        }

        private void RefillSelectedAmmo(BasePlayer player, BaseProjectile projectile)
        {
            if (player == null || projectile?.primaryMagazine == null)
                return;

            var mag = projectile.primaryMagazine;
            var ammoDef = mag.ammoType;
            if (ammoDef == null)
                return;

            mag.contents = mag.capacity;
            projectile.SendNetworkUpdateImmediate();

            var have = player.inventory.GetAmount(ammoDef.itemid);
            var want = Math.Max(mag.capacity * 20, 20);
            if (have >= want)
                return;

            var item = ItemManager.Create(ammoDef, want - have);
            if (item != null)
                player.GiveItem(item);
        }

        private static bool IsBow(BaseProjectile weapon)
        {
            if (weapon == null)
                return false;

            Item item = weapon.GetItem();
            string sn = item != null && item.info != null ? item.info.shortname : weapon.ShortPrefabName;
            if (string.IsNullOrEmpty(sn))
                return false;

            return sn == "bow.hunting" || sn == "bow.compound" || sn == "crossbow"
                   || sn.IndexOf("bow", StringComparison.OrdinalIgnoreCase) >= 0
                   || sn.IndexOf("crossbow", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void FireRocketVolley(BasePlayer player)
        {
            Vector3 forward = player.eyes.HeadForward();
            Vector3 origin = player.eyes.position + forward * _config.BowSpawnForward;

            for (int i = 0; i < _config.BowRocketCount; i++)
            {
                Vector3 dir = forward;
                if (_config.BowSpread > 0f && _config.BowRocketCount > 1)
                {
                    dir.x += UnityEngine.Random.Range(-_config.BowSpread, _config.BowSpread);
                    dir.y += UnityEngine.Random.Range(-_config.BowSpread, _config.BowSpread);
                    dir.z += UnityEngine.Random.Range(-_config.BowSpread, _config.BowSpread);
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
                    projectile.InitializeVelocity(dir * _config.BowSpeed);
                else
                    entity.SendMessage("InitializeVelocity", (object)(dir * _config.BowSpeed));
            }
        }
    }
}
