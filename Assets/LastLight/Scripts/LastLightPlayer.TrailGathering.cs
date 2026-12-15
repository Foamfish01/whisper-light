using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const int RepairWood = 3;
        private const int RepairStone = 2;
        private const int RepairGlow = 2;
        private LastLightObject trailSupply;
        private LastLightTowerFlame trailFlame;
        private Material fallenWood;
        private Material looseStone;
        private float supplyLitAt;

        internal Vector4 TrailLight
        {
            get
            {
                if (!trailSupply || !trailSupply.completed) return Vector4.zero;
                Vector3 p = trailSupply.beacon.transform.position;
                return new Vector4(p.x, p.y, p.z, Mathf.SmoothStep(0f, 7f, (Time.time - supplyLitAt) / 3.2f));
            }
        }

        private void InstallTrailGathering()
        {
            if (!forestCache || !forestWard || !Terrain.activeTerrain) return;
            var terrain = Terrain.activeTerrain;
            Vector3 start = forestCache.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(forestWard.transform.position - start, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            var site = new GameObject("林路采集与补给").transform;
            site.position = start;

            PlaceGatheringObject(site, terrain, start - forward * 8.4f + side * 2.1f,
                "林路倒木一", "LastLightGathering/FallenWood/", new Vector2(2.3f, .83f), ObjectKind.HarvestWood, ref fallenWood, "forest.trunk-1");
            PlaceGatheringObject(site, terrain, start + forward * 5.2f + side * 3.4f,
                "林路倒木二", "LastLightGathering/FallenWood/", new Vector2(2.0f, .72f), ObjectKind.HarvestWood, ref fallenWood, "forest.trunk-2");
            PlaceGatheringObject(site, terrain, start - forward * 6.3f - side * 2.7f,
                "林路松石一", "LastLightGathering/LooseStone/", new Vector2(1.26f, .71f), ObjectKind.HarvestStone, ref looseStone, "forest.stone-1");
            PlaceGatheringObject(site, terrain, start + forward * 8.4f - side * 3.15f,
                "林路松石二", "LastLightGathering/LooseStone/", new Vector2(1.13f, .67f), ObjectKind.HarvestStone, ref looseStone, "forest.stone-2");
            trailSupply = PlaceGatheringObject(site, terrain, start + forward * 12f + side * 2.5f,
                "林路补给灯", ForestTowerAsset + "IronBrazier/", new Vector2(1.48f, 1.28f),
                ObjectKind.TrailSupply, ref towerLampMaterial);
            if (!trailSupply) return;

            trailSupply.beacon = AddTowerLight(trailSupply.transform, BrazierFirePosition(trailSupply.gameObject),
                new Color(1f, .70f, .42f), 7.5f, 8f, 6f);
            trailFlame = trailSupply.beacon.gameObject.AddComponent<LastLightTowerFlame>();
            trailFlame.Initialize(trailSupply.beacon, .88f);
        }

        private static LastLightObject PlaceGatheringObject(Transform site, Terrain terrain, Vector3 preferred,
            string label, string asset, Vector2 dimensions, ObjectKind kind, ref Material material, string progressId = null)
        {
            Vector3 point = preferred;
            for (int attempt = 0; attempt <= 8; attempt++)
            {
                if (attempt > 0)
                    point = preferred + Quaternion.Euler(0f, attempt * 45f, 0f) * Vector3.forward * 1.65f;
                if (!Walkable(terrain, point, out Vector3 ground)) continue;
                var prop = PlaceProp(site, label, site.InverseTransformPoint(PropGround(ground)), asset, dimensions, ref material);
                if (!prop) return null;
                var target = prop.AddComponent<LastLightObject>();
                target.label = label;
                target.kind = kind;
                target.ProgressId = progressId;
                return target;
            }
            return null;
        }

        private static Vector3 PropGround(Vector3 ground)
        {
            if (Physics.Raycast(ground + Vector3.up * .52f, Vector3.down, out var surface, .56f, ~0,
                QueryTriggerInteraction.Ignore) && surface.normal.y > .70f) ground.y = Mathf.Max(ground.y, surface.point.y);
            ground.y += .025f;
            return ground;
        }

        internal string TrailSupplyHint => trailSupply && trailSupply.completed ? "补给灯 · 恢复光能"
            : $"木 {Inventory.Count(Supply.Wood, false)}/{RepairWood}　石 {Inventory.Count(Supply.Stone, false)}/{RepairStone}　碎片 {Inventory.Count(Supply.GlowShard, false)}/{RepairGlow}";

        private void IgniteTrailSupply(bool restored = false)
        {
            trailSupply.completed = true;
            supplyLitAt = restored ? Time.time - 3.2f : Time.time;
            trailFlame.Ignite(restored);
        }

        internal bool UseTrailSupply(LastLightObject lamp)
        {
            if (!trailSupply || lamp != trailSupply) return false;
            if (!lamp.completed)
            {
                if (!Inventory.TrySpend(RepairWood, RepairStone, RepairGlow)) return false;
                IgniteTrailSupply();
                LastLightSfx.PlayAt("build_wood", trailSupply.transform.position, .65f);
            }
            if (LightEnergy < LightCapacity) LastLightSfx.Play("pickup", .59f);
            RefillLightEnergy();
            return true;
        }
    }
}
