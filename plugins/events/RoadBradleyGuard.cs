using System;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("RoadBradleyGuard", "rustkibitka", "1.0.0")]
    [Description("Disables pre-wipe road Bradleys; keeps Launch Site Bradley only.")]
    public class RoadBradleyGuard : RustPlugin
    {
        private const float LaunchKeepRadius = 220f;

        private void OnServerInitialized()
        {
            // Pre-wipe schedule spawns Bradleys on regular roads; 0 = off.
            Server.Command("eventschedulewipeoffset.event_hours_before_wipe", "0");
            timer.Once(3f, PurgeRoadBradleys);
            Puts("Road Bradley wipe-event disabled (event_hours_before_wipe 0).");
        }

        private void OnEntitySpawned(BradleyAPC apc)
        {
            if (apc == null || apc.IsDestroyed) return;
            timer.Once(0.1f, () =>
            {
                if (apc == null || apc.IsDestroyed) return;
                if (IsLaunchBradley(apc))
                    return;
                Puts("Killed road Bradley at " + apc.transform.position);
                apc.Kill();
            });
        }

        private void PurgeRoadBradleys()
        {
            int killed = 0;
            foreach (BaseNetworkable ent in BaseNetworkable.serverEntities)
            {
                BradleyAPC apc = ent as BradleyAPC;
                if (apc == null || apc.IsDestroyed) continue;
                if (IsLaunchBradley(apc)) continue;
                apc.Kill();
                killed++;
            }
            if (killed > 0)
                Puts("Purged " + killed + " road Bradley(s).");
        }

        private static bool IsLaunchBradley(BradleyAPC apc)
        {
            if (apc == null) return false;
            Vector3 pos = apc.transform.position;
            if (TerrainMeta.Path?.Monuments == null)
                return false;

            foreach (MonumentInfo monument in TerrainMeta.Path.Monuments)
            {
                if (monument == null) continue;
                string name = monument.name ?? string.Empty;
                if (name.IndexOf("launch_site", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("launchsite", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (Vector3.Distance(pos, monument.transform.position) <= LaunchKeepRadius)
                    return true;
            }
            return false;
        }
    }
}
