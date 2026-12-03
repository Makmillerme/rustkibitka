using System;
using System.Collections.Generic;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bot", "Hazyava", "0.2.0")]
    [Description("Custom bots on player.prefab: full player inventory (wear/belt/main) for future AI")]
    public class HazyavaBot : RustPlugin
    {
        private const string Prefab = "assets/prefabs/player/player.prefab";
        private const string PermAdmin = "hazyavabot.admin";

        /// <summary>SteamID range reserved for our bots (never a real Steam account).</summary>
        private const ulong BotIdMin = 90000000000000000UL;
        private const ulong BotIdMax = 90000000000099999UL;

        private static readonly int GroundMask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");

        private readonly HashSet<ulong> _botSteamIds = new HashSet<ulong>();
        private readonly HashSet<ulong> _botNetIds = new HashSet<ulong>();
        private readonly HashSet<ulong> _dmgGuard = new HashSet<ulong>();
        private ulong _nextBotId;

        /// <summary>Marker like HumanNPC.HumanPlayer — survives list detach; kill/find via FindObjectsOfType.</summary>
        private class HazyavaBotTag : MonoBehaviour
        {
            public ulong SteamId;
        }

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            cmd.AddChatCommand("bot", this, nameof(CmdBot));
            _nextBotId = BotIdMin + (ulong)(UnityEngine.Random.Range(1000, 90000));
        }

        private void OnServerInitialized()
        {
            int n = KillBots(null);
            if (n > 0)
                Puts("Purged orphan player-bots on init: " + n);
            timer.Every(2f, KeepBotsAwake);
        }

        private void Unload()
        {
            KillBots(null);
        }

        private void OnEntityKill(BaseNetworkable entity)
        {
            BasePlayer p = entity as BasePlayer;
            if (p == null)
                return;
            ForgetBot(p);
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
                string filter = null;
                if (args != null && args.Length > 1)
                    filter = string.Join(" ", args, 1, args.Length - 1);
                int n = KillBots(filter);
                player.ChatMessage("Видалено ботів: " + n);
                return;
            }

            player.ChatMessage(" /bot spawn [ім'я]\n /bot kill [ім'я] — без імені: усіх наших ботів");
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
            if (_botNetIds.Count == 0 && _botSteamIds.Count == 0)
                return;

            foreach (BasePlayer bot in EnumerateOurBots())
            {
                if (bot.IsSleeping())
                    MakeDamageable(bot);
            }
        }

        private void OnPlayerCorpseSpawned(BasePlayer player, PlayerCorpse corpse)
        {
            if (player == null || corpse == null || !IsOurBotEntity(player))
                return;

            try { corpse.playerSteamID = (ulong)player.userID; } catch { /* ignore */ }
            try { corpse.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
        }

        /// <summary>
        /// NEVER call Hurt() here — it re-enters this hook and crashed the dedicated (Timed Out).
        /// </summary>
        private object OnEntityTakeDamage(BasePlayer victim, HitInfo info)
        {
            if (victim == null || info == null || info.damageTypes == null)
                return null;
            if (!IsOurBotEntity(victim))
                return null;

            ulong netKey = victim.net != null ? victim.net.ID.Value : (ulong)victim.userID;
            if (_dmgGuard.Contains(netKey))
                return true;

            float dmg = info.damageTypes.Total();
            if (dmg <= 0f)
                return null;

            _dmgGuard.Add(netKey);
            try
            {
                MakeDamageable(victim);

                float next = victim.health - dmg;
                if (next <= 0f)
                {
                    victim.health = 0f;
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
                    victim.health = next;
                    try { victim.SendNetworkUpdate(); } catch { /* ignore */ }
                }
            }
            finally
            {
                _dmgGuard.Remove(netKey);
            }

            return true;
        }

        private BasePlayer SpawnBot(Vector3 pos, Quaternion rot, string displayName)
        {
            string name = string.IsNullOrWhiteSpace(displayName) ? "Бот" : displayName.Trim();
            if (name.Length > 24)
                name = name.Substring(0, 24);

            ulong id = AllocBotId();
            PurgePlayerId(id);

            BasePlayer bot = TrySpawnPrimary(pos, rot, name, id);
            if (bot == null)
                bot = TrySpawnFallback(pos, rot, name, id);

            if (bot == null)
                return null;

            try
            {
                bot.InitializeHealth(100f, 100f);
                bot.health = 100f;
                if (bot.inventory != null)
                    bot.inventory.Strip();

                PlantOnGround(bot);
                try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
                NextTick(() =>
                {
                    if (bot != null && !bot.IsDestroyed)
                        PlantOnGround(bot);
                });
            }
            catch (Exception ex)
            {
                PrintWarning("Bot post-init: " + ex.Message);
            }

            RememberBot(bot, id);
            Puts("Spawned player-bot «" + bot.displayName + "» steam=" + id
                 + " net=" + (bot.net != null ? bot.net.ID.Value.ToString() : "?")
                 + " at " + bot.transform.position);
            return bot;
        }

        /// <summary>HumanNPC order: set userID before Spawn (same appearance seed for corpse).</summary>
        private BasePlayer TrySpawnPrimary(Vector3 pos, Quaternion rot, string name, ulong id)
        {
            BaseEntity ent;
            try
            {
                ent = GameManager.server.CreateEntity(Prefab, pos, rot, false);
            }
            catch (Exception ex)
            {
                PrintWarning("CreateEntity primary failed: " + ex.Message);
                return null;
            }

            BasePlayer bot = ent as BasePlayer;
            if (bot == null)
            {
                if (ent != null)
                    ent.Kill();
                return null;
            }

            ApplyIdentity(bot, id, name);

            try
            {
                bot.Spawn();
                return bot;
            }
            catch (ArgumentException ex)
            {
                PrintWarning("Bot Spawn primary duplicate — fallback: " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }
            catch (Exception ex)
            {
                PrintWarning("Bot Spawn primary failed: " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }
        }

        /// <summary>Carbon-safe: Spawn then stamp userID (0.1.6 path).</summary>
        private BasePlayer TrySpawnFallback(Vector3 pos, Quaternion rot, string name, ulong id)
        {
            BaseEntity ent;
            try
            {
                ent = GameManager.server.CreateEntity(Prefab, pos, rot, false);
            }
            catch (Exception ex)
            {
                PrintWarning("CreateEntity fallback failed: " + ex.Message);
                return null;
            }

            BasePlayer bot = ent as BasePlayer;
            if (bot == null)
            {
                if (ent != null)
                    ent.Kill();
                return null;
            }

            bot.enableSaving = false;
            bot.SetFlag(BaseEntity.Flags.Reserved1, true);
            EnsureTag(bot, id);

            try
            {
                bot.Spawn();
            }
            catch (Exception ex)
            {
                PrintWarning("Bot Spawn fallback failed: " + ex.Message);
                try { bot.Kill(); } catch { /* ignore */ }
                PurgePlayerId(id);
                return null;
            }

            ApplyIdentity(bot, id, name);
            try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
            return bot;
        }

        private static void ApplyIdentity(BasePlayer bot, ulong id, string name)
        {
            bot.enableSaving = false;
            bot.SetFlag(BaseEntity.Flags.Reserved1, true);
            bot.userID = id;
            bot.UserIDString = id.ToString();
            bot.displayName = name;
            EnsureTag(bot, id);
        }

        private static void EnsureTag(BasePlayer bot, ulong id)
        {
            if (bot == null || bot.gameObject == null)
                return;
            HazyavaBotTag tag = bot.gameObject.GetComponent<HazyavaBotTag>();
            if (tag == null)
                tag = bot.gameObject.AddComponent<HazyavaBotTag>();
            tag.SteamId = id;
        }

        private void RememberBot(BasePlayer bot, ulong steamId)
        {
            _botSteamIds.Add(steamId);
            if (bot != null && bot.net != null)
                _botNetIds.Add(bot.net.ID.Value);
        }

        private void ForgetBot(BasePlayer bot)
        {
            if (bot == null)
                return;
            ulong sid = (ulong)bot.userID;
            _botSteamIds.Remove(sid);
            HazyavaBotTag tag = bot.GetComponent<HazyavaBotTag>();
            if (tag != null)
                _botSteamIds.Remove(tag.SteamId);
            if (bot.net != null)
                _botNetIds.Remove(bot.net.ID.Value);
        }

        private bool IsOurBotEntity(BasePlayer bp)
        {
            if (bp == null || bp.IsDestroyed)
                return false;
            if (bp.IsConnected)
                return false;

            if (bp.GetComponent<HazyavaBotTag>() != null)
                return true;

            if (bp.HasFlag(BaseEntity.Flags.Reserved1))
                return true;

            if (bp.net != null && _botNetIds.Contains(bp.net.ID.Value))
                return true;

            ulong id = (ulong)bp.userID;
            if (_botSteamIds.Contains(id))
                return true;

            return id >= BotIdMin && id <= BotIdMax;
        }

        /// <summary>HumanNPC-style world scan — fakes often missing from allPlayerList after detach/reload.</summary>
        private List<BasePlayer> EnumerateOurBots()
        {
            List<BasePlayer> list = new List<BasePlayer>();
            BasePlayer[] all;
            try
            {
                all = UnityEngine.Object.FindObjectsOfType<BasePlayer>(true);
            }
            catch
            {
                all = Resources.FindObjectsOfTypeAll<BasePlayer>();
            }

            if (all == null)
                return list;

            for (int i = 0; i < all.Length; i++)
            {
                BasePlayer bp = all[i];
                if (!IsOurBotEntity(bp))
                    continue;
                if (!list.Contains(bp))
                    list.Add(bp);
            }

            return list;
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
                if (_botSteamIds.Contains(id))
                    continue;
                return id;
            }
            return BotIdMin + (ulong)UnityEngine.Random.Range(1, 99999);
        }

        private BasePlayer FindAnyPlayer(ulong id)
        {
            BasePlayer p = BasePlayer.FindByID(id) ?? BasePlayer.FindSleeping(id);
            if (p != null)
                return p;

            foreach (BasePlayer bp in EnumerateOurBots())
            {
                if ((ulong)bp.userID == id)
                    return bp;
                HazyavaBotTag tag = bp.GetComponent<HazyavaBotTag>();
                if (tag != null && tag.SteamId == id)
                    return bp;
            }

            return null;
        }

        private void PurgePlayerId(ulong id)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                BasePlayer existing = FindAnyPlayer(id);
                if (existing == null || existing.IsDestroyed)
                    break;
                DetachFromPlayerLists(existing);
                HardKill(existing);
            }
            _botSteamIds.Remove(id);
        }

        private static void DetachFromPlayerLists(BasePlayer bot)
        {
            if (bot == null)
                return;
            try { BasePlayer.sleepingPlayerList.Remove(bot); } catch { /* ignore */ }
            try { BasePlayer.activePlayerList.Remove(bot); } catch { /* ignore */ }
        }

        private static void HardKill(BasePlayer bot)
        {
            if (bot == null || bot.IsDestroyed)
                return;
            try { bot.KillMessage(); }
            catch
            {
                try { bot.Kill(); } catch { /* ignore */ }
            }
        }

        /// <summary>Kill our bots; optional displayName substring filter (case-insensitive).</summary>
        private int KillBots(string nameFilter)
        {
            string filter = string.IsNullOrWhiteSpace(nameFilter) ? null : nameFilter.Trim();
            int n = 0;
            foreach (BasePlayer bot in EnumerateOurBots())
            {
                if (filter != null)
                {
                    string dn = bot.displayName ?? string.Empty;
                    if (dn.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                ForgetBot(bot);
                DetachFromPlayerLists(bot);
                HardKill(bot);
                n++;
            }

            if (filter == null)
            {
                _botSteamIds.Clear();
                _botNetIds.Clear();
            }

            return n;
        }
    }
}
