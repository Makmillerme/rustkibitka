using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Adm Combat", "Hazyava", "1.1.1")]
    [Description("God, ammo, NPC ignore, unbreakable weapons while AdmTool /at ON")]
    public class AdmCombat : RustPlugin
    {
        private const string PrefabRocket = "assets/prefabs/ammo/rocket/rocket_basic.prefab";

        [PluginReference] private Plugin AdmTool;
        [PluginReference] private Plugin BowRockets;

        private readonly Dictionary<ulong, CombatFlags> _flags = new Dictionary<ulong, CombatFlags>();

        private class CombatFlags
        {
            // All OFF until toggled in /admin (session ON alone grants no combat cheats).
            public bool God;
            public bool Ammo;
            public bool Unbreakable;
            public bool BotsIgnore;
        }

        private Configuration _config;

        private class Configuration
        {
            public bool EnableGod = true;
            public bool EnableAmmo = true;
            public bool BotsIgnoreAdmin = true;
            public bool UnbreakableWeapons = true;
            public bool FallbackBowRockets = true;
            public int BowRocketCount = 5;
            public float BowSpread = 0.05f;
            public float BowSpeed = 40f;
            public float BowSpawnForward = 1.2f;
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
            Puts("AdmCombat v1.1.0: per-player god/ammo/unbreak/bots flags while /at ON");
        }

        private bool IsSessionActive(BasePlayer player)
        {
            if (player == null || AdmTool == null || !AdmTool.IsLoaded)
                return false;

            object r = AdmTool.Call("IsAdmToolActive", (ulong)player.userID);
            return r is bool b && b;
        }

        private CombatFlags FlagsOf(BasePlayer player)
        {
            ulong id = (ulong)player.userID;
            CombatFlags f;
            if (!_flags.TryGetValue(id, out f) || f == null)
            {
                f = new CombatFlags();
                _flags[id] = f;
            }
            return f;
        }

        /// <summary>API: AdmTool / AdmPanel — reset or clear combat toggles with session.</summary>
        private void OnAdmSession(ulong userId, bool on)
        {
            if (on)
                _flags[userId] = new CombatFlags();
            else
                _flags.Remove(userId);
        }

        /// <summary>API: feature = god|ammo|unbreak|bots</summary>
        private bool GetFeature(ulong userId, string feature)
        {
            CombatFlags f;
            if (!_flags.TryGetValue(userId, out f) || f == null)
                f = new CombatFlags();
            switch ((feature ?? string.Empty).ToLowerInvariant())
            {
                case "god": return f.God;
                case "ammo": return f.Ammo;
                case "unbreak":
                case "unbreakable": return f.Unbreakable;
                case "bots":
                case "botsignore": return f.BotsIgnore;
                default: return false;
            }
        }

        /// <summary>API</summary>
        private void SetFeature(ulong userId, string feature, bool on)
        {
            CombatFlags f;
            if (!_flags.TryGetValue(userId, out f) || f == null)
            {
                f = new CombatFlags();
                _flags[userId] = f;
            }
            switch ((feature ?? string.Empty).ToLowerInvariant())
            {
                case "god": f.God = on; break;
                case "ammo": f.Ammo = on; break;
                case "unbreak":
                case "unbreakable": f.Unbreakable = on; break;
                case "bots":
                case "botsignore": f.BotsIgnore = on; break;
            }
        }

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
            return IsSessionActive(player) && FlagsOf(player).BotsIgnore;
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (!_config.EnableGod)
                return null;

            var player = entity as BasePlayer;
            if (player == null || !IsSessionActive(player) || !FlagsOf(player).God)
                return null;

            info?.damageTypes?.ScaleAll(0f);
            return true;
        }

        private object OnRunPlayerMetabolism(PlayerMetabolism metabolism, BaseCombatEntity entity)
        {
            if (!_config.EnableGod)
                return null;

            var player = entity as BasePlayer;
            if (player == null || !IsSessionActive(player) || !FlagsOf(player).God)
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

        private object OnLoseCondition(Item item, ref float amount)
        {
            if (!_config.UnbreakableWeapons || item?.info == null)
                return null;

            BasePlayer player = item.GetOwnerPlayer();
            if (player == null || !IsSessionActive(player) || !FlagsOf(player).Unbreakable)
                return null;

            if (!IsWeaponOrTool(item))
                return null;

            amount = 0f;
            return true;
        }

        private static bool IsWeaponOrTool(Item item)
        {
            if (item?.info == null)
                return false;

            ItemCategory cat = item.info.category;
            if (cat == ItemCategory.Weapon || cat == ItemCategory.Tool)
                return true;

            BaseEntity held = item.GetHeldEntity();
            return held is AttackEntity || held is BaseProjectile || held is BaseMelee;
        }

        private static void RepairHeldWeapon(BasePlayer player)
        {
            if (player?.GetActiveItem() == null)
                return;

            Item item = player.GetActiveItem();
            if (!IsWeaponOrTool(item))
                return;

            if (item.hasCondition)
            {
                item.condition = item.maxCondition;
                item.MarkDirty();
            }

            BaseProjectile proj = item.GetHeldEntity() as BaseProjectile;
            if (proj != null)
                proj.SendNetworkUpdateImmediate();
        }

        private void OnWeaponFired(BaseProjectile projectile, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot projectiles)
        {
            if (!IsSessionActive(player))
                return;

            CombatFlags flags = FlagsOf(player);
            if (_config.UnbreakableWeapons && flags.Unbreakable)
                RepairHeldWeapon(player);

            if (_config.EnableAmmo && flags.Ammo)
                RefillSelectedAmmo(player, projectile);

            if (_config.FallbackBowRockets && IsBow(projectile))
            {
                if (BowRockets == null || !BowRockets.IsLoaded)
                    FireRocketVolley(player);
            }
        }

        private void OnRocketLaunched(BasePlayer player, BaseEntity entity)
        {
            if (!IsSessionActive(player) || !_config.EnableAmmo || !FlagsOf(player).Ammo)
                return;

            RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
            NextFrame(() =>
            {
                if (player == null || player.IsDestroyed || !IsSessionActive(player) || !_config.EnableAmmo || !FlagsOf(player).Ammo)
                    return;
                RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
            });
        }

        private object OnReloadWeapon(BasePlayer player, BaseProjectile projectile)
        {
            if (!IsSessionActive(player) || !_config.EnableAmmo || !FlagsOf(player).Ammo)
                return null;

            RefillSelectedAmmo(player, projectile);
            return true;
        }

        private object OnReloadMagazine(BasePlayer player, BaseProjectile projectile, int desiredAmount)
        {
            if (!IsSessionActive(player) || !_config.EnableAmmo || !FlagsOf(player).Ammo)
                return null;

            RefillSelectedAmmo(player, projectile);
            return false;
        }

        private void OnActiveItemChanged(BasePlayer player, Item oldItem, Item newItem)
        {
            if (player == null || !_config.EnableAmmo)
                return;

            if (!IsSessionActive(player) || !FlagsOf(player).Ammo)
                return;

            NextTick(() =>
            {
                if (player == null || player.IsDestroyed || !IsSessionActive(player) || !FlagsOf(player).Ammo)
                    return;
                RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
            });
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
