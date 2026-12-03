using System;
using System.Collections.Generic;
using System.Reflection;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Hazyava Bot", "Hazyava", "0.3.0")]
    [Description("player.prefab bots: nameplate, team join, light retaliate AI")]
    public class HazyavaBot : RustPlugin
    {
        private const string Prefab = "assets/prefabs/player/player.prefab";
        private const string PermAdmin = "hazyavabot.admin";

        /// <summary>SteamID range reserved for our bots (never a real Steam account).</summary>
        private const ulong BotIdMin = 90000000000000000UL;
        private const ulong BotIdMax = 90000000000099999UL;

        private static readonly int GroundMask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");

        private static readonly FieldInfo DisplayNameField =
            typeof(BasePlayer).GetField("_displayName", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly HashSet<ulong> _botSteamIds = new HashSet<ulong>();
        private readonly HashSet<ulong> _botNetIds = new HashSet<ulong>();
        private readonly HashSet<ulong> _dmgGuard = new HashSet<ulong>();
        private ulong _nextBotId;

        /// <summary>Marker like HumanNPC.HumanPlayer — survives list detach; kill/find via FindObjectsOfType.</summary>
        private class HazyavaBotTag : MonoBehaviour
        {
            public ulong SteamId;
        }

        /// <summary>Minimal combat: face attacker + fire held AttackEntity.</summary>
        private class HazyavaBotBrain : MonoBehaviour
        {
            public BasePlayer Bot;
            public BasePlayer Target;
            public float NextShot;
            public float AggroUntil;

            private void Update()
            {
                if (Bot == null || Bot.IsDestroyed || Bot.IsDead())
                {
                    Destroy(this);
                    return;
                }

                if (Target == null || Target.IsDestroyed || Target.IsDead() || Time.realtimeSinceStartup > AggroUntil)
                {
                    Target = null;
                    return;
                }

                Vector3 to = Target.transform.position - Bot.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(to.normalized);
                    Bot.OverrideViewAngles(look.eulerAngles);
                    Bot.eyes?.NetworkUpdate(look);
                }

                if (Time.realtimeSinceStartup < NextShot)
                    return;

                if (!EnsureWeapon(Bot))
                    return;

                AttackEntity atk = Bot.GetHeldEntity() as AttackEntity;
                if (atk == null)
                    return;

                BaseProjectile gun = atk as BaseProjectile;
                if (gun != null && gun.primaryMagazine != null)
                {
                    if (gun.primaryMagazine.contents <= 0)
                        gun.primaryMagazine.contents = gun.primaryMagazine.capacity;
                }

                try { atk.ServerUse(); }
                catch { /* ignore */ }

                NextShot = Time.realtimeSinceStartup + 0.55f;
                AggroUntil = Time.realtimeSinceStartup + 20f;
                try { Bot.SendNetworkUpdate(); } catch { /* ignore */ }
            }

            private static bool EnsureWeapon(BasePlayer bot)
            {
                if (bot == null || bot.inventory == null)
                    return false;

                Item active = bot.GetActiveItem();
                if (active != null && active.GetHeldEntity() is AttackEntity)
                    return true;

                ItemContainer belt = bot.inventory.containerBelt;
                if (belt != null)
                {
                    for (int i = 0; i < belt.capacity; i++)
                    {
                        Item it = belt.GetSlot(i);
                        if (it == null)
                            continue;
                        if (it.GetHeldEntity() is AttackEntity)
                        {
                            bot.UpdateActiveItem(it.uid);
                            return true;
                        }
                    }
                }

                ItemDefinition def = ItemManager.FindItemDefinition("pistol.semiauto");
                if (def == null)
                    return false;

                Item gun = ItemManager.Create(def, 1);
                if (gun == null)
                    return false;

                if (!gun.MoveToContainer(belt))
                {
                    gun.Remove();
                    return false;
                }

                ItemDefinition ammoDef = ItemManager.FindItemDefinition("ammo.pistol");
                if (ammoDef != null)
                {
                    Item ammo = ItemManager.Create(ammoDef, 60);
                    if (ammo != null && !ammo.MoveToContainer(bot.inventory.containerMain))
                        ammo.Remove();
                }

                bot.UpdateActiveItem(gun.uid);
                BaseProjectile proj = gun.GetHeldEntity() as BaseProjectile;
                if (proj != null && proj.primaryMagazine != null)
                    proj.primaryMagazine.contents = proj.primaryMagazine.capacity;

                return true;
            }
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
            Puts("HazyavaBot v0.3.0: nameplate + team auto-join + retaliate");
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
                    player.ChatMessage("Бот «" + name + "» — нік/команда/відстріл. /bot team — у твою команду.");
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

            if (sub == "team" || sub == "t")
            {
                BasePlayer bot = FindBotNear(player, 8f);
                if (bot == null)
                {
                    player.ChatMessage("Поблизу немає нашого бота (до 8м). Підійди ближче.");
                    return;
                }

                if (JoinAdminTeam(player, bot))
                    player.ChatMessage("Бот «" + (bot.displayName ?? "?") + "» у твоїй команді.");
                else
                    player.ChatMessage("Не вдалося додати бота в команду.");
                return;
            }

            player.ChatMessage(" /bot spawn [ім'я]\n /bot team — найближчого бота в команду\n /bot kill [ім'я]");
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
            ApplyPresence(bot);

            try
            {
                if (bot.modelState != null)
                    bot.modelState.onground = true;
            }
            catch { /* ignore */ }

            try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
        }

        /// <summary>Awake + nameplate visibility + active list (team invite / emotions).</summary>
        private static void ApplyPresence(BasePlayer bot)
        {
            if (bot == null || bot.IsDestroyed)
                return;

            try { bot.EndSleeping(); } catch { /* ignore */ }
            try { bot.SetPlayerFlag(BasePlayer.PlayerFlags.Sleeping, false); } catch { /* ignore */ }
            try { bot.syncPosition = true; } catch { /* ignore */ }
            try { bot.EnablePlayerCollider(); } catch { /* ignore */ }

            if (bot.lifestate != BaseCombatEntity.LifeState.Alive)
                bot.lifestate = BaseCombatEntity.LifeState.Alive;

            try
            {
                if (!BasePlayer.activePlayerList.Contains(bot))
                    BasePlayer.activePlayerList.Add(bot);
            }
            catch { /* ignore */ }

            try { BasePlayer.sleepingPlayerList.Remove(bot); } catch { /* ignore */ }
        }

        private void KeepBotsAwake()
        {
            if (_botNetIds.Count == 0 && _botSteamIds.Count == 0)
                return;

            foreach (BasePlayer bot in EnumerateOurBots())
            {
                ApplyPresence(bot);
                if (bot.IsSleeping())
                    ApplyPresence(bot);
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

            BasePlayer attacker = info.InitiatorPlayer;
            if (attacker != null && !attacker.IsNpc && attacker != victim)
                Aggro(victim, attacker);

            _dmgGuard.Add(netKey);
            try
            {
                ApplyPresence(victim);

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

        private static void Aggro(BasePlayer bot, BasePlayer attacker)
        {
            if (bot == null || attacker == null)
                return;

            HazyavaBotBrain brain = bot.GetComponent<HazyavaBotBrain>();
            if (brain == null)
            {
                brain = bot.gameObject.AddComponent<HazyavaBotBrain>();
                brain.Bot = bot;
            }

            brain.Target = attacker;
            brain.AggroUntil = Time.realtimeSinceStartup + 25f;
            brain.NextShot = Time.realtimeSinceStartup + 0.35f;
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

                GiveStarterLoadout(bot);
                PlantOnGround(bot);
                SetBotName(bot, name);
                try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
                NextTick(() =>
                {
                    if (bot != null && !bot.IsDestroyed)
                    {
                        PlantOnGround(bot);
                        SetBotName(bot, name);
                    }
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

        private static void GiveStarterLoadout(BasePlayer bot)
        {
            if (bot == null || bot.inventory == null)
                return;

            ItemDefinition gunDef = ItemManager.FindItemDefinition("pistol.semiauto");
            if (gunDef != null)
            {
                Item gun = ItemManager.Create(gunDef, 1);
                if (gun != null && !gun.MoveToContainer(bot.inventory.containerBelt))
                    gun.Remove();
                else if (gun != null)
                    bot.UpdateActiveItem(gun.uid);
            }

            ItemDefinition ammoDef = ItemManager.FindItemDefinition("ammo.pistol");
            if (ammoDef != null)
            {
                Item ammo = ItemManager.Create(ammoDef, 60);
                if (ammo != null && !ammo.MoveToContainer(bot.inventory.containerMain))
                    ammo.Remove();
            }
        }

        private static void SetBotName(BasePlayer bot, string name)
        {
            if (bot == null || string.IsNullOrEmpty(name))
                return;

            try
            {
                if (DisplayNameField != null)
                    DisplayNameField.SetValue(bot, name);
            }
            catch { /* ignore */ }

            try { bot.displayName = name; } catch { /* ignore */ }
            try { bot._name = name; } catch { /* ignore */ }

            try
            {
                if (ServerMgr.Instance != null && ServerMgr.Instance.persistance != null)
                    ServerMgr.Instance.persistance.SetPlayerName(bot.userID, name);
            }
            catch { /* ignore */ }

            try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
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
                SetBotName(bot, name);
                ApplyPresence(bot);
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
            SetBotName(bot, name);
            ApplyPresence(bot);
            try { bot.SendNetworkUpdateImmediate(); } catch { /* ignore */ }
            return bot;
        }

        private static void ApplyIdentity(BasePlayer bot, ulong id, string name)
        {
            bot.enableSaving = false;
            bot.SetFlag(BaseEntity.Flags.Reserved1, true);
            bot.userID = id;
            bot.UserIDString = id.ToString();
            SetBotName(bot, name);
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

        private BasePlayer FindBotNear(BasePlayer admin, float radius)
        {
            if (admin == null)
                return null;

            BasePlayer best = null;
            float bestSq = radius * radius;
            Vector3 origin = admin.transform.position;

            foreach (BasePlayer bot in EnumerateOurBots())
            {
                float sq = (bot.transform.position - origin).sqrMagnitude;
                if (sq > bestSq)
                    continue;
                bestSq = sq;
                best = bot;
            }

            return best;
        }

        private bool JoinAdminTeam(BasePlayer admin, BasePlayer bot)
        {
            if (admin == null || bot == null || RelationshipManager.ServerInstance == null)
                return false;

            try
            {
                RelationshipManager.PlayerTeam team = null;
                if (admin.currentTeam != 0UL)
                    team = RelationshipManager.ServerInstance.FindTeam(admin.currentTeam);

                if (team == null)
                {
                    team = RelationshipManager.ServerInstance.CreateTeam();
                    team.teamLeader = admin.userID;
                    team.AddPlayer(admin);
                }

                if (bot.currentTeam != 0UL && bot.currentTeam != team.teamID)
                {
                    RelationshipManager.PlayerTeam old =
                        RelationshipManager.ServerInstance.FindTeam(bot.currentTeam);
                    try { old?.RemovePlayer((ulong)bot.userID); } catch { /* ignore */ }
                    bot.currentTeam = 0UL;
                }

                if (!team.members.Contains(bot.userID))
                    team.AddPlayer(bot);

                bot.currentTeam = team.teamID;
                try { team.MarkDirty(); } catch { /* ignore */ }
                try { bot.SendNetworkUpdate(); } catch { /* ignore */ }
                try { admin.SendNetworkUpdate(); } catch { /* ignore */ }
                return true;
            }
            catch (Exception ex)
            {
                PrintWarning("JoinAdminTeam: " + ex.Message);
                return false;
            }
        }

        /// <summary>Vanilla nearby invite — auto-accept for our bots.</summary>
        private void OnTeamInvite(BasePlayer inviter, BasePlayer target)
        {
            if (inviter == null || target == null || !IsOurBotEntity(target))
                return;

            NextTick(() =>
            {
                if (inviter == null || inviter.IsDestroyed || target == null || target.IsDestroyed)
                    return;
                JoinAdminTeam(inviter, target);
            });
        }

        private object OnTeamMemberInvite(RelationshipManager.PlayerTeam team, BasePlayer inviter, ulong targetId)
        {
            BasePlayer bot = FindAnyPlayer(targetId);
            if (bot == null || !IsOurBotEntity(bot))
                return null;

            NextTick(() =>
            {
                if (bot == null || bot.IsDestroyed)
                    return;
                if (inviter != null && !inviter.IsDestroyed)
                    JoinAdminTeam(inviter, bot);
                else if (team != null)
                {
                    try
                    {
                        if (!team.members.Contains(bot.userID))
                            team.AddPlayer(bot);
                        bot.currentTeam = team.teamID;
                    }
                    catch { /* ignore */ }
                }
            });
            return null;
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
