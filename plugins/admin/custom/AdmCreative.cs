using System;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Adm Creative", "Hazyava", "1.3.0")]
    [Description("Creative mode, free craft/build while AdmTool /at ON")]
    public class AdmCreative : RustPlugin
    {
        [PluginReference] private Plugin AdmTool;

        private Configuration _config;

        // admins who switched free craft/build off in the panel (session stays on)
        private readonly System.Collections.Generic.HashSet<ulong> _freeOff = new System.Collections.Generic.HashSet<ulong>();

        private class Configuration
        {
            public bool FreeBuild = true;
            public bool FreeCraft = true;
            public bool InstantCraft = true;
            public bool AdminAlwaysUnlockAll = true;
            // Rust CreativeMode: free build/repair client-side. Side effect: hotbar items may look dim / hard to hold — known Facepunch behaviour.
            public bool CreativeModeFlag = true;
            public bool AdminAlwaysFreeCraft = true;
            public bool AdminBuildMaterialPack = false;
            public int AdminWood = 100000;
            public int AdminStones = 100000;
            public int AdminMetalFrags = 100000;
            public int AdminHqMetal = 10000;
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

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private void OnServerInitialized()
        {
            EnsureCreativeConVars();
            Puts("AdmCreative: free craft/build when AdmTool /at ON");
            // After reload, re-apply CreativeMode for admins who already have /at on.
            NextTick(() =>
            {
                foreach (BasePlayer player in BasePlayer.activePlayerList)
                {
                    if (player == null || player.IsDestroyed) continue;
                    if (IsSessionActive(player) && IsServerAdmin(player) && !_freeOff.Contains((ulong)player.userID))
                        ApplyFor(player);
                }
            });
        }

        /// <summary>API via Plugin.Call from AdmTool.</summary>
        private void ApplyFor(BasePlayer player)
        {
            if (player == null || player.IsDestroyed || !IsServerAdmin(player) || !IsSessionActive(player))
                return;

            _freeOff.Remove((ulong)player.userID);

            if (_config.AdminAlwaysUnlockAll)
                UnlockAllBlueprints(player);

            SetCreativeMode(player, _config.CreativeModeFlag);

            if (!_config.CreativeModeFlag && _config.AdminBuildMaterialPack)
                TopUpAdminBuildMaterials(player);
        }

        /// <summary>API via Plugin.Call from CraftMenu / AdmPanel. Session + free craft, or admin always-free.</summary>
        private bool IsFreeCraft(ulong userId)
        {
            BasePlayer player = BasePlayer.FindByID(userId);
            return ShouldFreeCraft(player);
        }

        /// <summary>API via Plugin.Call from CraftMenu / AdmPanel.</summary>
        private bool IsFreeBuild(ulong userId)
        {
            BasePlayer player = BasePlayer.FindByID(userId);
            return ShouldFreeBuild(player);
        }

        /// <summary>API via Plugin.Call from AdmTool.</summary>
        private void ClearFor(BasePlayer player)
        {
            if (player == null || !IsServerAdmin(player))
                return;

            _freeOff.Add((ulong)player.userID);
            SetCreativeMode(player, false);
        }

        private bool IsSessionActive(BasePlayer player)
        {
            if (player == null || AdmTool == null || !AdmTool.IsLoaded)
                return false;

            object r = AdmTool.Call("IsAdmToolActive", (ulong)player.userID);
            return r is bool b && b;
        }

        private bool IsServerAdmin(BasePlayer player)
        {
            if (player == null || player.IsNpc)
                return false;

            if (player.Connection != null && player.Connection.authLevel >= 1)
                return true;

            try
            {
                ServerUsers.User user = ServerUsers.Get(player.userID);
                if (user != null
                    && (user.group == ServerUsers.UserGroup.Owner
                        || user.group == ServerUsers.UserGroup.Moderator))
                    return true;
            }
            catch
            {
                /* ignore */
            }

            return false;
        }

                private void TopUpAdminBuildMaterials(BasePlayer player)
        {
            if (player?.inventory == null)
                return;

            EnsureStack(player, "wood", _config.AdminWood);
            EnsureStack(player, "stones", _config.AdminStones);
            EnsureStack(player, "metal.fragments", _config.AdminMetalFrags);
            EnsureStack(player, "metal.refined", _config.AdminHqMetal);
        }

        private static void EnsureStack(BasePlayer player, string shortname, int want)
        {
            if (player == null || want < 1 || string.IsNullOrEmpty(shortname))
                return;

            ItemDefinition def = ItemManager.FindItemDefinition(shortname);
            if (def == null)
                return;

            int have = player.inventory.GetAmount(def.itemid);
            int need = want - have;
            if (need <= 0)
                return;

            Item item = ItemManager.Create(def, need, 0UL);
            if (item == null)
                return;

            if (!player.inventory.GiveItem(item))
            {
                item.Remove();
                return;
            }

            player.Command("note.inv", def.itemid, need);
        }

        private void EnsureCreativeConVars()
        {
            try
            {
                ConVar.Creative.allUsers = false;
                ConVar.Creative.freeBuild = true;
                ConVar.Creative.freeRepair = true;
                ConVar.Creative.freePlacement = true;
            }
            catch (Exception e)
            {
                PrintWarning("Creative ConVars: " + e.Message);
            }
        }

        private void SetCreativeMode(BasePlayer player, bool on)
        {
            if (player == null)
                return;

            bool already = player.IsInCreativeMode;
            bool flagged = player.HasPlayerFlag(BasePlayer.PlayerFlags.CreativeMode);
            if (!on && !already && !flagged)
                return; // nothing to clean up

            try
            {
                if (on)
                    player.SetPlayerFlag(BasePlayer.PlayerFlags.IsAdmin, true);
                player.SetPlayerFlag(BasePlayer.PlayerFlags.CreativeMode, on);
                player.SendNetworkUpdateImmediate();
            }
            catch (Exception e)
            {
                PrintWarning("SetCreativeMode flag: " + e.Message);
            }

            if (already != on)
            {
                try
                {
                    ConsoleSystem.Run(ConsoleSystem.Option.Server, "creative.togglecreativemodeuser", player.UserIDString, on ? "true" : "false");
                }
                catch (Exception e)
                {
                    PrintWarning("SetCreativeMode convar: " + e.Message);
                }
            }

            Puts("CreativeMode " + (on ? "ON" : "OFF") + " for " + player.displayName
                 + " IsInCreativeMode=" + player.IsInCreativeMode);
        }

        private static void UnlockAllBlueprints(BasePlayer player)
        {
            if (player?.blueprints == null)
                return;

            player.blueprints.UnlockAll();
            player.SendNetworkUpdateImmediate();
        }

        private bool ShouldFreeCraft(BasePlayer player)
        {
            if (player == null || !IsSessionActive(player) || _freeOff.Contains((ulong)player.userID))
                return false;
            if (_config.AdminAlwaysFreeCraft && IsServerAdmin(player))
                return true;
            return _config.FreeCraft;
        }

        private bool ShouldFreeBuild(BasePlayer player)
        {
            if (!_config.FreeBuild || player == null || !IsSessionActive(player) || _freeOff.Contains((ulong)player.userID))
                return false;
            return IsServerAdmin(player);
        }

        private object CanAffordToPlace(BasePlayer player, Planner planner, Construction construction)
        {
            if (!ShouldFreeBuild(player))
                return null;
            return true;
        }

        private object OnPayForPlacement(BasePlayer player, Planner planner, Construction construction)
        {
            if (!ShouldFreeBuild(player))
                return null;
            return true;
        }

        private object CanAffordUpgrade(BasePlayer player, BuildingBlock block, BuildingGrade.Enum grade, ulong skin)
        {
            if (!ShouldFreeBuild(player))
                return null;
            return true;
        }

        private object OnPayForUpgrade(BasePlayer player, BuildingBlock block, ConstructionGrade gradeTarget)
        {
            if (!ShouldFreeBuild(player))
                return null;

            if (_config.AdminBuildMaterialPack)
            {
                NextFrame(() =>
                {
                    if (player != null && !player.IsDestroyed)
                        TopUpAdminBuildMaterials(player);
                });
            }
            return true;
        }

        private void OnActiveItemChanged(BasePlayer player, Item oldItem, Item newItem)
        {
            if (!_config.AdminBuildMaterialPack || !ShouldFreeBuild(player) || newItem?.info == null)
                return;

            string sn = newItem.info.shortname;
            if (sn == "hammer" || sn == "building.planner" || sn == "toolgun")
                TopUpAdminBuildMaterials(player);
        }

        // ItemCrafter.CanCraft is owned by CraftMenu (vanilla Q is blocked there). Free craft for admins
        // goes through CraftMenu.IsFreeCraft / FreeCraftOn, not this hook — returning true here fights CraftMenu's false.

        private object CanCraft(PlayerBlueprints playerBlueprints, ItemDefinition itemDefinition, int skinItemId)
        {
            if (playerBlueprints == null)
                return null;

            BasePlayer player = playerBlueprints.GetComponent<BasePlayer>()
                               ?? playerBlueprints.baseEntity as BasePlayer;
            if (!IsServerAdmin(player) || !IsSessionActive(player))
                return null;

            if (!_config.AdminAlwaysUnlockAll && !ShouldFreeCraft(player))
                return null;

            return true;
        }

        private object OnIngredientsCollect(ItemCrafter itemCrafter, ItemBlueprint blueprint, ItemCraftTask task, int amount, BasePlayer player)
        {
            if (!ShouldFreeCraft(player))
                return null;
            return true;
        }

        private object OnItemCraft(ItemCraftTask task, BasePlayer player, Item fromTempBlueprint)
        {
            if (!_config.InstantCraft || !ShouldFreeCraft(player) || task?.blueprint?.targetItem == null)
                return null;

            ItemBlueprint bp = task.blueprint;
            int perCraft = bp.amountToCreate > 0 ? bp.amountToCreate : 1;
            int amount = Mathf.Max(1, task.amount) * perCraft;
            ulong skin = 0UL;
            try { skin = (ulong)task.skinID; } catch { /* ignore */ }

            Item crafted = ItemManager.Create(bp.targetItem, amount, skin);
            if (crafted != null)
            {
                if (task.instanceData != null)
                    crafted.instanceData = task.instanceData;
                player.GiveItem(crafted);
            }

            NextFrame(() =>
            {
                if (player == null || player.IsDestroyed || player.inventory?.crafting == null || task == null)
                    return;
                try
                {
                    player.inventory.crafting.CancelTask(task.taskUID);
                }
                catch
                {
                    /* ignore */
                }
            });

            return false;
        }
    }
}
