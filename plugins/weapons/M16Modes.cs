using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("M16 Modes", "Hazyava", "1.0.0")]
    [Description("M16A2 Burst↔Auto (LR cadence/FX).")]
    public class M16Modes : RustPlugin
    {
        [PluginReference] private Plugin AdmTool;
        // --- Component shortnames ---
        private const string ShortUzi = "smg.uzi";
        private const string ShortM16 = "m16a2";
        private const string ShortMp5 = "smg.mp5";
        private const string ShortLr = "rifle.lr300";
        private const string ModeDotsUi = "M16Modes.Dots";

        // Vanilla ToggleFireMode toggles this flag (see BaseProjectile.ToggleFireMode IL).
        private const BaseEntity.Flags BurstToggleFlag = (BaseEntity.Flags)16384; // Reserved6

        private const float FireIntervalOverride = 0f;
        private const float DamageMultiplier = 1f;
        private const bool EstimateHitArea = true;
        private const bool ViewKick = true;
        private const float ViewKickPitchScale = 1f;
        private const float ViewKickYawScale = 1f;
        private const bool DeployStockOnNewUzi = false;

        private const float MinFireInterval = 0.03f;
        private const float SimulationStep = 1f / 32f;
        private const float MaxTravelTime = 4f;
        private const int ProjectileMask = 1220225793;

        private static M16Modes _plugin;
        private static readonly Effect ReusableEffect = new Effect();

        private Configuration _config;
        private readonly Dictionary<ulong, FireState> _states = new Dictionary<ulong, FireState>();
        private readonly Dictionary<ulong, FireModeKind> _itemModes = new Dictionary<ulong, FireModeKind>();
        private readonly Dictionary<int, Dictionary<HitArea, uint>> _boneIdsBySkeleton = new Dictionary<int, Dictionary<HitArea, uint>>();
        private ProjectileSimulator _simulator;
        private bool _modesDirty;

        private WeaponBaseline _m16Base;
        private WeaponBaseline _mp5Base;
        private WeaponBaseline _lrBase;
        /// <summary>LR-300 single-shot attack FX — M16 Auto must not use M16 burst attack clip.</summary>
        private string _lrAttackFx = string.Empty;
        private string _lrSilencedAttackFx = string.Empty;

        private enum FireModeKind
        {
            Semi = 0,
            Burst = 1,
            Auto = 2
        }

        private class Configuration
        {
            public bool UziUnfoldedFullAuto = true;
            public bool M16A2FireModes = true;
            public bool NotifyModeChange = false;
            /// <summary>M16 Auto uses LR-300 repeatDelay. Set false to use M16 base cadence.</summary>
            public bool M16AutoUseLrFireRate = true;
        }

        private class StoredModesData
        {
            public Dictionary<string, string> Modes = new Dictionary<string, string>();
        }

        private class WeaponBaseline
        {
            public float RepeatDelay;
            public float AimCone;
            public float HipAimCone;
            public float AimconePenaltyPerShot;
            public float AimConePenaltyMax;
            public float InternalBurstFireRateScale;
            public float InternalBurstRecoilScale;
            public RecoilSnapshot Recoil;
        }

        private class RecoilSnapshot
        {
            public float YawMin;
            public float YawMax;
            public float PitchMin;
            public float PitchMax;
            public float TimeMin;
            public float TimeMax;
            public float AdsScale;
            public float MovementPenalty;
        }

        private class FireState
        {
            public BasePlayer Player;
            public BaseProjectile Weapon;
            public Timer Timer;
            public int LastAmmo;
            public float LastClientShotTime = float.NegativeInfinity;
            public float AimconePenalty;
            public float LastShotTime = float.NegativeInfinity;
            public int ShotsFired;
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
                    throw new Exception("null config");
            }
            catch
            {
                PrintWarning("Config invalid — writing defaults.");
                LoadDefaultConfig();
            }

            // No chat spam on M / firemode toggle.
            _config.NotifyModeChange = false;
            _config.UziUnfoldedFullAuto = false;
            _config.M16A2FireModes = true;
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void Init()
        {
            _plugin = this;
            cmd.AddChatCommand("wmodes", this, nameof(CmdWeaponModes));
            cmd.AddChatCommand("wauto", this, nameof(CmdWeaponAutoDebug));
            cmd.AddChatCommand("fm", this, nameof(CmdFireModeToggle));
            LoadModes();
        }

        private void OnServerInitialized()
        {
            _simulator = new GameObject("M16ModesSimulator").AddComponent<ProjectileSimulator>();
            CacheBaselines();
            if (_m16Base != null && _lrBase != null)
                Puts($"M16 repeatDelay={_m16Base.RepeatDelay:F3}s | LR repeatDelay={_lrBase.RepeatDelay:F3}s | AutoUseLrFireRate={_config.M16AutoUseLrFireRate}");
            Puts($"M16Modes v1.0.0: Uzi={_config.UziUnfoldedFullAuto} M16={_config.M16A2FireModes} LrFx={!string.IsNullOrEmpty(_lrAttackFx)} ammoVia=/at");

            // Re-apply after reload so held guns keep Auto + LR recoil.
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                if (player == null || !player.IsConnected)
                    continue;
                SyncHeldWeaponUi(player);
            }

            timer.Every(5f, FlushModesIfDirty);
        }

        private void Unload()
        {
            FlushModesIfDirty();

            foreach (FireState state in _states.Values)
                StopAutoFire(state);
            _states.Clear();

            foreach (BasePlayer player in BasePlayer.activePlayerList)
                ClearModeDotsUi(player);

            if (_simulator != null)
                UnityEngine.Object.Destroy(_simulator.gameObject);

            _plugin = null;
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player == null)
                return;

            ClearModeDotsUi(player);

            ulong userId = (ulong)player.userID;
            FireState state;
            if (_states.TryGetValue(userId, out state))
            {
                StopAutoFire(state);
                _states.Remove(userId);
            }
        }

        private void CmdWeaponModes(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            player.ChatMessage(
                $"WeaponModes\n" +
                $"  Uzi={_config.UziUnfoldedFullAuto} | M16={_config.M16A2FireModes}\n" +
                "Uzi: open stock auto. M16: M Burst↔Auto.");

            BaseProjectile held = player.GetHeldEntity() as BaseProjectile;
            FireModeKind mode;
            if (TryGetStoredMode(held, out mode))
                player.ChatMessage($"Held {GetShortname(held)}: {ModeLabel(mode)}");
        }

        private void CmdFireModeToggle(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            BaseProjectile weapon = player.GetHeldEntity() as BaseProjectile;
            if (weapon == null)
            {
                player.ChatMessage("Hold M16.");
                return;
            }

            if (!HandleToggleFireMode(weapon))
                player.ChatMessage($"No custom modes for '{GetShortname(weapon) ?? weapon.ShortPrefabName}'.");
        }

        private void CmdWeaponAutoDebug(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            BaseProjectile weapon = player.GetHeldEntity() as BaseProjectile;
            if (weapon == null)
            {
                player.ChatMessage("Hold a gun.");
                return;
            }

            if (args != null && args.Length > 0 && args[0].Equals("dump", StringComparison.OrdinalIgnoreCase))
            {
                if (player.Connection == null || player.Connection.authLevel < 1)
                {
                    player.ChatMessage("Admin only: /wauto dump");
                    return;
                }

                DumpHeldFireMode(player, weapon);
                return;
            }

            // Same as /fm — M16 Burst↔Auto.
            if (!HandleToggleFireMode(weapon))
                player.ChatMessage("Hold M16 with modes enabled.");
        }

        private void DumpHeldFireMode(BasePlayer player, BaseProjectile weapon)
        {
            var sb = new System.Text.StringBuilder();
            string sn = GetShortname(weapon);
            sb.AppendLine($"sn={sn} type={weapon.GetType().Name} autoField={weapon.automatic} isBurst={weapon.isBurstWeapon} canChange={weapon.canChangeFireModes}");
            sb.AppendLine($"IsAutomatic={weapon.IsAutomatic()} UsingBurst={weapon.UsingBurstMode()} UsingInternalBurst={weapon.UsingInternalBurstMode()}");
            sb.AppendLine($"IsBurstDisabled={weapon.IsBurstDisabled()} IsBurstOnly={weapon.IsBurstModeOnly()} Eligable={weapon.IsBurstEligable()} count={weapon.GetBurstModeCount()}");
            sb.AppendLine($"HasAttackCooldown={weapon.HasAttackCooldown()} NextAttackTime={weapon.NextAttackTime:F3} now={Time.time:F3}");
            if (IsUziWeapon(weapon))
            {
                Uzi uzi = weapon as Uzi;
                bool stock = uzi != null && uzi.IsStockDeployed();
                sb.AppendLine($"Uzi stockDeployed={stock} wantsAuto={WantsServerAuto(player, weapon, sn)} cfg={_config.UziUnfoldedFullAuto}");
            }
            foreach (BaseEntity.Flags flag in Enum.GetValues(typeof(BaseEntity.Flags)))
            {
                if (!weapon.HasFlag(flag))
                    continue;
                string name = flag.ToString();
                if (name.IndexOf("Reserved", StringComparison.OrdinalIgnoreCase) >= 0 || name == "On" || name == "OnFire")
                    sb.Append($" {name}");
            }
            sb.AppendLine();
            if (weapon.children != null)
            {
                foreach (BaseEntity child in weapon.children)
                {
                    ProjectileWeaponMod mod = child as ProjectileWeaponMod;
                    if (mod == null)
                        continue;
                    sb.AppendLine($"mod {mod.ShortPrefabName}");
                    foreach (FieldInfo f in typeof(ProjectileWeaponMod).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.Name.IndexOf("burst", StringComparison.OrdinalIgnoreCase) < 0
                            && f.Name.IndexOf("fire", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        sb.AppendLine($"  {f.Name}={f.GetValue(mod)}");
                    }
                }
            }

            string msg = sb.ToString();
            Puts(msg);
            player.ChatMessage(msg);
        }

        // =====================================================================
        // Component 1 — Uzi (smg.uzi): unfolded stock → server full-auto
        // =====================================================================

        private void OnEntitySpawned(Uzi uzi)
        {
            if (!_config.UziUnfoldedFullAuto || !DeployStockOnNewUzi || Rust.Application.isLoadingSave)
                return;

            NextTick(() => DeployNewUziStock(uzi));
        }

        private static bool IsUziWeapon(BaseProjectile weapon)
        {
            if (weapon == null)
                return false;
            if (weapon is Uzi)
                return true;
            return GetShortname(weapon) == ShortUzi;
        }

        private static bool IsUziStockUnfolded(BaseProjectile weapon)
        {
            Uzi uzi = weapon as Uzi;
            return uzi != null && uzi.IsStockDeployed();
        }

        /// <summary>
        /// Hard stop conditions for Uzi autofire (release LMB / fold stock handled elsewhere).
        /// Soft interval / vanilla semi cooldown must NOT kill the loop — only skip a tick.
        /// </summary>
        private static bool UziHardBlocked(BasePlayer player, BaseProjectile weapon)
        {
            if (player.IsDead() || player.IsSleeping() || player.IsWounded() || player.IsIncapacitated())
                return true;
            if (player.InGesture || player.IsHeadUnderwater())
                return true;
            if (weapon.ServerIsReloading())
                return true;

            Item item = weapon.GetItem();
            return item == null || item.isBroken;
        }

        /// <summary>
        /// Cadence only. Ignore CanAttack / HasAttackCooldown — unfolded Uzi is client semi and
        /// NextAttackTime after server shots would falsely kill the loop mid-mag.
        /// </summary>
        private static bool UziIntervalReady(FireState state, BaseProjectile weapon)
        {
            float sinceShot = Time.time - state.LastShotTime;
            float need = Mathf.Max(MinFireInterval, GetFireInterval(weapon) * 0.85f);
            return sinceShot >= need || sinceShot < 0.001f;
        }

        // =====================================================================
        // M16 hooks — re-apply on spawn & equip
        // =====================================================================

        private void OnEntitySpawned(BaseProjectile weapon)
        {
            if (weapon == null || IsUziWeapon(weapon) || Rust.Application.isLoadingSave)
                return;

            NextTick(() => EnsureNativeWeapon(weapon));
            // Item link can lag one tick — retry so Auto + LR recoil are not lost on re-equip.
            timer.Once(0.05f, () => EnsureNativeWeapon(weapon));
            timer.Once(0.15f, () => EnsureNativeWeapon(weapon));
        }

        private void OnActiveItemChange(BasePlayer player, Item oldItem, ItemId newItemId)
        {
            if (player == null)
                return;

            ClearModeDotsUi(player);

            NextTick(() => SyncHeldWeaponUi(player));
            timer.Once(0.05f, () => SyncHeldWeaponUi(player));
            timer.Once(0.2f, () => SyncHeldWeaponUi(player));
        }

        private void SyncHeldWeaponUi(BasePlayer player)
        {
            if (player == null || !player.IsConnected)
                return;

            ClearModeDotsUi(player);
            BaseProjectile held = player.GetHeldEntity() as BaseProjectile;
            EnsureNativeWeapon(held);
        }

        private static void DeployNewUziStock(Uzi uzi)
        {
            if (_plugin == null || uzi == null || uzi.IsDestroyed || uzi.IsStockDeployed())
                return;

            BaseEntity parent = uzi.GetParentEntity();
            if (parent != null && (parent.IsNpc || !(parent is BasePlayer)))
                return;

            uzi.SetStockDeployed(true);
        }

        private void CacheBaselines()
        {
            _m16Base = CaptureBaseline(GetPrefabProjectile(ShortM16));
            _mp5Base = CaptureBaseline(GetPrefabProjectile(ShortMp5));

            BaseProjectile lrPrefab = GetPrefabProjectile(ShortLr);
            _lrBase = CaptureBaseline(lrPrefab);
            _lrAttackFx = string.Empty;
            _lrSilencedAttackFx = string.Empty;
            if (lrPrefab != null)
            {
                if (lrPrefab.attackFX != null)
                    _lrAttackFx = lrPrefab.attackFX.resourcePath ?? string.Empty;
                if (lrPrefab.silencedAttack != null && lrPrefab.silencedAttack.isValid)
                    _lrSilencedAttackFx = lrPrefab.silencedAttack.resourcePath ?? string.Empty;
            }

            if (_m16Base == null) PrintWarning("M16 prefab baseline missing");
            if (_mp5Base == null) PrintWarning("MP5 prefab baseline missing");
            if (_lrBase == null) PrintWarning("LR300 prefab baseline missing");
            if (string.IsNullOrEmpty(_lrAttackFx)) PrintWarning("LR300 attackFX path missing — M16 Auto may keep burst sound");
            else Puts($"LR attackFX cached: {_lrAttackFx}");
        }

        private static BaseProjectile GetPrefabProjectile(string shortname)
        {
            ItemDefinition def = ItemManager.FindItemDefinition(shortname);
            if (def == null)
                return null;

            ItemModEntity mod = def.GetComponent<ItemModEntity>();
            GameObject go = mod != null && mod.entityPrefab != null ? mod.entityPrefab.Get() : null;
            return go != null ? go.GetComponent<BaseProjectile>() : null;
        }

        private static WeaponBaseline CaptureBaseline(BaseProjectile weapon)
        {
            if (weapon == null)
                return null;

            return new WeaponBaseline
            {
                RepeatDelay = weapon.repeatDelay,
                AimCone = weapon.aimCone,
                HipAimCone = weapon.hipAimCone,
                AimconePenaltyPerShot = weapon.aimconePenaltyPerShot,
                AimConePenaltyMax = weapon.aimConePenaltyMax,
                InternalBurstFireRateScale = weapon.internalBurstFireRateScale,
                InternalBurstRecoilScale = weapon.internalBurstRecoilScale,
                Recoil = CaptureRecoil(weapon.recoilProperties)
            };
        }

        private static RecoilSnapshot CaptureRecoil(RecoilProperties recoil)
        {
            if (recoil == null)
                return null;

            return new RecoilSnapshot
            {
                YawMin = recoil.recoilYawMin,
                YawMax = recoil.recoilYawMax,
                PitchMin = recoil.recoilPitchMin,
                PitchMax = recoil.recoilPitchMax,
                TimeMin = recoil.timeToTakeMin,
                TimeMax = recoil.timeToTakeMax,
                AdsScale = recoil.ADSScale,
                MovementPenalty = recoil.movementPenalty
            };
        }

        // =====================================================================
        // M16A2: Burst↔Auto (LR recoil / optional LR firerate)
        // =====================================================================

        private void EnsureNativeWeapon(BaseProjectile weapon)
        {
            if (weapon == null || weapon.IsDestroyed)
                return;

            string shortname = GetShortname(weapon);
            ulong id = GetItemUid(weapon);

            // Too early — held entity not linked to Item yet.
            if (id == 0ul && shortname == ShortM16)
                return;

            if (shortname == ShortM16 && _config.M16A2FireModes)
            {
                weapon.canChangeFireModes = true;
                FireModeKind mode = GetOrInitMode(weapon, FireModeKind.Burst);
                if (mode != FireModeKind.Burst && mode != FireModeKind.Auto)
                    mode = FireModeKind.Burst;
                ApplyMode(weapon, mode, false);
            }
        }

        private bool HandleToggleFireMode(BaseProjectile weapon)
        {
            if (weapon == null)
                return false;

            string shortname = GetShortname(weapon);
            if (shortname == ShortM16 && _config.M16A2FireModes)
            {
                FireModeKind current = GetOrInitMode(weapon, FireModeKind.Burst);
                if (current != FireModeKind.Burst && current != FireModeKind.Auto)
                    current = FireModeKind.Burst;

                FireModeKind next = current == FireModeKind.Burst ? FireModeKind.Auto : FireModeKind.Burst;
                ApplyMode(weapon, next, true);
                return true;
            }

            return false;
        }

        private FireModeKind GetOrInitMode(BaseProjectile weapon, FireModeKind fallback)
        {
            ulong id = GetItemUid(weapon);
            if (id == 0ul)
                return fallback;

            FireModeKind mode;
            if (_itemModes.TryGetValue(id, out mode))
                return mode;

            RememberMode(id, fallback);
            return fallback;
        }

        private bool TryGetStoredMode(BaseProjectile weapon, out FireModeKind mode)
        {
            mode = FireModeKind.Burst;
            ulong id = GetItemUid(weapon);
            return id != 0ul && _itemModes.TryGetValue(id, out mode);
        }

        private void RememberMode(ulong itemUid, FireModeKind mode)
        {
            if (itemUid == 0ul)
                return;

            FireModeKind previous;
            if (_itemModes.TryGetValue(itemUid, out previous) && previous == mode)
                return;

            _itemModes[itemUid] = mode;
            _modesDirty = true;
        }

        private void LoadModes()
        {
            try
            {
                StoredModesData data = Interface.Oxide.DataFileSystem.ReadObject<StoredModesData>("M16Modes");
                _itemModes.Clear();
                if (data?.Modes == null)
                    return;

                foreach (KeyValuePair<string, string> kv in data.Modes)
                {
                    ulong id;
                    FireModeKind mode;
                    if (!ulong.TryParse(kv.Key, out id) || !Enum.TryParse(kv.Value, true, out mode))
                        continue;
                    _itemModes[id] = mode;
                }

                Puts($"Loaded {_itemModes.Count} persisted weapon mode(s).");
            }
            catch (Exception ex)
            {
                PrintWarning("LoadModes failed: " + ex.Message);
            }
        }

        private void FlushModesIfDirty()
        {
            if (!_modesDirty)
                return;

            try
            {
                StoredModesData data = new StoredModesData();
                foreach (KeyValuePair<ulong, FireModeKind> kv in _itemModes)
                    data.Modes[kv.Key.ToString()] = kv.Value.ToString();

                Interface.Oxide.DataFileSystem.WriteObject("M16Modes", data);
                _modesDirty = false;
            }
            catch (Exception ex)
            {
                PrintWarning("SaveModes failed: " + ex.Message);
            }
        }

        private static ulong GetItemUid(BaseProjectile weapon)
        {
            Item item = weapon != null ? weapon.GetItem() : null;
            return item != null ? (ulong)item.uid.Value : 0ul;
        }

        private void ApplyMode(BaseProjectile weapon, FireModeKind mode, bool notify)
        {
            if (weapon == null)
                return;

            string shortname = GetShortname(weapon);
            RememberMode(GetItemUid(weapon), mode);

            BasePlayer owner = weapon.GetOwnerPlayer();

            if (shortname == ShortM16 && _config.M16A2FireModes)
            {
                // Must stay burst-eligible so UsingBurstMode()/UI dots work (vanilla logic).
                weapon.canChangeFireModes = true;
                weapon.isBurstWeapon = true;
                ApplyM16Mode(weapon, mode);

                // This is what ToggleFireMode actually syncs to the client (not `automatic`).
                SetBurstEnabled(weapon, mode == FireModeKind.Burst);
                if (mode == FireModeKind.Auto)
                    ForceM16AutoClientState(weapon);
            }
            else
            {
                return;
            }

            Item item = weapon.GetItem();
            if (item != null)
                item.MarkDirty();

            if (notify && _config.NotifyModeChange && owner != null && owner.IsConnected)
                owner.ChatMessage($"{DisplayName(shortname)}: {ModeLabel(mode)}");
        }

        // Legacy CUI cleanup only.
        private void RefreshModeDotsUi(BasePlayer player, BaseProjectile weapon, FireModeKind mode)
        {
            if (player == null || !player.IsConnected)
                return;

            CuiHelper.DestroyUi(player, ModeDotsUi);
        }

        private void ClearModeDotsUi(BasePlayer player)
        {
            if (player != null && player.IsConnected)
                CuiHelper.DestroyUi(player, ModeDotsUi);
        }

        /// <summary>
        /// Mirrors vanilla ToggleFireMode: IsBurstDisabled = (HasFlag(Reserved6) == defaultOn).
        /// Burst UI/shooting on the client follows this networked flag.
        /// </summary>
        private static void SetBurstEnabled(BaseProjectile weapon, bool burstEnabled)
        {
            // IsBurstDisabled = (HasFlag(Reserved6) == defaultOn) — same as vanilla ToggleFireMode.
            bool flagValue = burstEnabled ? !weapon.defaultOn : weapon.defaultOn;
            BaseEntity.FlagsUpdateScope scope = weapon.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate_Flags);
            try
            {
                scope.Set(BurstToggleFlag, flagValue, false);
            }
            finally
            {
                ((IDisposable)scope).Dispose();
            }
        }

        /// <summary>
        /// Re-assert Auto state so ADS press/release cannot briefly re-enable client burst (3-round slip).
        /// </summary>
        private static void ForceM16AutoClientState(BaseProjectile weapon)
        {
            if (weapon == null)
                return;

            weapon.canChangeFireModes = true;
            weapon.isBurstWeapon = true;
            weapon.automatic = true;
            SetBurstEnabled(weapon, false);
        }

        private void ApplyM16Mode(BaseProjectile weapon, FireModeKind mode)
        {
            WeaponBaseline own = _m16Base ?? CaptureBaseline(weapon);
            if (own == null)
                return;

            EnsureOwnRecoil(weapon);

            if (mode == FireModeKind.Auto)
            {
                // Full copy of LR-300 recoil / spread / cadence — no M16 burst blend (that kicked too hard up).
                weapon.automatic = true;
                WeaponBaseline lr = _lrBase ?? own;
                ApplyRecoil(
                    weapon,
                    lr.Recoil ?? own.Recoil,
                    lr.AimCone,
                    lr.HipAimCone,
                    lr.AimconePenaltyPerShot,
                    lr.AimConePenaltyMax);
                weapon.repeatDelay = GetM16AutoFireInterval(weapon);
                weapon.internalBurstFireRateScale = 1f;
                weapon.internalBurstRecoilScale = 1f;
            }
            else
            {
                weapon.automatic = false;
                ApplyRecoil(weapon, own.Recoil, own.AimCone, own.HipAimCone, own.AimconePenaltyPerShot, own.AimConePenaltyMax);
                weapon.repeatDelay = own.RepeatDelay;
                weapon.internalBurstFireRateScale = own.InternalBurstFireRateScale;
                weapon.internalBurstRecoilScale = own.InternalBurstRecoilScale;
            }
        }

        private static FieldInfo _recoilField;

        private static void EnsureOwnRecoil(BaseProjectile weapon)
        {
            if (weapon.recoilProperties == null)
                return;

            // Per-entity copy so we never mutate shared prefab ScriptableObject.
            if (weapon.recoilProperties.name != null && weapon.recoilProperties.name.IndexOf("(Mode)", StringComparison.Ordinal) >= 0)
                return;

            RecoilProperties clone = UnityEngine.Object.Instantiate(weapon.recoilProperties);
            clone.name = weapon.recoilProperties.name + " (Mode)";
            if (weapon.recoilProperties.newRecoilOverride != null)
            {
                RecoilProperties nested = UnityEngine.Object.Instantiate(weapon.recoilProperties.newRecoilOverride);
                nested.name = weapon.recoilProperties.newRecoilOverride.name + " (Mode)";
                clone.newRecoilOverride = nested;
            }

            SetRecoilProperties(weapon, clone);
        }

        private static void SetRecoilProperties(BaseProjectile weapon, RecoilProperties value)
        {
            if (_recoilField == null)
            {
                // Runtime field is `recoil`; `recoilProperties` is a read-only wrapper property.
                _recoilField = typeof(BaseProjectile).GetField("recoil", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }

            if (_recoilField != null)
                _recoilField.SetValue(weapon, value);
            else
                _plugin?.PrintWarning("Could not set per-weapon RecoilProperties (read-only); modes share prefab recoil.");
        }

        private static RecoilSnapshot ScaleRecoil(RecoilSnapshot src, float scale)
        {
            if (src == null)
                return null;

            return new RecoilSnapshot
            {
                YawMin = src.YawMin * scale,
                YawMax = src.YawMax * scale,
                PitchMin = src.PitchMin * scale,
                PitchMax = src.PitchMax * scale,
                TimeMin = src.TimeMin,
                TimeMax = src.TimeMax,
                AdsScale = src.AdsScale,
                MovementPenalty = src.MovementPenalty
            };
        }

        private static RecoilSnapshot BlendRecoil(RecoilSnapshot own, RecoilSnapshot reference, float towardReference)
        {
            if (own == null)
                return ScaleRecoil(reference, 1f);
            if (reference == null)
                return ScaleRecoil(own, 1f);

            float t = Mathf.Clamp01(towardReference);
            return new RecoilSnapshot
            {
                YawMin = Mathf.Lerp(own.YawMin, reference.YawMin, t),
                YawMax = Mathf.Lerp(own.YawMax, reference.YawMax, t),
                PitchMin = Mathf.Lerp(own.PitchMin, reference.PitchMin, t),
                PitchMax = Mathf.Lerp(own.PitchMax, reference.PitchMax, t),
                TimeMin = Mathf.Lerp(own.TimeMin, reference.TimeMin, t),
                TimeMax = Mathf.Lerp(own.TimeMax, reference.TimeMax, t),
                AdsScale = Mathf.Lerp(own.AdsScale, reference.AdsScale, t),
                MovementPenalty = Mathf.Lerp(own.MovementPenalty, reference.MovementPenalty, t)
            };
        }

        private static void ApplyRecoil(BaseProjectile weapon, RecoilSnapshot snap, float aimCone, float hipAimCone, float penaltyPerShot, float penaltyMax)
        {
            weapon.aimCone = aimCone;
            weapon.hipAimCone = hipAimCone;
            weapon.aimconePenaltyPerShot = penaltyPerShot;
            weapon.aimConePenaltyMax = penaltyMax;

            if (weapon.recoilProperties == null || snap == null)
                return;

            weapon.recoilProperties.recoilYawMin = snap.YawMin;
            weapon.recoilProperties.recoilYawMax = snap.YawMax;
            weapon.recoilProperties.recoilPitchMin = snap.PitchMin;
            weapon.recoilProperties.recoilPitchMax = snap.PitchMax;
            weapon.recoilProperties.timeToTakeMin = snap.TimeMin;
            weapon.recoilProperties.timeToTakeMax = snap.TimeMax;
            weapon.recoilProperties.ADSScale = snap.AdsScale;
            weapon.recoilProperties.movementPenalty = snap.MovementPenalty;

            if (weapon.recoilProperties.newRecoilOverride != null)
            {
                weapon.recoilProperties.newRecoilOverride.recoilYawMin = snap.YawMin;
                weapon.recoilProperties.newRecoilOverride.recoilYawMax = snap.YawMax;
                weapon.recoilProperties.newRecoilOverride.recoilPitchMin = snap.PitchMin;
                weapon.recoilProperties.newRecoilOverride.recoilPitchMax = snap.PitchMax;
            }
        }

        private static string ModeLabel(FireModeKind mode)
        {
            switch (mode)
            {
                case FireModeKind.Semi: return "SEMI (1)";
                case FireModeKind.Auto: return "AUTO";
                default: return "BURST (3)";
            }
        }

        private static string DisplayName(string shortname)
        {
            if (shortname == ShortM16) return "M16A2";
            if (shortname == ShortUzi) return "Uzi";
            return shortname;
        }

        private static string GetShortname(BaseProjectile weapon)
        {
            if (weapon == null)
                return null;

            Item item = weapon.GetItem();
            return item != null && item.info != null ? item.info.shortname : weapon.ShortPrefabName;
        }

        private bool WantsServerAuto(BasePlayer player, BaseProjectile weapon, string shortname)
        {
            // Component 1 — Uzi: only with unfolded (open) stock.
            if (IsUziWeapon(weapon))
                return _config.UziUnfoldedFullAuto && IsUziStockUnfolded(weapon);

            // M16 Auto needs server follow-up (automatic is not networked).
            if (shortname == ShortM16 && _config.M16A2FireModes)
                return GetOrInitMode(weapon, FireModeKind.Burst) == FireModeKind.Auto;

            return false;
        }

        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (player == null || input == null || !_config.M16A2FireModes)
                return;

            BaseProjectile weapon = player.GetHeldEntity() as BaseProjectile;
            if (weapon == null)
                return;

            // ADS toggle can desync burst flag → one accidental 3-round burst in Auto.
            if (!input.WasJustPressed(BUTTON.FIRE_SECONDARY) && !input.WasJustReleased(BUTTON.FIRE_SECONDARY))
                return;

            if (GetShortname(weapon) != ShortM16)
                return;

            if (GetOrInitMode(weapon, FireModeKind.Burst) != FireModeKind.Auto)
                return;

            ForceM16AutoClientState(weapon);
        }

        private void OnWeaponFired(BaseProjectile weapon, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot shoot)
        {
            if (weapon == null || player == null || !player.IsConnected)
                return;

            string shortname = GetShortname(weapon);
            if (!WantsServerAuto(player, weapon, shortname))
                return;

            // M16 Auto: client sometimes sends a burst packet on ADS flicker — pin flag again.
            if (shortname == ShortM16)
                ForceM16AutoClientState(weapon);

            FireState state = GetState(player);
            float now = Time.time;
            state.LastClientShotTime = now;
            RecoverSpread(state, weapon, now);
            RegisterShot(state, weapon, now);

            if (state.Timer != null)
                return;

            state.Weapon = weapon;
            state.LastAmmo = weapon.primaryMagazine.contents;
            float interval = shortname == ShortM16
                ? GetM16AutoFireInterval(weapon) // LR cadence — never burst internal scale
                : GetFireInterval(weapon);
            StartAutoLoop(state, interval, shortname);
        }

        #region Harmony

        [AutoPatch]
        [HarmonyPatch(typeof(BaseProjectile), "ToggleFireMode", new Type[] { typeof(BaseEntity.RPCMessage) })]
        private class ToggleFireModePatch
        {
            public static bool Prefix(BaseProjectile __instance, BaseEntity.RPCMessage msg)
            {
                if (_plugin == null)
                    return true;

                // M16: we own Burst↔Auto; other weapons keep vanilla ToggleFireMode.
                return !_plugin.HandleToggleFireMode(__instance);
            }
        }

        // M16 client is burst-only in prefab (canChangeFireModes not networked), so it keeps
        // sending 3 rapid CLProject RPCs. While Auto, accept the first and drop the rest;
        // server autofire owns sustained fire.
        [AutoPatch]
        [HarmonyPatch(typeof(BaseProjectile), "ProcessCLProject", new Type[] { typeof(BaseEntity.RPCMessage), typeof(bool), typeof(BaseMountable) })]
        private class ProcessCLProjectPatch
        {
            public static bool Prefix(BaseProjectile __instance, BaseEntity.RPCMessage msg, bool verified, BaseMountable mount)
            {
                if (_plugin == null || !verified || msg.player == null)
                    return true;

                return _plugin.AllowClientProjectile(__instance, msg.player);
            }
        }

        #endregion

        internal bool AllowClientProjectile(BaseProjectile weapon, BasePlayer player)
        {
            if (weapon == null || player == null || !_config.M16A2FireModes)
                return true;

            if (GetShortname(weapon) != ShortM16)
                return true;

            if (GetOrInitMode(weapon, FireModeKind.Burst) != FireModeKind.Auto)
                return true;

            // Keep burst flag off — if it flips back, client plays a full 3-kick burst anim.
            if (weapon.UsingBurstMode())
                ForceM16AutoClientState(weapon);

            FireState state = GetState(player);

            // Server loop already firing — drop client burst spam / ADS re-bursts.
            if (state.Timer != null && state.Weapon == weapon)
                return false;

            float now = Time.time;
            float autoInterval = GetM16AutoFireInterval(weapon);
            // Collapse client burst (gaps ~0.05–0.09s) without capping below LR cadence.
            float need = Mathf.Max(autoInterval * 0.75f, Mathf.Min(0.1f, autoInterval));
            if (state.LastClientShotTime > 0f && now - state.LastClientShotTime < need)
                return false;

            return true;
        }

        private float GetM16AutoFireInterval(BaseProjectile weapon)
        {
            // Test flag: LR-300 firerate vs M16 base (no burst internal scale).
            if (_config.M16AutoUseLrFireRate && _lrBase != null)
                return Mathf.Max(MinFireInterval, _lrBase.RepeatDelay);

            if (_m16Base != null)
                return Mathf.Max(MinFireInterval, _m16Base.RepeatDelay);

            return Mathf.Max(MinFireInterval, weapon != null ? weapon.repeatDelay : 0.1f);
        }

        private void StartAutoLoop(FireState state, float interval, string shortname)
        {
            interval = Mathf.Max(MinFireInterval, interval);

            // Uzi: start Every immediately (old UziUnfoldedAuto). Soft-skip handles early ticks.
            // M16: Once then Every — avoids stacking on the client burst opener.
            if (shortname == ShortUzi || IsUziWeapon(state.Weapon))
            {
                state.Timer = timer.Every(interval, () => AutoFireTick(state));
                return;
            }

            state.Timer = timer.Once(interval, () =>
            {
                AutoFireTick(state);
                if (state.Weapon == null || state.Timer == null)
                    return;

                if (state.Timer != null)
                {
                    state.Timer.Destroy();
                    state.Timer = null;
                }

                if (state.Weapon == null)
                    return;

                string sn = GetShortname(state.Weapon) ?? shortname;
                float every = sn == ShortM16
                    ? GetM16AutoFireInterval(state.Weapon)
                    : GetFireInterval(state.Weapon);
                state.Timer = timer.Every(Mathf.Max(MinFireInterval, every), () => AutoFireTick(state));
            });
        }

        private FireState GetState(BasePlayer player)
        {
            ulong userId = (ulong)player.userID;
            FireState state;
            if (!_states.TryGetValue(userId, out state))
            {
                state = new FireState();
                _states[userId] = state;
            }

            state.Player = player;
            return state;
        }

        private void AutoFireTick(FireState state)
        {
            BasePlayer player = state.Player;
            BaseProjectile weapon = state.Weapon;
            if (player == null || !player.IsConnected || weapon == null || player.GetHeldEntity() != weapon
                || !player.serverInput.IsDown(BUTTON.FIRE_PRIMARY))
            {
                StopAutoFire(state);
                return;
            }

            string shortname = GetShortname(weapon);
            if (!WantsServerAuto(player, weapon, shortname))
            {
                StopAutoFire(state);
                return;
            }

            bool isUzi = IsUziWeapon(weapon);
            if (isUzi && UziHardBlocked(player, weapon))
            {
                StopAutoFire(state);
                return;
            }

            if (shortname == ShortM16 && weapon.UsingBurstMode())
                ForceM16AutoClientState(weapon);

            int ammo = weapon.primaryMagazine.contents;
            bool adminInfinite = IsAdmToolAmmoActive(player);
            if (ammo <= 0 || (!adminInfinite && ammo > state.LastAmmo))
            {
                StopAutoFire(state);
                return;
            }

            // Soft skip: early timer tick / semi cooldown — keep loop alive (old Uzi never died on this).
            if (isUzi)
            {
                if (!UziIntervalReady(state, weapon))
                    return;
            }
            else if (!CanShootNowM16Auto(state, player, weapon))
            {
                // M16: interval not ready → skip; hard player/weapon blocks still stop.
                if (!CanShootNow(state, player, weapon)
                    && (player.IsDead() || player.IsSleeping() || player.IsWounded() || player.IsIncapacitated()
                        || player.InGesture || player.IsHeadUnderwater() || weapon.ServerIsReloading()))
                {
                    StopAutoFire(state);
                    return;
                }

                Item item = weapon.GetItem();
                if (item == null || item.isBroken)
                {
                    StopAutoFire(state);
                    return;
                }

                return;
            }

            float now = Time.time;
            bool aiming = player.modelState.aiming;
            RecoverSpread(state, weapon, now);
            if (!FireShot(player, weapon, GetWeaponAimCone(state, weapon, aiming)))
            {
                StopAutoFire(state);
                return;
            }

            RegisterShot(state, weapon, now);
            // Slightly softer than raw LR punch so stacked server ticks don't feel like a burst jump.
            if (ViewKick && (ViewKickPitchScale > 0f || ViewKickYawScale > 0f))
            {
                float pitchMul = shortname == ShortM16 ? 0.82f : (isUzi ? 1.25f : 1f);
                float yawMul = shortname == ShortM16 ? 0.9f : (isUzi ? 1.15f : 1f);
                SendViewKick(player, weapon, aiming, pitchMul, yawMul);
            }

            state.LastAmmo = weapon.primaryMagazine.contents;
        }

        private static void StopAutoFire(FireState state)
        {
            if (state == null)
                return;

            if (state.Timer != null)
            {
                state.Timer.Destroy();
                state.Timer = null;
            }

            state.Weapon = null;
        }

        private static bool CanShootNow(FireState state, BasePlayer player, BaseProjectile weapon)
        {
            if (player.IsDead() || player.IsSleeping() || player.IsWounded() || player.IsIncapacitated())
                return false;
            if (player.InGesture || player.IsHeadUnderwater())
                return false;
            if (weapon.ServerIsReloading() || !weapon.CanAttack())
                return false;

            Item item = weapon.GetItem();
            if (item == null || item.isBroken)
                return false;

            float sinceShot = Time.time - state.LastShotTime;
            float need = Mathf.Max(MinFireInterval, GetFireInterval(weapon) * 0.85f);
            return sinceShot >= need || sinceShot < 0.001f;
        }

        private bool CanShootNowM16Auto(FireState state, BasePlayer player, BaseProjectile weapon)
        {
            if (!CanShootNow(state, player, weapon))
                return false;

            // Override interval check with LR cadence (ignore burst internal scale).
            float sinceShot = Time.time - state.LastShotTime;
            float need = Mathf.Max(MinFireInterval, GetM16AutoFireInterval(weapon) * 0.9f);
            return sinceShot >= need || sinceShot < 0.001f;
        }

        private static float GetFireInterval(BaseProjectile weapon)
        {
            float baseInterval = FireIntervalOverride > 0f ? FireIntervalOverride : weapon.repeatDelay;
            // Uzi unfolded is not a burst gun — never apply internal burst scale to its ROF.
            if (!IsUziWeapon(weapon) && weapon.isBurstWeapon && weapon.internalBurstFireRateScale > 0.01f)
                baseInterval *= weapon.internalBurstFireRateScale;

            float scale = ProjectileWeaponMod.Mult(weapon, ProjectileWeaponMod.SelectRepeatDelay, ProjectileWeaponMod.SelectScalar);
            float offset = ProjectileWeaponMod.Sum(weapon, ProjectileWeaponMod.SelectRepeatDelay, ProjectileWeaponMod.SelectOffset);
            return Mathf.Max(MinFireInterval, baseInterval * scale + offset);
        }

        private static void RecoverSpread(FireState state, BaseProjectile weapon, float now)
        {
            float idle = now - state.LastShotTime;
            if (idle > weapon.resetDuration)
                state.ShotsFired = 0;

            float recoverTime = idle - weapon.aimconePenaltyRecoverDelay;
            if (recoverTime > 0f && state.AimconePenalty > 0f)
            {
                float rate = weapon.aimConePenaltyMax / Mathf.Max(0.01f, weapon.aimconePenaltyRecoverTime);
                state.AimconePenalty = Mathf.Max(0f, state.AimconePenalty - rate * recoverTime);
            }
        }

        private static void RegisterShot(FireState state, BaseProjectile weapon, float now)
        {
            state.ShotsFired++;
            state.AimconePenalty = Mathf.Min(state.AimconePenalty + weapon.aimconePenaltyPerShot, weapon.aimConePenaltyMax);
            state.LastShotTime = now;
        }

        private static float GetWeaponAimCone(FireState state, BaseProjectile weapon, bool aiming)
        {
            float sightScale = ProjectileWeaponMod.Mult(weapon, ProjectileWeaponMod.SelectSightAimCone, ProjectileWeaponMod.SelectScalar);
            float sightOffset = ProjectileWeaponMod.Sum(weapon, ProjectileWeaponMod.SelectSightAimCone, ProjectileWeaponMod.SelectOffset);
            float hipScale = ProjectileWeaponMod.Mult(weapon, ProjectileWeaponMod.SelectHipAimCone, ProjectileWeaponMod.SelectScalar);
            float hipOffset = ProjectileWeaponMod.Sum(weapon, ProjectileWeaponMod.SelectHipAimCone, ProjectileWeaponMod.SelectOffset);

            float cone = weapon.aimCone;
            float penalty = state.AimconePenalty;

            RecoilProperties recoil = weapon.recoilProperties;
            int capacity = weapon.primaryMagazine.capacity;
            bool useCurve = recoil != null && recoil.overrideAimconeWithCurve && capacity > 0;
            if (useCurve)
            {
                cone += recoil.aimconeCurve.Evaluate((float)state.ShotsFired / capacity % 1f) * recoil.aimconeCurveScale;
                penalty = 0f;
            }

            cone = (cone + penalty) * sightScale + sightOffset;
            if (!aiming)
                cone += weapon.hipAimCone * hipScale + hipOffset;
            if (useCurve)
                cone *= recoil.aimconeProbabilityCurve.Evaluate(UnityEngine.Random.value);

            return Mathf.Max(0f, cone);
        }

        private static void SendViewKick(BasePlayer player, BaseProjectile weapon, bool aiming, float pitchMul = 1f, float yawMul = 1f)
        {
            if (weapon == null)
                return;

            float scale = 1f;
            float pitch = 0.8f;
            float yaw = UnityEngine.Random.Range(-0.3f, 0.3f);
            float duration = 0.06f;

            RecoilProperties recoil = weapon.recoilProperties;
            if (recoil != null)
            {
                float recoilPitch = Mathf.Abs(UnityEngine.Random.Range(recoil.recoilPitchMin, recoil.recoilPitchMax));
                float recoilYaw = UnityEngine.Random.Range(recoil.recoilYawMin, recoil.recoilYawMax);
                if (recoilPitch > 0.01f || Mathf.Abs(recoilYaw) > 0.01f)
                {
                    pitch = recoilPitch;
                    yaw = recoilYaw;
                    duration = UnityEngine.Random.Range(recoil.timeToTakeMin, recoil.timeToTakeMax);
                }

                if (aiming)
                    scale *= recoil.ADSScale;
            }

            scale *= ProjectileWeaponMod.Mult(weapon, ProjectileWeaponMod.SelectRecoil, ProjectileWeaponMod.SelectScalar);
            Vector3 punch = new Vector3(
                -Mathf.Max(0.35f, pitch) * scale * ViewKickPitchScale * pitchMul,
                yaw * scale * ViewKickYawScale * yawMul,
                0f);
            float take = Mathf.Clamp(duration, 0.04f, 0.12f);

            // Prefer explicit owner target — SendPunch uses GetOwnerPlayer() which can be null mid-tick.
            if (player != null && player.IsConnected)
                weapon.ClientRPC(RpcTarget.Player("CL_Punch", player), punch, take);
            else
                weapon.SendPunch(punch, take);
        }

        private bool IsAdmToolAmmoActive(BasePlayer player)
        {
            if (player == null)
                return false;
            if (AdmTool == null || !AdmTool.IsLoaded)
                return false;
            try
            {
                object r = AdmTool.Call("IsAdmToolActive", (ulong)player.userID);
                return r is bool b && b;
            }
            catch
            {
                return false;
            }
        }

        private void TryRefillAdminAmmo(BasePlayer player, BaseProjectile weapon)
        {
            if (!IsAdmToolAmmoActive(player) || weapon == null || weapon.primaryMagazine == null)
                return;

            var mag = weapon.primaryMagazine;
            var ammoDef = mag.ammoType;
            mag.contents = mag.capacity;
            weapon.SendNetworkUpdateImmediate();

            if (ammoDef == null)
                return;

            int have = player.inventory.GetAmount(ammoDef.itemid);
            int want = System.Math.Max(mag.capacity * 20, 20);
            if (have >= want)
                return;

            Item item = ItemManager.Create(ammoDef, want - have);
            if (item != null)
                player.GiveItem(item);
        }

        private bool FireShot(BasePlayer player, BaseProjectile weapon, float weaponAimCone)
        {
            if (_simulator == null)
                return false;

            ItemDefinition ammoDefinition = weapon.primaryMagazine.ammoType;
            ItemModProjectile ammo = ammoDefinition != null ? ammoDefinition.GetComponent<ItemModProjectile>() : null;
            if (ammo == null)
                return false;

            GameObjectRef projectileRef = ammo.GetOverrideProjectile(weapon);
            GameObject projectileObject = projectileRef != null ? projectileRef.Get() : null;
            Projectile projectile = projectileObject != null ? projectileObject.GetComponent<Projectile>() : null;
            if (projectile == null)
                return false;

            RecoilProperties recoil = weapon.recoilProperties;
            float ammoSpreadScale = recoil == null ? 1f : (ammo.numProjectiles > 1 ? recoil.ammoAimconeScaleMultiProjectile : recoil.ammoAimconeScaleSingleProjectile);
            float aimCone = ammo.projectileSpread * ammoSpreadScale + weaponAimCone;
            float velocityScale = weapon.GetProjectileVelocityScale() * ProjectileWeaponMod.Mult(weapon, ProjectileWeaponMod.SelectVelocity, ProjectileWeaponMod.SelectScalar);

            Vector3 origin = player.eyes.position;
            Vector3 forward = player.eyes.BodyForward();
            Vector3 gravity = UnityEngine.Physics.gravity * projectile.gravityModifier;
            float thickness = weapon.GetOverrideProjectileThickness(projectile);
            Projectile.Modifier modifier = weapon.GetProjectileModifier();
            AttackEntity weaponPrefab = GetWeaponPrefab(weapon);

            weapon.ModifyAmmoCount(-1);
            TryRefillAdminAmmo(player, weapon);
            // M16 Auto: use LR single-shot FX — M16 attackFX is a 3-round burst clip.
            weapon.SignalBroadcast(BaseEntity.Signal.Attack, string.Empty, null, GetAttackEffect(weapon), weapon.maxAttackEffectDistance);

            for (int i = 0; i < ammo.numProjectiles; i++)
            {
                Vector3 direction = AimConeUtil.GetModifiedAimConeDirection(aimCone, forward);
                Vector3 velocity = direction * (ammo.GetRandomVelocity() * velocityScale) + weapon.GetInheritedVelocity(player, direction);

                SendProjectileEffect(weapon, projectileRef.resourcePath, origin, velocity);

                _simulator.Add(new SimulatedBullet
                {
                    Shooter = player,
                    Weapon = weapon,
                    WeaponPrefab = weaponPrefab,
                    Projectile = projectile,
                    Ammo = ammo,
                    Modifier = modifier,
                    StartPosition = origin,
                    Position = origin,
                    Velocity = velocity,
                    Gravity = gravity,
                    Drag = projectile.drag,
                    Thickness = thickness,
                    FiredFrame = Time.frameCount
                });
            }

            weapon.UpdateItemCondition();
            weapon.SendNetworkUpdate();
            player.MarkHostileFor();
            player.MakeNoise(player.transform.position, BaseCombatEntity.ActionVolume.Loud);

            global::Rust.Ai.Gen2.NpcNoiseManager noise = SingletonComponent<global::Rust.Ai.Gen2.NpcNoiseManager>.Instance;
            if (noise != null)
                noise.OnWeaponShot(player, weapon);

            return true;
        }

        private bool ProcessHit(SimulatedBullet bullet, Ray ray, RaycastHit hit)
        {
            BaseEntity entity = hit.GetEntity();
            if (entity != null && (entity == bullet.Weapon || entity == bullet.Shooter))
                return false;

            ColliderInfo colliderInfo = hit.collider != null ? hit.collider.GetComponent<ColliderInfo>() : null;
            if (colliderInfo != null && !colliderInfo.HasFlag(ColliderInfo.Flags.Shootable))
                return false;

            BasePlayer victim = entity as BasePlayer;
            Shield activeShield;
            if (victim != null && victim.TryGetActiveShield(out activeShield) && activeShield.RaycastAgainstColliders(ray, BaseProjectile.maxDistance)
                && (activeShield.transform.position - ray.origin).sqrMagnitude < (victim.CenterPoint() - ray.origin).sqrMagnitude)
            {
                return false;
            }

            bool stops = entity == null || entity.ShouldBlockProjectiles();

            HitInfo info = new HitInfo();
            info.Initiator = bullet.Shooter;
            info.Weapon = bullet.Weapon;
            info.WeaponPrefab = bullet.WeaponPrefab;
            info.ProjectilePrefab = bullet.Projectile;
            info.ProjectileDistance = bullet.Distance + hit.distance;
            info.ProjectileVelocity = bullet.Velocity;
            info.ProjectileTravelTime = bullet.TravelTime + hit.distance / Mathf.Max(0.01f, bullet.Velocity.magnitude);
            info.ProjectileIntegrity = 1f;
            info.IsPredicting = false;
            info.DoHitEffects = bullet.Projectile.doHitEffects;
            info.DidHit = true;
            info.PointStart = bullet.StartPosition;
            info.PointEnd = hit.point;
            info.HitPositionWorld = hit.point;
            info.HitNormalWorld = hit.normal;
            info.HitEntity = entity;
            info.UseProtection = true;

            BaseCombatEntity areaTarget = victim != null ? victim : (BaseCombatEntity)(entity as global::Rust.Ai.Gen2.ScientistNPC2);
            if (EstimateHitArea && areaTarget != null)
            {
                uint boneId = GetBoneId(areaTarget, EstimateArea(areaTarget, hit.point));
                if (boneId != 0u)
                    info.HitBone = boneId;
            }

            bullet.Projectile.CalculateDamage(info, bullet.Modifier, 1f);
            info.damageTypes.ScaleAll(DamageMultiplier);

            if (stops)
                bullet.Ammo.ServerProjectileHit(info);

            if (entity != null)
            {
                entity.OnAttacked(info);
                bullet.Ammo.ServerProjectileHitEntity(info);

                Shield hitShield = entity as Shield;
                if (entity is BasePlayer || entity is BaseNpc || hitShield != null)
                {
                    info.HitPositionLocal = entity.transform.InverseTransformPoint(info.HitPositionWorld);
                    info.HitNormalLocal = entity.transform.InverseTransformDirection(info.HitNormalWorld);
                    info.HitMaterial = StringPool.Get(hitShield != null ? hitShield.GetHitMaterialString() : "Flesh");
                    Effect.server.ImpactEffect(info);
                }
            }

            global::Rust.Ai.Gen2.NpcNoiseManager noise = SingletonComponent<global::Rust.Ai.Gen2.NpcNoiseManager>.Instance;
            if (noise != null && bullet.Shooter != null)
                noise.OnProjectileHit(bullet.Shooter, info);

            return stops;
        }

        private static AttackEntity GetWeaponPrefab(BaseEntity weapon)
        {
            GameObject prefab = GameManager.server.FindPrefab(StringPool.Get(weapon.prefabID));
            return prefab != null ? prefab.GetComponent<AttackEntity>() : null;
        }

        private string GetAttackEffect(BaseProjectile weapon)
        {
            bool m16Auto = weapon != null
                && _config.M16A2FireModes
                && GetShortname(weapon) == ShortM16
                && GetOrInitMode(weapon, FireModeKind.Burst) == FireModeKind.Auto;

            string path = weapon.attackFX != null ? weapon.attackFX.resourcePath : string.Empty;
            if (m16Auto && !string.IsNullOrEmpty(_lrAttackFx))
                path = _lrAttackFx;

            ItemDefinition ammoType = weapon.primaryMagazine.ammoType;
            ItemModProjectile ammo = ammoType != null ? ammoType.GetComponent<ItemModProjectile>() : null;
            if (ammo != null && ammo.attackEffectOverride != null && ammo.attackEffectOverride.isValid)
                path = ammo.attackEffectOverride.resourcePath;

            if (weapon.children == null)
                return path;

            foreach (BaseEntity child in weapon.children)
            {
                ProjectileWeaponMod mod = child as ProjectileWeaponMod;
                if (mod == null)
                    continue;

                if (mod.isSilencer)
                {
                    if (m16Auto && !string.IsNullOrEmpty(_lrSilencedAttackFx))
                    {
                        path = _lrSilencedAttackFx;
                        break;
                    }

                    path = mod.defaultSilencerEffect.resourcePath;
                    if (weapon.silencedAttack != null && weapon.silencedAttack.isValid)
                    {
                        path = weapon.silencedAttack.resourcePath;
                        GameObject silencedPrefab = weapon.silencedAttack.Get();
                        EffectSilencerSelect select;
                        GameObjectRef result;
                        if (silencedPrefab != null && silencedPrefab.TryGetComponent(out select) && select.GetEffectForSilencerType(mod.silencerType, out result))
                            path = result.resourcePath;
                    }

                    break;
                }

                if (mod.isMuzzleBrake)
                {
                    if (weapon.muzzleBrakeAttack != null && weapon.muzzleBrakeAttack.isValid)
                        path = weapon.muzzleBrakeAttack.resourcePath;
                    break;
                }
            }

            return path;
        }

        private static void SendProjectileEffect(BaseEntity weapon, string prefab, Vector3 position, Vector3 velocity)
        {
            Effect effect = ReusableEffect;
            effect.InitWithSourceEntity(Effect.Type.Projectile, weapon, position, velocity, null);
            effect.scale = 2f;
            effect.pooledString = prefab;
            effect.number = UnityEngine.Random.Range(1, 100);
            effect.targets = null;
            effect.distanceOverride = 0f;
            EffectNetwork.Send(effect);
        }

        private static HitArea EstimateArea(BaseCombatEntity victim, Vector3 hitPoint)
        {
            BasePlayer player = victim as BasePlayer;
            if (player != null)
            {
                float feet = player.transform.position.y;
                float eyeHeight = player.eyes.position.y - feet;
                if (eyeHeight < 0.5f)
                    return HitArea.Chest;

                float t = (hitPoint.y - feet) / eyeHeight;
                if (t >= 0.92f) return HitArea.Head;
                if (t >= 0.70f) return HitArea.Chest;
                if (t >= 0.58f) return HitArea.Stomach;
                return HitArea.Leg;
            }

            Bounds bounds = victim.bounds;
            float bottom = victim.transform.position.y + bounds.min.y;
            float height = bounds.size.y;
            if (height < 1.2f || height > 2.5f)
            {
                bottom = victim.transform.position.y;
                height = 1.8f;
            }

            float s = (hitPoint.y - bottom) / height;
            if (s >= 0.83f) return HitArea.Head;
            if (s >= 0.58f) return HitArea.Chest;
            if (s >= 0.50f) return HitArea.Stomach;
            return HitArea.Leg;
        }

        private uint GetBoneId(BaseCombatEntity victim, HitArea area)
        {
            SkeletonProperties skeleton = victim.skeletonProperties;
            if (skeleton == null || skeleton.bones == null)
                return 0u;

            Dictionary<HitArea, uint> boneIds;
            int key = skeleton.GetInstanceID();
            if (!_boneIdsBySkeleton.TryGetValue(key, out boneIds))
            {
                boneIds = new Dictionary<HitArea, uint>();
                foreach (SkeletonProperties.BoneProperty bone in skeleton.bones)
                {
                    if (bone == null || bone.bone == null || boneIds.ContainsKey(bone.area))
                        continue;
                    boneIds[bone.area] = StringPool.Get(bone.bone.name);
                }

                _boneIdsBySkeleton[key] = boneIds;
            }

            uint boneId;
            return boneIds.TryGetValue(area, out boneId) ? boneId : 0u;
        }

        private class SimulatedBullet
        {
            public BasePlayer Shooter;
            public BaseProjectile Weapon;
            public AttackEntity WeaponPrefab;
            public Projectile Projectile;
            public ItemModProjectile Ammo;
            public Projectile.Modifier Modifier;
            public Vector3 StartPosition;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 Gravity;
            public float Drag;
            public float Thickness;
            public float Distance;
            public float TravelTime;
            public float PendingTime;
            public int FiredFrame;
        }

        private class ProjectileSimulator : MonoBehaviour
        {
            private readonly List<SimulatedBullet> _bullets = new List<SimulatedBullet>();
            private readonly List<RaycastHit> _hits = new List<RaycastHit>();

            private void Awake()
            {
                enabled = false;
            }

            public void Add(SimulatedBullet bullet)
            {
                _bullets.Add(bullet);
                enabled = true;
            }

            private void Update()
            {
                if (_plugin == null)
                {
                    _bullets.Clear();
                    enabled = false;
                    return;
                }

                float deltaTime = Time.deltaTime;
                int frame = Time.frameCount;
                for (int i = _bullets.Count - 1; i >= 0; i--)
                {
                    SimulatedBullet bullet = _bullets[i];
                    if (bullet.FiredFrame == frame)
                        continue;

                    bullet.PendingTime += deltaTime;
                    bool alive = true;
                    while (alive && bullet.PendingTime >= SimulationStep)
                    {
                        bullet.PendingTime -= SimulationStep;
                        alive = Step(bullet);
                    }

                    if (!alive)
                        _bullets.RemoveAt(i);
                }

                if (_bullets.Count == 0)
                    enabled = false;
            }

            private bool Step(SimulatedBullet bullet)
            {
                if (bullet.TravelTime >= MaxTravelTime)
                    return false;

                Vector3 move = bullet.Velocity * SimulationStep;
                float length = move.magnitude;
                if (length > 0.0001f)
                {
                    Ray ray = new Ray(bullet.Position, move / length);
                    _hits.Clear();
                    GamePhysics.TraceAll(ray, bullet.Thickness, _hits, length, ProjectileMask, QueryTriggerInteraction.Ignore, bullet.Shooter);
                    if (_hits.Count > 1)
                        _hits.Sort(CompareHitDistance);

                    for (int i = 0; i < _hits.Count; i++)
                    {
                        if (_plugin.ProcessHit(bullet, ray, _hits[i]))
                            return false;
                    }
                }

                bullet.Position += move;
                bullet.Distance += length;
                bullet.TravelTime += SimulationStep;
                bullet.Velocity += bullet.Gravity * SimulationStep;
                bullet.Velocity -= bullet.Velocity * (bullet.Drag * SimulationStep);
                return true;
            }

            private static int CompareHitDistance(RaycastHit a, RaycastHit b)
            {
                return a.distance.CompareTo(b.distance);
            }
        }
    }
}

