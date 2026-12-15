using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private Material shedToolbox;

        private void InstallTrailShed()
        {
            if (!forestCache || !forestWard || !Terrain.activeTerrain) return;
            var source = Resources.Load<GameObject>("LastLightRoutes/WoodenShack/model");
            if (!source) return;

            var terrain = Terrain.activeTerrain;
            Vector3 ground = ForestGround(terrain, new Vector3(1335f, 0f, 1699f));
            Vector3 front = Vector3.ProjectOnPlane(new Vector3(1339.21f, 0f, 1703.35f) - ground, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            var shed = new GameObject("林路工具棚").transform;
            shed.position = PropGround(ground);

            GameObject model = Instantiate(source, shed);
            model.name = "旧木棚";
            model.transform.rotation = Quaternion.LookRotation(front);
            model.transform.localScale = Vector3.one * .59f;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(shed.gameObject);
                return;
            }
            Bounds bounds = PropBounds(renderers);
            model.transform.position += shed.position - new Vector3(bounds.center.x, bounds.min.y + .34f, bounds.center.z);
            foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
                mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;

            Vector3 toolboxPoint = ForestGround(terrain, ground + front * 3.75f + right * 1.02f);
            Vector3 kitBase = PropGround(toolboxPoint);
            GameObject crate = PlaceProp(shed, "木棚垫箱", shed.InverseTransformPoint(kitBase),
                StorageAsset, new Vector2(1.01f, .89f), ref crateMaterial);
            if (crate) kitBase.y = crate.GetComponent<BoxCollider>().bounds.max.y + .012f;
            var kit = PlaceProp(shed, "工具棚备用木料", shed.InverseTransformPoint(kitBase),
                "LastLightRoutes/Toolbox/", new Vector2(1.04f, .71f), ref shedToolbox);
            if (kit)
            {
                var reserve = kit.AddComponent<LastLightObject>();
                reserve.kind = ObjectKind.ShedReserve;
                reserve.label = "工具棚备用木料";
                reserve.ProgressId = "forest.shed-reserve";
            }

            Vector3 lanternPoint = ForestGround(terrain, ground + front * 3.12f - right * 2.03f);
            var landmark = PlaceProp(shed, "木棚工作灯", shed.InverseTransformPoint(PropGround(lanternPoint)),
                ForestTowerAsset + "IronBrazier/", new Vector2(.77f, .86f), ref towerLampMaterial);
            if (!landmark) return;
            woodlandShedLamp = landmark.transform;
            Light ember = AddTowerLight(landmark.transform, BrazierFirePosition(landmark),
                new Color(1f, .66f, .38f), 5.1f);
            ember.intensity = .75f;
            ember.enabled = true;
            LastLightFireSound.Attach(ember);
            CreateWardEmbers(ember.transform);
        }
    }
}
