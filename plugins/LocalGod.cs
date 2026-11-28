using System.Collections.Generic;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    // LOCAL-DEV ONLY — do not deploy to VPS as a server feature.
    // Used by FarmAdmTool (/admtool) when present; optional PluginReference.
    [Info("LocalGod", "FarmKibitka", "1.2.0")]
    [Description("LOCAL-DEV: god mode via /lgod or FarmAdmTool; terrain rescue on spawn")]
    public class LocalGod : RustPlugin
    {
        private readonly HashSet<ulong> _gods = new HashSet<ulong>();

        private void OnServerInitialized()
        {
            foreach (var player in BasePlayer.activePlayerList)
                RescueFromTerrain(player);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            TryEnable(player);
            NextTick(() => RescueFromTerrain(player));
            timer.Once(0.5f, () => RescueFromTerrain(player));
            timer.Once(1.5f, () => RescueFromTerrain(player));
        }

        private void OnPlayerRespawned(BasePlayer player)
        {
            TryEnable(player);
            NextTick(() => RescueFromTerrain(player));
        }

        /// <summary>Called by FarmAdmTool via Plugin.Call.</summary>
        private void AdmToolSet(ulong userId, bool on)
        {
            if (on)
                _gods.Add(userId);
            else
                _gods.Remove(userId);

            BasePlayer player = BasePlayer.FindByID(userId) ?? BasePlayer.FindSleeping(userId);
            if (on && player != null)
                TryEnable(player);
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            var player = entity as BasePlayer;
            if (player == null || !_gods.Contains(player.userID))
                return null;

            info?.damageTypes?.ScaleAll(0f);
            return true;
        }

        private object OnRunPlayerMetabolism(PlayerMetabolism metabolism, BaseCombatEntity entity)
        {
            var player = entity as BasePlayer;
            if (player == null || !_gods.Contains(player.userID))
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

        [ChatCommand("lgod")]
        private void CmdToggle(BasePlayer player, string command, string[] args)
        {
            if (player == null || !player.IsAdmin)
                return;

            if (_gods.Contains(player.userID))
            {
                _gods.Remove(player.userID);
                player.ChatMessage("LocalGod: OFF");
            }
            else
            {
                _gods.Add(player.userID);
                TryEnable(player);
                player.ChatMessage("LocalGod: ON");
            }
        }

        [ChatCommand("lsurface")]
        private void CmdSurface(BasePlayer player, string command, string[] args)
        {
            if (player == null || !player.IsAdmin)
                return;

            if (RescueFromTerrain(player, force: true))
                player.ChatMessage("LocalGod: moved to surface");
            else
                player.ChatMessage("LocalGod: already above terrain");
        }

        private void TryEnable(BasePlayer player)
        {
            if (player == null || !_gods.Contains(player.userID))
                return;

            player.health = player.MaxHealth();
            player.metabolism.bleeding.value = 0f;
            player.metabolism.poison.value = 0f;
            player.metabolism.radiation_level.value = 0f;
            player.metabolism.radiation_poison.value = 0f;
        }

        private bool RescueFromTerrain(BasePlayer player, bool force = false)
        {
            if (player == null || player.IsDestroyed || !player.IsConnected)
                return false;

            Vector3 pos = player.transform.position;
            float ground = TerrainMeta.HeightMap != null
                ? TerrainMeta.HeightMap.GetHeight(pos)
                : pos.y;

            if (!force && pos.y >= ground - 0.5f)
                return false;

            Vector3 safe = new Vector3(pos.x, ground + 1.5f, pos.z);
            player.EnsureDismounted();
            player.Teleport(safe);
            player.SendNetworkUpdateImmediate();
            Puts("LocalGod: rescued " + player.displayName + " from underground " + pos + " -> " + safe);
            player.ChatMessage("LocalGod: rescued from underground spawn");
            return true;
        }
    }
}
