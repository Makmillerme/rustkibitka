using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bot", "Hazyava", "0.1.2")]
    [Description("Custom bots on player.prefab: full player inventory (wear/belt/main) for future AI")]
    public class HazyavaBot : RustPlugin
    {
        private const string Prefab = "assets/prefabs/player/player.prefab";
        private const string PermAdmin = "hazyavabot.admin";

        /// <summary>SteamID range reserved for our bots (never a real Steam account).</summary>
        private const ulong BotIdMin = 90000000000000000UL;
        private const ulong BotIdMax = 90000000000099999UL;

        private readonly HashSet<ulong> _bots = new HashSet<ulong>();
        private ulong _nextBotId;

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("bot", this, nameof(CmdBot));
            _nextBotId = BotIdMin + (ulong)(UnityEngine.Random.Range(1000, 90000));
        }

        private void OnServerInitialized()
        {
            // Leftovers from failed Spawn() still sit in sleeper maps and block the same userID.
            PurgeOrphanBots();
        }

        private void Unload()
        {
            KillAllBots();
        }

        private void OnEntityKill(BaseNetworkable entity)
        {
            BasePlayer p = entity as BasePlayer;
            if (p == null)
                return;
            ulong id = (ulong)p.userID;
            if (_bots.Remove(id))
                Puts("Bot removed id=" + id);
        }

        private bool IsBotAdmin(BasePlayer player)
        {
            if (player == null)
                return false;
            if (player.IsAdmin || player.IsDeveloper)
                return true;
            return permission.UserHasPermission(player.UserIDString, PermAdmin);
        }

        private void CmdBot(BasePlayer player, string command, string[] args)
        {
            if (!IsBotAdmin(player))
            {
                player.ChatMessage("Немає доступу до /bot");
                return;
            }

            string sub = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "spawn";
            if (sub == "spawn" || sub == "s")
            {
                string name = "Бот";
                if (args != null && args.Length > 1)
                    name = string.Join(" ", args, 1, args.Length - 1);
                if (!SpawnNearAdmin(player, name))
                    player.ChatMessage("Не вдалося заспавнити бота — дивись лог HazyavaBot");
                else
                    player.ChatMessage("Бот «" + name + "» — viewinv / одягай як гравця. AI буде далі.");
                return;
            }

            if (sub == "kill" || sub == "remove")
            {
                int n = KillAllBots();
                player.ChatMessage("Видалено ботів: " + n);
                return;
            }

            player.ChatMessage(" /bot spawn [ім'я]  — гравець-бот (player.prefab)\n /bot kill — прибрати всіх наших ботів");
        }

        /// <summary>Private API for AdmPanel (Carbon Plugin.Call).</summary>
        private bool SpawnNearAdmin(BasePlayer admin, string displayName)
        {
            if (admin == null || admin.IsDestroyed)
                return false;

            Vector3 fwd = admin.eyes.HeadForward();
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f)
                fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 pos = admin.transform.position + fwd * 2.5f;
            float ground = TerrainMeta.HeightMap.GetHeight(pos);
            pos.y = Mathf.Max(ground, admin.transform.position.y) + 0.05f;

            BasePlayer bot = SpawnBot(pos, Quaternion.LookRotation(-fwd), displayName);
            return bot != null;
        }

        private BasePlayer SpawnBot(Vector3 pos, Quaternion rot, string displayName)
        {
            string name = string.IsNullOrWhiteSpace(displayName) ? "Бот" : displayName.Trim();
            if (name.Length > 24)
                name = name.Substring(0, 24);

            ulong id = AllocBotId();
            PurgePlayerId(id);

            BaseEntity ent;
            try
            {
                ent = GameManager.server.CreateEntity(Prefab, pos, rot, true);
            }
            catch (Exception ex)
            {
                PrintWarning("CreateEntity player.prefab failed: " + ex.Message);
                return null;
            }

            BasePlayer bot = ent as BasePlayer;
            if (bot == null)
            {
                if (ent != null)
                    ent.Kill();
                PrintWarning("player.prefab did not create BasePlayer");
                return null;
            }

            try
            {
                bot.userID = id;
                bot.UserIDString = id.ToString();
                bot.displayName = name;
                bot.enableSaving = false;
                bot.Spawn();
            }
            catch (Exception ex)
            {
                PrintWarning("Bot Spawn failed id=" + id + ": " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }

            try
            {
                bot.InitializeHealth(100f, 100f);
                bot.health = 100f;
                if (bot.inventory != null)
                    bot.inventory.Strip();

                float g = TerrainMeta.HeightMap.GetHeight(bot.transform.position);
                Vector3 p = bot.transform.position;
                p.y = g + 0.05f;
                bot.MovePosition(p);
                bot.TransformChanged();
                bot.SendNetworkUpdateImmediate();
            }
            catch (Exception ex)
            {
                PrintWarning("Bot post-init: " + ex.Message);
            }

            _bots.Add(id);
            Puts("Spawned player-bot «" + bot.displayName + "» id=" + id + " at " + bot.transform.position);
            return bot;
        }

        private ulong AllocBotId()
        {
            for (int i = 0; i < 20000; i++)
            {
                if (_nextBotId < BotIdMin || _nextBotId > BotIdMax)
                    _nextBotId = BotIdMin + (ulong)UnityEngine.Random.Range(1000, 90000);
                ulong id = _nextBotId++;
                if (FindAnyPlayer(id) != null)
                    continue;
                if (_bots.Contains(id))
                    continue;
                return id;
            }
            return BotIdMin + (ulong)UnityEngine.Random.Range(1, 99999);
        }

        private static BasePlayer FindAnyPlayer(ulong id)
        {
            BasePlayer p = BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
            if (p != null)
                return p;
            foreach (BasePlayer bp in BasePlayer.allPlayerList)
            {
                if (bp != null && (ulong)bp.userID == id)
                    return bp;
            }
            return null;
        }

        private void PurgePlayerId(ulong id)
        {
            BasePlayer existing = FindAnyPlayer(id);
            if (existing != null && !existing.IsDestroyed)
            {
                try { existing.Kill(); } catch { /* ignore */ }
            }
            _bots.Remove(id);
        }

        private void PurgeOrphanBots()
        {
            int n = 0;
            List<BasePlayer> victims = new List<BasePlayer>();
            foreach (BasePlayer bp in BasePlayer.allPlayerList)
            {
                if (bp == null || bp.IsDestroyed || bp.IsConnected)
                    continue;
                ulong id = (ulong)bp.userID;
                if (id >= BotIdMin && id <= BotIdMax)
                    victims.Add(bp);
            }
            for (int i = 0; i < victims.Count; i++)
            {
                try { victims[i].Kill(); n++; } catch { /* ignore */ }
            }
            if (n > 0)
                Puts("Purged orphan player-bots: " + n);
        }

        private int KillAllBots()
        {
            int n = 0;
            foreach (ulong id in new List<ulong>(_bots))
            {
                BasePlayer bot = FindAnyPlayer(id);
                if (bot != null && !bot.IsDestroyed)
                {
                    try { bot.Kill(); n++; } catch { /* ignore */ }
                }
                _bots.Remove(id);
            }
            PurgeOrphanBots();
            return n;
        }

        private bool IsHazyavaBot(ulong userId)
        {
            return _bots.Contains(userId) || (userId >= BotIdMin && userId <= BotIdMax);
        }
    }
}
