using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bot", "Hazyava", "0.1.0")]
    [Description("Custom bots on player.prefab: full player inventory (wear/belt/main) for future AI")]
    public class HazyavaBot : RustPlugin
    {
        private const string Prefab = "assets/prefabs/player/player.prefab";
        private const string PermAdmin = "hazyavabot.admin";

        /// <summary>SteamID range reserved for our bots (never a real Steam account).</summary>
        private const ulong BotIdMin = 90000000000000000UL;
        private const ulong BotIdMax = 90000000000099999UL;

        private readonly HashSet<ulong> _bots = new HashSet<ulong>();
        private ulong _nextBotId = BotIdMin;

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("bot", this, nameof(CmdBot));
        }

        private void Unload()
        {
            foreach (ulong id in new List<ulong>(_bots))
            {
                BasePlayer bot = BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
                if (bot != null && !bot.IsDestroyed)
                    bot.Kill();
            }
            _bots.Clear();
        }

        private void OnEntityKill(BaseNetworkable entity)
        {
            BasePlayer p = entity as BasePlayer;
            if (p == null)
                return;
            ulong id = (ulong)p.userID;
            if (_bots.Remove(id))
                Puts("Bot removed net/user=" + id);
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
                BasePlayer bot = SpawnNearAdmin(player, name);
                if (bot == null)
                    player.ChatMessage("Не вдалося заспавнити бота");
                else
                    player.ChatMessage("Бот «" + bot.displayName + "» — viewinv / одягай як гравця. AI буде далі.");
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
            pos.y = Mathf.Max(ground, admin.transform.position.y) + 0.1f;

            BasePlayer bot = SpawnBot(pos, Quaternion.LookRotation(-fwd), displayName);
            return bot != null;
        }

        private BasePlayer SpawnBot(Vector3 pos, Quaternion rot, string displayName)
        {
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
                ent?.Kill();
                PrintWarning("player.prefab did not create BasePlayer");
                return null;
            }

            ulong id = AllocBotId();
            bot.userID = id;
            bot.UserIDString = id.ToString();
            bot.displayName = string.IsNullOrWhiteSpace(displayName) ? "Бот" : displayName.Trim();
            bot.enableSaving = false;

            bot.Spawn();

            try
            {
                bot.InitializeHealth(100f, 100f);
                bot.health = 100f;
                bot.inventory?.Strip();
            }
            catch (Exception ex)
            {
                PrintWarning("Bot init: " + ex.Message);
            }

            // Stand on terrain; avoid floating.
            try
            {
                float g = TerrainMeta.HeightMap.GetHeight(bot.transform.position);
                Vector3 p = bot.transform.position;
                p.y = g + 0.05f;
                bot.MovePosition(p);
                bot.TransformChanged();
            }
            catch { /* ignore */ }

            _bots.Add(id);
            Puts("Spawned player-bot «" + bot.displayName + "» id=" + id + " at " + bot.transform.position);
            return bot;
        }

        private ulong AllocBotId()
        {
            for (int i = 0; i < 10000; i++)
            {
                if (_nextBotId > BotIdMax)
                    _nextBotId = BotIdMin;
                ulong id = _nextBotId++;
                if (BasePlayer.FindByID(id) == null && BasePlayer.FindSleeping(id) == null && !_bots.Contains(id))
                    return id;
            }
            return BotIdMin + (ulong)UnityEngine.Random.Range(1, 99999);
        }

        private int KillAllBots()
        {
            int n = 0;
            foreach (ulong id in new List<ulong>(_bots))
            {
                BasePlayer bot = BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
                if (bot != null && !bot.IsDestroyed)
                {
                    bot.Kill();
                    n++;
                }
                _bots.Remove(id);
            }
            return n;
        }

        private bool IsHazyavaBot(ulong userId)
        {
            return _bots.Contains(userId);
        }
    }
}
