using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using Rust;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bot", "Hazyava", "0.1.5")]
    [Description("Custom bots on player.prefab: full player inventory (wear/belt/main) for future AI")]
    public class HazyavaBot : RustPlugin
    {
        private const string Prefab = "assets/prefabs/player/player.prefab";
        private const string PermAdmin = "hazyavabot.admin";

        /// <summary>SteamID range reserved for our bots (never a real Steam account).</summary>
        private const ulong BotIdMin = 90000000000000000UL;
        private const ulong BotIdMax = 90000000000099999UL;

        private static readonly int GroundMask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");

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
            // No client connection → game keeps putting player.prefab back to sleep (missed hitboxes).
            timer.Every(1.5f, KeepBotsAwake);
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

            Vector3 pos = SnapToGround(admin.transform.position + fwd * 2.5f);

            BasePlayer bot = SpawnBot(pos, Quaternion.LookRotation(-fwd), displayName);
            return bot != null;
        }

        /// <summary>Raycast down onto terrain/world/construction so bots do not hover.</summary>
        private static Vector3 SnapToGround(Vector3 pos)
        {
            Vector3 origin = pos + Vector3.up * 2f;
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, 8f, GroundMask, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
            else
                pos.y = TerrainMeta.HeightMap.GetHeight(pos);
            return pos;
        }

        private static void PlantOnGround(BasePlayer bot)
        {
            if (bot == null || bot.IsDestroyed)
                return;

            Vector3 p = SnapToGround(bot.transform.position);
            bot.MovePosition(p);
            bot.TransformChanged();

            MakeDamageable(bot);

            try
            {
                if (bot.modelState != null)
                    bot.modelState.onground = true;
            }
            catch { /* ignore */ }

            try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
        }

        /// <summary>
        /// Fake player.prefab has no connection → vanilla re-sleeps it; sleeper capsule ≠ standing mesh → «immortal».
        /// </summary>
        private static void MakeDamageable(BasePlayer bot)
        {
            if (bot == null || bot.IsDestroyed)
                return;

            try { bot.EndSleeping(); } catch { /* ignore */ }
            try { bot.SetPlayerFlag(BasePlayer.PlayerFlags.Sleeping, false); } catch { /* ignore */ }
            try { bot.syncPosition = true; } catch { /* ignore */ }
            try { bot.EnablePlayerCollider(); } catch { /* ignore */ }

            if (bot.lifestate != BaseCombatEntity.LifeState.Alive)
                bot.lifestate = BaseCombatEntity.LifeState.Alive;
        }

        private void KeepBotsAwake()
        {
            if (_bots.Count == 0)
                return;
            foreach (ulong id in new List<ulong>(_bots))
            {
                BasePlayer bot = FindAnyPlayer(id);
                if (bot == null || bot.IsDestroyed)
                {
                    _bots.Remove(id);
                    continue;
                }
                if (bot.IsSleeping())
                    MakeDamageable(bot);
            }
        }

        /// <summary>Apply hits ourselves — disconnected BasePlayer often ignores vanilla OnAttacked.</summary>
        private object OnEntityTakeDamage(BasePlayer victim, HitInfo info)
        {
            if (victim == null || info == null || info.damageTypes == null)
                return null;

            ulong id = (ulong)victim.userID;
            if (!IsHazyavaBot(id))
                return null;

            MakeDamageable(victim);

            float dmg = info.damageTypes.Total();
            if (dmg <= 0f)
                return null;

            try
            {
                victim.Hurt(dmg, DamageType.Bullet, info.Initiator, false);
            }
            catch (Exception ex)
            {
                PrintWarning("Bot Hurt failed: " + ex.Message);
                victim.health = Mathf.Max(0f, victim.health - dmg);
            }

            if (victim.health <= 0f || victim.IsDead() || victim.IsWounded())
            {
                try
                {
                    if (!victim.IsDead())
                        victim.Die(info);
                }
                catch
                {
                    try { victim.Kill(); } catch { /* ignore */ }
                }
            }
            else
            {
                try { victim.SendNetworkUpdate(); } catch { /* ignore */ }
            }

            // We applied damage — block a second vanilla pass.
            return true;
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
                // startActive:false — avoids double-register in visibility/player ListHashSet on Spawn().
                ent = GameManager.server.CreateEntity(Prefab, pos, rot, false);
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

            bot.enableSaving = false;
            DetachFromPlayerLists(bot);

            // Pattern used by working kit/temp player spawns: Spawn, then stamp identity.
            // Setting userID before Spawn often hits ListHashSet.Add duplicate (Name[userid]).
            try
            {
                bot.Spawn();
            }
            catch (Exception ex)
            {
                PrintWarning("Bot Spawn (pass1) failed: " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }

            try
            {
                bot.userID = id;
                bot.UserIDString = id.ToString();
                bot.displayName = name;
                bot.enableSaving = false;
                bot.InitializeHealth(100f, 100f);
                bot.health = 100f;
                if (bot.inventory != null)
                    bot.inventory.Strip();

                PlantOnGround(bot);
                // One more plant next tick — sleeper pose / collider settle after Spawn.
                NextTick(() =>
                {
                    if (bot != null && !bot.IsDestroyed)
                        PlantOnGround(bot);
                });
            }
            catch (Exception ex)
            {
                PrintWarning("Bot post-init: " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }

            _bots.Add(id);
            Puts("Spawned player-bot «" + bot.displayName + "» id=" + id + " at " + bot.transform.position);
            return bot;
        }

        private static void DetachFromPlayerLists(BasePlayer bot)
        {
            if (bot == null)
                return;
            try { BasePlayer.sleepingPlayerList.Remove(bot); } catch { /* ignore */ }
            try { BasePlayer.activePlayerList.Remove(bot); } catch { /* ignore */ }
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
            foreach (BasePlayer bp in BasePlayer.sleepingPlayerList)
            {
                if (bp != null && (ulong)bp.userID == id)
                    return bp;
            }
            foreach (BasePlayer bp in BasePlayer.activePlayerList)
            {
                if (bp != null && (ulong)bp.userID == id)
                    return bp;
            }
            foreach (BasePlayer bp in BasePlayer.allPlayerList)
            {
                if (bp != null && (ulong)bp.userID == id)
                    return bp;
            }
            return null;
        }

        private void PurgePlayerId(ulong id)
        {
            // Multiple passes: Find* + list scans (failed Spawn can leave ListHashSet ghosts).
            for (int pass = 0; pass < 3; pass++)
            {
                BasePlayer existing = FindAnyPlayer(id);
                if (existing == null || existing.IsDestroyed)
                    break;
                DetachFromPlayerLists(existing);
                try { existing.Kill(); } catch { /* ignore */ }
            }
            _bots.Remove(id);
        }

        private void PurgeOrphanBots()
        {
            int n = 0;
            List<BasePlayer> victims = new List<BasePlayer>();
            void consider(BasePlayer bp)
            {
                if (bp == null || bp.IsDestroyed || bp.IsConnected)
                    return;
                ulong id = (ulong)bp.userID;
                if (id >= BotIdMin && id <= BotIdMax && !victims.Contains(bp))
                    victims.Add(bp);
            }

            foreach (BasePlayer bp in BasePlayer.allPlayerList)
                consider(bp);
            foreach (BasePlayer bp in BasePlayer.sleepingPlayerList)
                consider(bp);
            foreach (BasePlayer bp in BasePlayer.activePlayerList)
                consider(bp);

            for (int i = 0; i < victims.Count; i++)
            {
                DetachFromPlayerLists(victims[i]);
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
                    DetachFromPlayerLists(bot);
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
