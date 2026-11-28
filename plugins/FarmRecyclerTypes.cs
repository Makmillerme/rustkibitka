using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Farm Recycler Types", "FarmKibitka", "1.2.8")]
    [Description("Safe→Yellow; light→Green; heavy→Red; spawn missing monument recyclers.")]
    public class FarmRecyclerTypes : RustPlugin
    {
        private const string RecyclerPrefab = "assets/bundled/prefabs/static/recycler_static.prefab";

        private Configuration _config;
        private Type _recyclerTypeEnum;
        private FieldInfo _recyclerTypeField;
        private PropertyInfo _syncVarProp;
        private FieldInfo _lastEffField;
        private bool _redUnlocked;

        private class Configuration
        {
            public bool Enabled = true;
            public bool UnlockRedWithoutGrid = true;
            public bool SpawnMissingRecyclers = true;
            public float MaxMonumentDistance = 120f;
            public float ExistingRecyclerScanRadius = 90f;
            public List<string> HeavyMonumentFragments = new List<string>
            {
                "airfield",
                "launch_site",
                "nuclear_missile_silo",
                "missile_silo",
                "oilrig",
                "offshore",
                "underwater_lab",
                "military_tunnel",
                "powerplant",
                "excavator",
                "arctic_research_base",
                "harbor_1",
                "harbor_2"
            };
            public List<string> SafeMonumentFragments = new List<string>
            {
                "compound",
                "bandit_town"
            };
            public List<string> SkipMonumentFragments = new List<string>
            {
                "power_sub",
                "power substations",
                "swamp",
                "ice_lake",
                "cave",
                "cliff",
                "lake",
                "oasis",
                "water_well",
                "entrance_bunker",
                "fishing_village",
                "stables_",
                "apartments",
                "jungle_ruins",
                "jungle_ziggurat",
                "supermarket", // already has vanilla
                "gas_station",
                "sphere_tank",
                "lighthouse",
                "mining_quarry",
                "underwater_lab",
                "nuclear_missile_silo",
                "missile_silo",
                "desert_military"
            };
            /// <summary>Only spawn at monuments matching one of these path fragments (real RTs).</summary>
            public List<string> SpawnOnlyMonumentFragments = new List<string>
            {
                "launch_site",
                "airfield",
                "oilrig",
                "offshore",
                "military_tunnel",
                "powerplant",
                "excavator",
                "arctic_research",
                "harbor_",
                "trainyard",
                "water_treatment",
                "radtown",
                "junkyard",
                "satellite",
                "warehouse",
                "ferry_terminal"
            };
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

            if (_config.HeavyMonumentFragments == null)
                _config.HeavyMonumentFragments = new List<string>();
            foreach (string frag in new Configuration().HeavyMonumentFragments)
            {
                if (!ContainsFrag(_config.HeavyMonumentFragments, frag))
                    _config.HeavyMonumentFragments.Add(frag);
            }
            if (_config.SkipMonumentFragments == null)
                _config.SkipMonumentFragments = new List<string>();
            foreach (string frag in new Configuration().SkipMonumentFragments)
            {
                if (!ContainsFrag(_config.SkipMonumentFragments, frag))
                    _config.SkipMonumentFragments.Add(frag);
            }
            if (_config.SpawnOnlyMonumentFragments == null || _config.SpawnOnlyMonumentFragments.Count == 0)
                _config.SpawnOnlyMonumentFragments = new Configuration().SpawnOnlyMonumentFragments;

            // Drop junk sites that should never get farm recyclers.
            string[] banSpawn = {
                "sphere_tank", "lighthouse", "mining_quarry", "underwater_lab",
                "nuclear_missile_silo", "missile_silo", "desert_military"
            };
            for (int bi = 0; bi < banSpawn.Length; bi++)
            {
                string ban = banSpawn[bi];
                _config.SpawnOnlyMonumentFragments.RemoveAll(f =>
                    !string.IsNullOrEmpty(f) && f.IndexOf(ban, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!ContainsFrag(_config.SkipMonumentFragments, ban))
                    _config.SkipMonumentFragments.Add(ban);
            }

            DedupeList(_config.HeavyMonumentFragments);
            DedupeList(_config.SafeMonumentFragments);
            DedupeList(_config.SkipMonumentFragments);
            DedupeList(_config.SpawnOnlyMonumentFragments);

            if (_config.MaxMonumentDistance < 20f)
                _config.MaxMonumentDistance = 120f;
            if (_config.ExistingRecyclerScanRadius < 20f)
                _config.ExistingRecyclerScanRadius = 90f;
            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config, true);

        private static bool ContainsFrag(List<string> list, string frag)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], frag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void DedupeList(List<string> list)
        {
            if (list == null || list.Count < 2)
                return;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                string v = list[i];
                if (string.IsNullOrEmpty(v) || !seen.Add(v))
                    list.RemoveAt(i);
            }
        }

        private void Init()
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type cfg = typeof(Recycler).Assembly.GetType("RecyclerConfig");
            _recyclerTypeEnum = cfg?.GetNestedType("RecyclerType", flags);
            _recyclerTypeField = typeof(Recycler).GetField("recyclerType", flags);
            _syncVarProp = typeof(Recycler).GetProperty("RecyclerTypeSyncVar", flags);
            _lastEffField = typeof(Recycler).GetField("lastFetchedEfficiency", flags);
        }

        private void OnServerInitialized()
        {
            if (!_config.Enabled)
                return;

            if (_config.UnlockRedWithoutGrid)
                TryUnlockRedGrid();

            timer.Once(3f, () =>
            {
                if (_config.SpawnMissingRecyclers)
                    SpawnMissing("init");
                ApplyAll("init");
            });
        }

        private void OnEntitySpawned(Recycler recycler)
        {
            if (!_config.Enabled || recycler == null)
                return;
            NextTick(() => ApplyOne(recycler));
        }

        [ConsoleCommand("farm.recyclertypes")]
        private void CmdApply(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Player() != null && !arg.Player().IsAdmin)
                return;
            if (_config.SpawnMissingRecyclers)
                SpawnMissing("cmd");
            ApplyAll("cmd");
        }

        [ConsoleCommand("farm.recyclerspawn")]
        private void CmdSpawn(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Player() != null && !arg.Player().IsAdmin)
                return;
            SpawnMissing("cmd-spawn");
            ApplyAll("cmd-spawn");
        }

        private void SpawnMissing(string reason)
        {
            List<MonumentInfo> monuments = TerrainMeta.Path?.Monuments;
            if (monuments == null || monuments.Count == 0)
            {
                PrintWarning("No monuments — cannot spawn recyclers.");
                return;
            }

            int spawned = 0, skippedHas = 0, skippedSafe = 0, failed = 0;
            for (int i = 0; i < monuments.Count; i++)
            {
                MonumentInfo mon = monuments[i];
                if (mon == null)
                    continue;

                string key = GetMonumentKey(mon);
                if (IsSkippedMonument(key))
                    continue;
                if (IsSafeMonument(key))
                {
                    skippedSafe++;
                    continue;
                }
                if (!IsSpawnAllowedMonument(key))
                    continue;

                if (MonumentHasRecycler(mon))
                {
                    skippedHas++;
                    continue;
                }

                if (TrySpawnRecyclerAtMonument(mon, key))
                    spawned++;
                else
                    failed++;
            }

            Puts("FarmRecyclerTypes spawn (" + reason + "): spawned=" + spawned
                + " alreadyHad=" + skippedHas + " safeSkipped=" + skippedSafe + " failed=" + failed);
        }

        private bool TrySpawnRecyclerAtMonument(MonumentInfo mon, string key)
        {
            Vector3 pos;
            Quaternion rot;
            if (!TryFindSpawnPose(mon, out pos, out rot))
            {
                PrintWarning("No spawn pose for " + key);
                return false;
            }

            BaseEntity ent = GameManager.server.CreateEntity(RecyclerPrefab, pos, rot);
            if (ent == null)
            {
                PrintWarning("CreateEntity failed for recycler at " + key);
                return false;
            }

            ent.enableSaving = true;
            ent.Spawn();

            Recycler recycler = ent as Recycler;
            if (recycler == null)
            {
                ent.Kill();
                return false;
            }

            ApplyOne(recycler);
            Puts("Spawned recycler at " + ShortMonName(key) + " pos=" + pos + " type=" + recycler.GetRecyclerType());
            return true;
        }

        private bool TryFindSpawnPose(MonumentInfo mon, out Vector3 pos, out Quaternion rot)
        {
            pos = mon.transform.position;
            rot = mon.transform.rotation;

            string key = GetMonumentKey(mon).ToLowerInvariant();

            // Prefer published / calibrated monument-local offsets (MonumentsRecycler + floor-validated).
            Vector3 localPos;
            Vector3 localEuler;
            if (TryGetLocalOffset(key, out localPos, out localEuler))
            {
                Matrix4x4 mtx = mon.transform.localToWorldMatrix;
                pos = mtx.MultiplyPoint3x4(localPos);
                rot = mtx.rotation * Quaternion.Euler(localEuler);
                return true;
            }

            int mask = LayerMask.GetMask("Terrain", "World", "Construction", "Default", "Deployed");

            PlaceMode mode = PlaceMode.Land;
            if (key.IndexOf("oilrig", StringComparison.Ordinal) >= 0
                || key.IndexOf("offshore", StringComparison.Ordinal) >= 0)
                mode = PlaceMode.Oil;
            else if (key.IndexOf("underwater", StringComparison.Ordinal) >= 0)
                mode = PlaceMode.Lab;
            else if (key.IndexOf("missile", StringComparison.Ordinal) >= 0)
                mode = PlaceMode.SiloGround;

            Vector3 wallNormal;
            if (TryFindWallFloor(mon, mode, mask, out pos, out wallNormal))
            {
                Vector3 look = Vector3.Cross(Vector3.up, wallNormal);
                if (look.sqrMagnitude < 0.01f)
                {
                    look = mon.transform.forward;
                    look.y = 0f;
                }
                if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
                rot = Quaternion.LookRotation(look.normalized, Vector3.up);
                return true;
            }

            // Last resort: side-offset ground snap (never ocean Y≈1 for oil/lab).
            Vector3 local = new Vector3(8f, 0f, 5f);
            try
            {
                Bounds b = mon.Bounds;
                if (b.size.sqrMagnitude > 1f)
                    local = b.center + new Vector3(b.extents.x * 0.35f, 0f, Mathf.Min(8f, b.extents.z * 0.2f));
            }
            catch { /* default local */ }

            Vector3 world = mon.transform.TransformPoint(local);
            if (mode == PlaceMode.Oil)
                world.y = mon.transform.position.y + 25f;
            else if (mode == PlaceMode.Lab)
                return false; // do not spawn exterior hull recyclers

            RaycastHit hit;
            if (Physics.Raycast(world + Vector3.up * 40f, Vector3.down, out hit, 120f, mask))
                pos = hit.point + Vector3.up * 0.05f;
            else
                pos = world + Vector3.up * 1f;

            Vector3 flat = mon.transform.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            rot = Quaternion.LookRotation(flat.normalized, Vector3.up);
            return true;
        }

        private enum PlaceMode { Land, Oil, Lab, SiloGround }

        /// <summary>
        /// Monument-local offsets. Oil only: MonumentsRecycler (uMod VisEntities).
        /// Silo/desert/lab are banned (no good published placement).
        /// </summary>
        private bool TryGetLocalOffset(string key, out Vector3 localPos, out Vector3 localEuler)
        {
            localPos = Vector3.zero;
            localEuler = Vector3.zero;

            // Facepunch: oilrig_1 = Large, oilrig_2 = Small
            if (key.IndexOf("oilrig_1", StringComparison.Ordinal) >= 0
                || key.IndexOf("large_oil", StringComparison.Ordinal) >= 0)
            {
                // Large Oil Rig Level 6 (MonumentsRecycler)
                localPos = new Vector3(-13.6f, 36.1f, -3.4f);
                localEuler = new Vector3(0f, 180f, 0f);
                return true;
            }
            if (key.IndexOf("oilrig_2", StringComparison.Ordinal) >= 0
                || key.IndexOf("oil_rig_small", StringComparison.Ordinal) >= 0
                || (key.IndexOf("oilrig", StringComparison.Ordinal) >= 0 && key.IndexOf("oilrig_1", StringComparison.Ordinal) < 0))
            {
                // Small Oil Rig Level 3 (MonumentsRecycler / OilRigRecyclers)
                localPos = new Vector3(21.01f, 22.5f, -30.8f);
                localEuler = new Vector3(0f, 180f, 0f);
                return true;
            }
            return false;
        }

        private bool TryFindWallFloor(MonumentInfo mon, PlaceMode mode, int mask, out Vector3 pos, out Vector3 wallNormal)
        {
            pos = Vector3.zero;
            wallNormal = mon.transform.forward;
            int wallMask = LayerMask.GetMask("World", "Construction", "Default", "Deployed");

            float castFromY = mon.transform.position.y + (mode == PlaceMode.Lab ? 25f : 55f);
            float castDist = mode == PlaceMode.Lab ? 100f : 100f;
            int range = mode == PlaceMode.Lab ? 14 : 10;
            int step = mode == PlaceMode.Lab ? 2 : 3;

            Vector3 best = Vector3.zero;
            Vector3 bestN = Vector3.zero;
            float bestScore = -9999f;
            bool found = false;

            Vector3[] dirs =
            {
                Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
                (Vector3.forward + Vector3.left).normalized,
                (Vector3.forward + Vector3.right).normalized,
                (Vector3.back + Vector3.left).normalized,
                (Vector3.back + Vector3.right).normalized
            };

            for (int ix = -range; ix <= range; ix++)
            for (int iz = -range; iz <= range; iz++)
            {
                Vector3 local = new Vector3(ix * step, 0f, iz * step);
                if ((mode == PlaceMode.Land || mode == PlaceMode.SiloGround) && local.sqrMagnitude < 36f)
                    continue;

                Vector3 xz = mon.transform.TransformPoint(local);
                Vector3 start = new Vector3(xz.x, castFromY, xz.z);
                RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, castDist, mask);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                foreach (RaycastHit hit in hits)
                {
                    string layer = hit.collider != null
                        ? LayerMask.LayerToName(hit.collider.gameObject.layer)
                        : "?";
                    Vector3 floor = hit.point + Vector3.up * 0.05f;
                    float y = floor.y;

                    float enclose = 0f;
                    float nearestWall = 99f;
                    Vector3 nrm = Vector3.zero;
                    foreach (Vector3 d in dirs)
                    {
                        RaycastHit wh;
                        if (!Physics.Raycast(floor + Vector3.up * 1.0f, d, out wh, 4.5f, wallMask))
                            continue;
                        enclose += 1f;
                        if (wh.distance < nearestWall)
                        {
                            nearestWall = wh.distance;
                            nrm = floor - wh.point;
                            nrm.y = 0f;
                            if (nrm.sqrMagnitude > 0.01f) nrm.Normalize();
                            else nrm = -d;
                        }
                    }

                    bool ceiling = false;
                    if (mode == PlaceMode.Lab)
                    {
                        RaycastHit ch;
                        ceiling = Physics.Raycast(floor + Vector3.up * 0.3f, Vector3.up, out ch, 4.5f, wallMask);
                    }

                    bool accept;
                    switch (mode)
                    {
                        case PlaceMode.Oil:
                            // Upper decks only (helipad / top levels) — vanilla has none; modded convention.
                            accept = y >= 35f && nearestWall <= 3.0f
                                && (layer == "Construction" || layer == "Default" || layer == "World" || layer == "Deployed");
                            break;
                        case PlaceMode.Lab:
                            // Never auto-spawn lab recyclers (vanilla has none; placement looks bad).
                            accept = false;
                            break;
                        case PlaceMode.SiloGround:
                            // Surface compound buildings (not deep shaft, not hatch lid).
                            accept = y >= 16f && y <= 26f && nearestWall <= 3.0f
                                && (layer == "Construction" || layer == "Default" || layer == "World");
                            break;
                        default:
                            accept = nearestWall <= 3.2f
                                && (layer == "Construction" || layer == "Default" || layer == "World" || layer == "Terrain");
                            break;
                    }
                    if (!accept) continue;

                    float score = 100f - nearestWall * 15f + enclose * 8f;
                    if (layer == "Construction") score += 25f;
                    if (layer == "Default") score += 15f;
                    if (mode == PlaceMode.Oil) score += y * 3f; // prefer absolute top deck
                    if (mode == PlaceMode.SiloGround) score += y * 2f;
                    if (mode == PlaceMode.Land)
                    {
                        score += y * 0.5f;
                        float distC = Vector3.Distance(
                            new Vector3(floor.x, 0f, floor.z),
                            new Vector3(mon.transform.position.x, 0f, mon.transform.position.z));
                        score += Mathf.Clamp(distC, 0f, 40f) * 0.5f;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = floor;
                        bestN = nrm;
                        found = true;
                    }
                }
            }

            if (!found)
                return false;

            Vector3 place = best;
            if (bestN.sqrMagnitude > 0.01f)
            {
                place = best + bestN * 0.55f;
                RaycastHit snap;
                if (Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out snap, 4f, mask))
                    place = snap.point + Vector3.up * 0.05f;
            }

            pos = place;
            wallNormal = bestN.sqrMagnitude > 0.01f ? bestN : mon.transform.forward;
            return true;
        }

        private bool MonumentHasRecycler(MonumentInfo mon)
        {
            Vector3 center = mon.transform.position;
            try
            {
                Bounds b = mon.Bounds;
                if (b.size.sqrMagnitude > 1f)
                    center = mon.transform.TransformPoint(b.center);
            }
            catch { /* keep transform pos */ }

            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                Recycler r = ent as Recycler;
                if (r == null || r.IsDestroyed)
                    continue;

                try
                {
                    if (mon.IsInBounds(r.transform.position))
                        return true;
                }
                catch { /* older builds */ }

                // Fallback for spawns that land just outside Bounds (lighthouse tower tops).
                if (Vector3.Distance(mon.transform.position, r.transform.position) <= 55f)
                    return true;
            }

            return false;
        }

        private void ApplyAll(string reason)
        {
            int y = 0, g = 0, r = 0, skip = 0;
            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                Recycler recycler = ent as Recycler;
                if (recycler == null)
                    continue;

                string assigned = ApplyOne(recycler);
                if (assigned == "Yellow") y++;
                else if (assigned == "Green") g++;
                else if (assigned == "Red") r++;
                else skip++;
            }

            Puts("FarmRecyclerTypes (" + reason + "): Yellow=" + y + " Green=" + g + " Red=" + r + " skip=" + skip
                + " (vanilla rates: Y40%/G50%/R75%)");
        }

        private string ApplyOne(Recycler recycler)
        {
            if (recycler == null || _recyclerTypeEnum == null || _recyclerTypeField == null)
                return null;

            if (recycler.IsSafezoneRecycler())
            {
                SetType(recycler, "Yellow");
                return "Yellow";
            }

            string monument = FindMonumentKey(recycler.transform.position);
            if (IsHeavyMonument(monument))
            {
                SetType(recycler, "Red");
                return "Red";
            }

            SetType(recycler, "Green");
            return "Green";
        }

        private void SetType(Recycler recycler, string typeName)
        {
            try
            {
                object enumVal = Enum.Parse(_recyclerTypeEnum, typeName);
                _recyclerTypeField.SetValue(recycler, enumVal);
                if (_syncVarProp != null && _syncVarProp.CanWrite)
                    _syncVarProp.SetValue(recycler, Convert.ToInt32(enumVal), null);

                float eff, dur;
                recycler.GetRecyclerStats(out eff, out dur);
                if (_lastEffField != null)
                    _lastEffField.SetValue(recycler, eff);

                recycler.SendNetworkUpdateImmediate();
            }
            catch (Exception ex)
            {
                PrintWarning("SetType " + typeName + " failed: " + ex.Message);
            }
        }

        private bool IsHeavyMonument(string monumentKey)
        {
            return MatchesAny(monumentKey, _config.HeavyMonumentFragments);
        }

        private bool IsSafeMonument(string monumentKey)
        {
            return MatchesAny(monumentKey, _config.SafeMonumentFragments);
        }

        private bool IsSkippedMonument(string monumentKey)
        {
            return MatchesAny(monumentKey, _config.SkipMonumentFragments);
        }

        private bool IsSpawnAllowedMonument(string monumentKey)
        {
            return MatchesAny(monumentKey, _config.SpawnOnlyMonumentFragments);
        }

        [ConsoleCommand("farm.recyclercleanjunk")]
        private void CmdCleanJunk(ConsoleSystem.Arg arg)
        {
            if (arg?.Connection != null && arg.Player() != null && !arg.Player().IsAdmin)
                return;

            string[] junk = {
                "water_well", "entrance_bunker", "fishing_village", "stables_",
                "apartments", "jungle_ruins", "sphere_tank", "lighthouse", "mining_quarry", "underwater_lab",
                "nuclear_missile_silo", "missile_silo", "desert_military"
            };

            int killed = 0;
            List<MonumentInfo> monuments = TerrainMeta.Path?.Monuments;
            if (monuments == null) return;

            var toKill = new List<Recycler>();
            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                Recycler r = ent as Recycler;
                if (r == null || r.IsDestroyed) continue;

                for (int i = 0; i < monuments.Count; i++)
                {
                    MonumentInfo mon = monuments[i];
                    if (mon == null) continue;
                    string key = GetMonumentKey(mon).ToLowerInvariant();
                    bool isJunk = false;
                    for (int j = 0; j < junk.Length; j++)
                    {
                        if (key.IndexOf(junk[j], StringComparison.Ordinal) >= 0) { isJunk = true; break; }
                    }
                    if (!isJunk) continue;

                    bool near = false;
                    try { near = mon.IsInBounds(r.transform.position); } catch { }
                    if (!near && Vector3.Distance(mon.transform.position, r.transform.position) > 40f)
                        continue;

                    toKill.Add(r);
                    break;
                }
            }

            for (int i = 0; i < toKill.Count; i++)
            {
                if (toKill[i] != null && !toKill[i].IsDestroyed)
                {
                    toKill[i].Kill();
                    killed++;
                }
            }

            Puts("Cleaned junk recyclers: " + killed);
            ApplyAll("after-clean");
        }

        private static bool MatchesAny(string key, List<string> frags)
        {
            if (string.IsNullOrEmpty(key) || frags == null)
                return false;
            string low = key.ToLowerInvariant();
            for (int i = 0; i < frags.Count; i++)
            {
                string frag = frags[i];
                if (string.IsNullOrEmpty(frag))
                    continue;
                if (low.IndexOf(frag.ToLowerInvariant(), StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private string FindMonumentKey(Vector3 pos)
        {
            List<MonumentInfo> monuments = TerrainMeta.Path?.Monuments;
            if (monuments == null || monuments.Count == 0)
                return null;

            MonumentInfo bestInBounds = null;
            MonumentInfo bestNear = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < monuments.Count; i++)
            {
                MonumentInfo mon = monuments[i];
                if (mon == null)
                    continue;

                string key = GetMonumentKey(mon);
                if (IsSkippedMonument(key))
                    continue;

                bool inBounds = false;
                try { inBounds = mon.IsInBounds(pos); }
                catch { /* older builds */ }

                if (inBounds)
                {
                    if (bestInBounds == null || GetMonumentKey(bestInBounds).Length < key.Length)
                        bestInBounds = mon;
                    continue;
                }

                float dist = Vector3.Distance(pos, mon.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestNear = mon;
                }
            }

            if (bestInBounds != null)
                return GetMonumentKey(bestInBounds);

            if (bestNear != null && bestDist <= _config.MaxMonumentDistance)
                return GetMonumentKey(bestNear);

            return null;
        }

        private static string GetMonumentKey(MonumentInfo mon)
        {
            if (mon == null)
                return string.Empty;
            if (!string.IsNullOrEmpty(mon.name))
                return mon.name;
            try
            {
                if (mon.displayPhrase != null && !string.IsNullOrEmpty(mon.displayPhrase.english))
                    return mon.displayPhrase.english;
            }
            catch { /* ignore */ }
            return mon.ToString();
        }

        private static string ShortMonName(string key)
        {
            if (string.IsNullOrEmpty(key))
                return "?";
            int slash = key.LastIndexOf('/');
            return slash >= 0 && slash < key.Length - 1 ? key.Substring(slash + 1) : key;
        }

        private void TryUnlockRedGrid()
        {
            if (_redUnlocked)
                return;
            try
            {
                Type cfgType = typeof(Recycler).Assembly.GetType("RecyclerConfig");
                var flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                object instance = cfgType.GetField("_instance", flags)?.GetValue(null);
                IList list = cfgType.GetField("recyclerTypeConfigs", flags)?.GetValue(instance) as IList;
                Type entryType = cfgType.GetNestedType("RecyclerTypeConfig", flags);
                if (list == null || entryType == null)
                    return;

                FieldInfo typeF = entryType.GetField("recyclerType", flags);
                FieldInfo reqF = entryType.GetField("requiredPowergridStageToUse", flags);
                if (typeF == null || reqF == null)
                    return;

                foreach (object entry in list)
                {
                    if (typeF.GetValue(entry)?.ToString() != "Red")
                        continue;
                    reqF.SetValue(entry, 0);
                    _redUnlocked = true;
                    Puts("Red recycler unlocked without powergrid stage 4.");
                }
            }
            catch (Exception ex)
            {
                PrintWarning("Could not unlock Red grid requirement: " + ex.Message);
            }
        }
    }
}
