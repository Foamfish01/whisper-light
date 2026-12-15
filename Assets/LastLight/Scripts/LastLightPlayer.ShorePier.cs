using System;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const int PierWood = 4;
        private const int PierStone = 3;
        private LastLightObject pierRepairWest;
        private LastLightObject pierRepairEast;
        private GameObject pierDeck;
        private GameObject pierRemnants;
        private Material pierPlank;
        private Material pierPost;

        private void InstallShorePier()
        {
            if (!lakeBeacon || !Terrain.activeTerrain) return;
            var art = Resources.Load<GameObject>("LastLightRoutes/Pier/kit");
            var grain = Resources.Load<Texture2D>("LastLightRoutes/Pier/albedo");
            var normal = Resources.Load<Texture2D>("LastLightRoutes/Pier/normal");
            if (!art || !grain || !normal) return;

            var parts = art.GetComponentsInChildren<MeshFilter>();
            var section = Array.Find(parts, p => p.name.EndsWith("_section_02", StringComparison.Ordinal));
            if (!section || section.sharedMesh.subMeshCount < 2) return;

            Terrain terrain = Terrain.activeTerrain;
            Vector3 bankA = ForestGround(terrain, new Vector3(1260f, 0f, 1651f));
            Vector3 bankB = ForestGround(terrain, new Vector3(1266f, 0f, 1659f));
            Vector3 axis = Vector3.ProjectOnPlane(bankB - bankA, Vector3.up).normalized;
            var reach = new GameObject("浅湾木栈桥").transform;
            reach.position = (bankA + bankB) * .5f;

            pierPlank = Timber(grain, normal, new Color(.94f, .96f, 1f));
            pierPost = Timber(grain, normal, new Color(.59f, .57f, .55f));
            Vector3 start = bankA - axis * .04f + Vector3.up * .13f;
            Vector3 end = bankB + axis * .04f + Vector3.up * .13f;
            var deck = new GameObject("修复后的连续桥面");
            deck.transform.SetParent(reach, false);
            deck.transform.SetPositionAndRotation((start + end) * .5f, Quaternion.LookRotation(end - start));
            float moduleSpan = Vector3.Distance(start, end) / 3f;
            for (int module = -1; module <= 1; module++)
                AttachPierSection(deck.transform, section, module * moduleSpan, moduleSpan);
            deck.SetActive(false);
            pierDeck = deck;
            var planks = Array.Find(parts, p => p.name.EndsWith("_planks", StringComparison.Ordinal));
            if (planks)
            {
                pierRemnants = new GameObject("待修旧桥残板");
                pierRemnants.transform.SetParent(reach, false);
                Quaternion layout = Quaternion.LookRotation(axis);
                AddPierRemnant(planks, bankA - axis * .37f + Vector3.up * .085f, layout * Quaternion.Euler(-5f, 9f, 0f));
                AddPierRemnant(planks, bankB + axis * .37f + Vector3.up * .085f, layout * Quaternion.Euler(8f, -7f, 0f));
            }

            pierRepairWest = PlacePierStation(reach, terrain, new Vector3(1258.55f, 0f, 1652.0f), "西岸栈桥修缮处");
            pierRepairEast = PlacePierStation(reach, terrain, new Vector3(1267.62f, 0f, 1659.7f), "东岸栈桥修缮处");
            if (!pierRepairWest || !pierRepairEast)
            {
                Destroy(reach.gameObject);
                pierDeck = null;
                return;
            }

            PlaceGatheringObject(reach, terrain, new Vector3(1258.05f, 0f, 1653.4f),
                "浅湾松石", "LastLightGathering/LooseStone/", new Vector2(1.19f, .73f),
                ObjectKind.HarvestStone, ref looseStone, "lake.shore-stone");
            LightPierBank(reach, terrain, new Vector3(1259.3f, 0f, 1653.12f));
            LightPierBank(reach, terrain, new Vector3(1267.85f, 0f, 1657.96f));
        }

        private void AddPierRemnant(MeshFilter source, Vector3 bearing, Quaternion alignment)
        {
            var fragment = new GameObject("旧桥残板");
            fragment.transform.SetParent(pierRemnants.transform, false);
            fragment.transform.rotation = alignment * source.transform.rotation;
            fragment.transform.localScale = Vector3.Scale(source.transform.lossyScale, new Vector3(.64f, .41f, .81f));
            var mesh = source.sharedMesh;
            fragment.AddComponent<MeshFilter>().sharedMesh = mesh;
            fragment.AddComponent<MeshRenderer>().sharedMaterial = pierPlank;
            var local = new Vector3(mesh.bounds.center.x, mesh.bounds.center.y, mesh.bounds.max.z);
            fragment.transform.position += bearing - fragment.transform.TransformPoint(local);
        }

        private static Material Timber(Texture2D grain, Texture2D normal, Color tint)
        {
            var wood = new Material(Shader.Find("Standard")) { color = tint, mainTexture = grain };
            wood.SetFloat("_Glossiness", .13f);
            wood.SetFloat("_BumpScale", .65f);
            wood.SetTexture("_BumpMap", normal);
            wood.EnableKeyword("_NORMALMAP");
            return wood;
        }

        private void AttachPierSection(Transform deck, MeshFilter source, float offset, float span)
        {
            var visual = new GameObject("木栈桥板和桩");
            visual.transform.SetParent(deck, false);
            visual.transform.localRotation = source.transform.rotation;
            Mesh mesh = source.sharedMesh;
            Bounds planks = mesh.GetSubMesh(0).bounds;
            float length = Mathf.Max(.001f, planks.size.y);
            visual.transform.localScale = new Vector3(source.transform.lossyScale.x * .82f, span / length,
                source.transform.lossyScale.z * .76f);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterials = new[] { pierPlank, pierPost };
            var boardTop = new Vector3(planks.center.x, planks.center.y, planks.max.z);
            Vector3 top = visual.transform.TransformPoint(boardTop);
            visual.transform.position += deck.TransformPoint(new Vector3(0f, 0f, offset)) - top;
            visual.AddComponent<MeshCollider>().sharedMesh = mesh;

            var walk = deck.gameObject.AddComponent<BoxCollider>();
            walk.center = new Vector3(0f, -.079f, offset);
            walk.size = new Vector3(planks.size.x * visual.transform.localScale.x * .95f, .14f, span + .015f);
        }

        private LastLightObject PlacePierStation(Transform parent, Terrain terrain, Vector3 preferred, string name)
        {
            var station = PlaceGatheringObject(parent, terrain, preferred, name, "LastLightRoutes/Toolbox/",
                new Vector2(.83f, .53f), ObjectKind.PierRepair, ref shedToolbox);
            if (station) return station;
            Vector3 point = PropGround(ForestGround(terrain, preferred));
            var kit = PlaceProp(parent, name, parent.InverseTransformPoint(point), "LastLightRoutes/Toolbox/",
                new Vector2(.83f, .53f), ref shedToolbox);
            if (!kit) return null;
            station = kit.AddComponent<LastLightObject>();
            station.kind = ObjectKind.PierRepair;
            station.label = name;
            return station;
        }

        private void LightPierBank(Transform parent, Terrain terrain, Vector3 preferred)
        {
            var bank = ForestGround(terrain, preferred);
            var signal = PlaceProp(parent, "浅湾岸灯", parent.InverseTransformPoint(PropGround(bank)),
                ForestTowerAsset + "IronBrazier/", new Vector2(.82f, .92f), ref towerLampMaterial);
            if (!signal) return;
            Light lamp = AddTowerLight(signal.transform, BrazierFirePosition(signal),
                new Color(.52f, .82f, .98f), 6.5f);
            lamp.intensity = .92f;
            lamp.enabled = true;
            CreateWardEmbers(lamp.transform, lamp.color);
        }

        internal string PierRepairHint => pierDeck && pierDeck.activeSelf ? "栈桥已修好 · 两岸相通"
            : $"木 {Inventory.Count(Supply.Wood, false)}/{PierWood}　石 {Inventory.Count(Supply.Stone, false)}/{PierStone}";

        private void RestoreShorePier()
        {
            pierDeck.SetActive(true);
            if (pierRemnants) pierRemnants.SetActive(false);
            pierRepairWest.completed = pierRepairEast.completed = true;
        }

        internal bool RepairShorePier(LastLightObject station)
        {
            if (!pierDeck || pierDeck.activeSelf || (station != pierRepairWest && station != pierRepairEast)) return false;
            if (!Inventory.TrySpend(PierWood, PierStone)) return false;
            RestoreShorePier();
            var dust = LastLightWorldParticles.Create(pierDeck.transform, "栈桥落板木屑");
            foreach (var support in pierDeck.GetComponents<BoxCollider>())
                LastLightWorldParticles.Burst(dust, pierDeck.transform.TransformPoint(0f, .07f, support.center.z), Vector3.up, false);
            LastLightSfx.PlayAt("build_wood", pierDeck.transform.position, .76f);
            return true;
        }
    }
}
