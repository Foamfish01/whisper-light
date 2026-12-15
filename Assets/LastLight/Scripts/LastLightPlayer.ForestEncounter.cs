using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private static readonly Vector2[] ClearingOffsets =
        {
            new Vector2(17f, 7f), new Vector2(18f, -7f), new Vector2(14f, 14f),
            new Vector2(13f, -14f), new Vector2(-14f, 12f), new Vector2(-17f, -9f),
            new Vector2(24f, 3f), new Vector2(22f, -12f)
        };
        private LastLightWisp forestGuard;
        private LastLightObject forestCache;
        internal Vector3 EncounterTarget => transform.TransformPoint(controller.center);

        internal Vector4 GuardMistVolume
        {
            get
            {
                if (!forestCache) return Vector4.zero;
                Vector3 p = forestCache.transform.position + Vector3.up * 1.45f;
                return new Vector4(p.x, p.y, p.z, 12.5f);
            }
        }

        internal float GuardMistStrength => !forestGuard ? 0f : forestGuard.Defeated
            ? 1f - Mathf.SmoothStep(0f, 1f, (Time.time - forestGuard.DefeatedAt) / 2.2f) : 1f;

        private void InstallForestEncounter()
        {
            if (!respawnPoint || respawnPoint.name != "Bedside respawn" || !respawnPoint.parent) return;
            var model = Resources.Load<GameObject>("LastLightEncounters/WispSoul/model");
            if (!model) return;
            Transform tower = respawnPoint.parent;
            Vector3 towerCenter = tower.TransformPoint(new Vector3(4f, 0f, 0f));
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (!FindClearing(terrain, towerCenter, out Vector3 cachePoint, out Vector3 guardPoint)) continue;
                var site = new GameObject("林路资源点");
                site.transform.position = PropGround(cachePoint);
                var crate = PlaceProp(site.transform, "林路物资箱", Vector3.zero, StorageAsset,
                    new Vector2(1.02f, .71f), ref crateMaterial, singleCrate: true);
                if (!crate)
                {
                    Destroy(site);
                    return;
                }

                var guardObject = new GameObject("林路雾灵");
                guardObject.transform.SetParent(site.transform);
                guardObject.transform.position = LastLightWisp.HoverPosition(terrain, guardPoint);
                forestGuard = guardObject.AddComponent<LastLightWisp>();
                forestGuard.Initialize(this, terrain, model);
                var cache = crate.AddComponent<LastLightObject>();
                cache.kind = ObjectKind.GuardedSupplies;
                cache.label = "林路物资箱";
                cache.SetGuard(forestGuard);
                forestCache = cache;
                InstallForestWard(terrain, site.transform, towerCenter);
                InstallForestTower(terrain);
                return;
            }
        }

        private static bool FindClearing(Terrain terrain, Vector3 center, out Vector3 cache, out Vector3 guard)
        {
            foreach (Vector2 offset in ClearingOffsets)
            {
                Vector3 point = center + new Vector3(offset.x, 0f, offset.y);
                Vector3 toTower = new Vector3(-offset.x, 0f, -offset.y).normalized;
                if (!Walkable(terrain, point, out cache) ||
                    !Walkable(terrain, point + toTower * 2.65f, out guard) ||
                    Mathf.Abs(cache.y - guard.y) > .85f) continue;

                // Keep the short approach from the tower on the same local terrain shelf.
                bool approach = true;
                for (int step = 1; step <= 4; step++)
                {
                    if (Walkable(terrain, point + toTower * (step * 2.7f), out _)) continue;
                    approach = false;
                    break;
                }
                if (approach) return true;
            }
            cache = guard = default;
            return false;
        }

        private static bool Walkable(Terrain terrain, Vector3 point, out Vector3 ground)
        {
            Vector3 relative = point - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            float u = relative.x / size.x;
            float v = relative.z / size.z;
            ground = point;
            if (u <= 0f || u >= 1f || v <= 0f || v >= 1f ||
                terrain.terrainData.GetSteepness(u, v) > 24f) return false;
            ground.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            return !Physics.CheckSphere(ground + Vector3.up * .78f, .55f, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
