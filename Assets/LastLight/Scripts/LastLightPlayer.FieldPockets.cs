using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private readonly System.Collections.Generic.List<Renderer> fieldProps =
            new System.Collections.Generic.List<Renderer>(128);

        private void InstallFieldPockets()
        {
            // Keep distant encounter meshes out of the camera and shadow passes.
            fieldProps.AddRange(patrolRoot.GetComponentsInChildren<Renderer>(true));
            // Keep the two collection points off the central route to each chest.
            foreach (var site in patrols)
            {
                if (!site.chest || site.roaming || IsWindowPatrol(site)) continue;
                var axis = Vector3.ProjectOnPlane(site.approach-site.center, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up,axis);
                AddFieldNode(site.id, site.center + axis*5.8f + side*4.7f, true, site.theme);
                AddFieldNode(site.id, site.center + axis*3.7f - side*6.5f, false, site.theme);
                if (site.theme == 3 || site.radius == 0)
                {
                    Vector3 at = site.center - axis*3.4f - side*1.62f;
                    if (!Walkable(patrolTerrain,at,out var ground)) continue;
                    var crate = PlaceProp(site.chest.transform.parent,"行商旧木箱",
                        site.chest.transform.parent.InverseTransformPoint(PropGround(ground)),
                        StorageAsset,new Vector2(.88f,.68f),ref crateMaterial);
                    if (!crate) continue;
                    var top = crate.GetComponent<BoxCollider>().bounds;
                    var kit = PlaceProp(crate.transform,"箱上的工具包",crate.transform.InverseTransformPoint(
                        new Vector3(top.center.x,top.max.y,top.center.z)),
                        "LastLightRoutes/Toolbox/",new Vector2(.52f,.34f),ref shedToolbox);
                    if (kit) kit.transform.localRotation = Quaternion.Euler(0f,17f,0f);
                    fieldProps.AddRange(crate.GetComponentsInChildren<Renderer>());
                }
            }
            RefreshFieldProps();
        }

        private void AddFieldNode(string id, Vector3 preferred, bool timber, int theme)
        {
            ref Material mat = ref (timber ? ref fallenWood : ref looseStone);
            LastLightObject node = null;
            for (int i=0; i<6 && !node; i++)
            {
                Vector3 delta = i == 0 ? Vector3.zero :
                    Quaternion.Euler(0, i*137.5f, 0) * Vector3.forward*(2.4f+i*.72f);
                node = PlaceGatheringObject(patrolRoot,patrolTerrain,preferred+delta,
                    timber ? "风折木" : "松动岩块",timber ? "LastLightGathering/FallenWood/" : "LastLightGathering/LooseStone/",
                timber ? new Vector2(1.86f,.76f) : new Vector2(1.15f,.69f),
                timber ? ObjectKind.HarvestWood : ObjectKind.HarvestStone,ref mat,"field."+id+(timber?".wood":".stone"));
            }
            if (!node) return;
            var at = node.transform.position;
            var normal = patrolTerrain.terrainData.GetInterpolatedNormal(
                (at.x-patrolTerrain.transform.position.x)/patrolTerrain.terrainData.size.x,
                (at.z-patrolTerrain.transform.position.z)/patrolTerrain.terrainData.size.z);
            node.transform.rotation = Quaternion.FromToRotation(Vector3.up,normal) *
                Quaternion.Euler(0f,Mathf.Repeat(at.x*17f+at.z*23f+theme*11f,360f),0f);
            node.transform.position -= normal*(timber ? .055f : .08f);
            fieldProps.AddRange(node.GetComponentsInChildren<Renderer>());
        }

        private void RefreshFieldProps()
        {
            Vector3 eye = transform.position;
            foreach (var w in wicks) if(w.node) {
                bool near=(w.node.transform.position-eye).sqrMagnitude < 42f*42f;
                if(w.node.beacon.enabled!=near)w.node.beacon.enabled=near;
            }
            foreach (var mesh in fieldProps)
            {
                if (!mesh) continue;
                bool skip = (mesh.transform.position-eye).sqrMagnitude > 52f*52f;
                if (mesh.forceRenderingOff != skip) mesh.forceRenderingOff = skip;
            }
        }
    }
}