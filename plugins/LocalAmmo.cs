using System;
using System.Collections.Generic;

namespace Oxide.Plugins
{
    // LOCAL-DEV ONLY — do not deploy to VPS as a server feature.
    // Used by FarmAdmTool (/admtool) when present; optional PluginReference.
    [Info("LocalAmmo", "FarmKibitka", "1.2.0")]
    [Description("LOCAL-DEV: admin infinite ammo + no reload via /lammo or FarmAdmTool")]
    public class LocalAmmo : RustPlugin
    {
        // Opt-in: empty until /lammo or AdmToolSet(on).
        private readonly HashSet<ulong> _enabled = new HashSet<ulong>();

        private bool IsServerAdmin(BasePlayer player)
        {
            return player != null
                   && !player.IsNpc
                   && player.Connection != null
                   && player.Connection.authLevel >= 1;
        }

        private bool IsActive(BasePlayer player)
        {
            return IsServerAdmin(player) && _enabled.Contains(player.userID);
        }

        /// <summary>Called by FarmAdmTool via Plugin.Call.</summary>
        private void AdmToolSet(ulong userId, bool on)
        {
            if (on)
                _enabled.Add(userId);
            else
                _enabled.Remove(userId);

            if (!on)
                return;

            BasePlayer player = BasePlayer.FindByID(userId);
            if (player == null)
                return;

            RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
        }

        private void OnWeaponFired(BaseProjectile projectile, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot projectiles)
        {
            if (!IsActive(player) || projectile == null)
                return;

            RefillSelectedAmmo(player, projectile);
        }

        private void OnRocketLaunched(BasePlayer player, BaseEntity entity)
        {
            if (!IsActive(player))
                return;

            var weapon = player.GetHeldEntity() as BaseProjectile;
            if (weapon == null)
                weapon = player.GetActiveItem()?.GetHeldEntity() as BaseProjectile;

            RefillSelectedAmmo(player, weapon);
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

            RefillSelectedAmmo(player, projectile);
            return true;
        }

        private object OnReloadMagazine(BasePlayer player, BaseProjectile projectile, int desiredAmount)
        {
            if (!IsActive(player))
                return null;

            RefillSelectedAmmo(player, projectile);
            return false;
        }

        [ChatCommand("lammo")]
        private void CmdToggle(BasePlayer player, string command, string[] args)
        {
            if (!IsServerAdmin(player))
            {
                player?.ChatMessage("LocalAmmo: admins only");
                return;
            }

            if (_enabled.Contains(player.userID))
            {
                _enabled.Remove(player.userID);
                player.ChatMessage("LocalAmmo: OFF");
            }
            else
            {
                _enabled.Add(player.userID);
                RefillSelectedAmmo(player, player.GetHeldEntity() as BaseProjectile);
                player.ChatMessage("LocalAmmo: ON (selected ammo, rockets included)");
            }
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

            var give = want - have;
            var item = ItemManager.Create(ammoDef, give);
            if (item == null)
                return;

            player.GiveItem(item);
        }
    }
}
