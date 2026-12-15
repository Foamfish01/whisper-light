using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private readonly List<Transform> valleySites = new List<Transform>(6);
        private readonly Dictionary<string, Material> valleyMaterials = new Dictionary<string, Material>();
        private Transform valleyWell, valleyGate;
        private float nextValleyVisibility;

        private void InstallValleyLandmarks()
        {
            if (!patrolRoot || !patrolTerrain) return;
            Physics.SyncTransforms();
            if (forestCache)
            {
                var cache = forestCache.transform.position;
                var outward = Vector3.ProjectOnPlane(cache - ClearAreaCenter, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, outward);
                valleyWell = PlaceLandmark("Well", "拾萤井", cache - outward * 7.5f - side * 8f, outward, .85f, 1.39f);
                if (valleyWell) KindleLandmark(valleyWell, .75f, true);
                if (!PlaceWayLight(cache - outward * 6f + side * 5.6f, outward) &&
                    !PlaceWayLight(cache - outward * 11f + side * 3.6f, outward))
                    PlaceWayLight(cache - side * 4.6f, outward);
            }
            foreach (var refuge in havens)
            {
                if (!refuge.fire) continue;
                var toHome = Vector3.ProjectOnPlane(ClearAreaCenter - refuge.at, Vector3.up).normalized;
                var verge = Vector3.Cross(Vector3.up, toHome);
                Vector3 entry = refuge.at + toHome * 11.7f;
                if (refuge == havens[0])
                {
                    valleyGate = PlaceLandmark("Bower", "藤影门", entry, toHome, 4.4f, 1.92f);
                    if (valleyGate)
                    {
                        entry = valleyGate.position;
                        // The flock shares one dim fill under the lintel. The adjacent stone lantern is the recharge source.
                        var glow = new GameObject("藤下萤辉").AddComponent<Light>();
                        glow.transform.SetParent(valleyGate,false);
                        glow.transform.localPosition = new Vector3(0f,2.24f,.72f);
                        glow.type = LightType.Point;
                        glow.shadows = LightShadows.None;
                        glow.range = 4.2f;
                        glow.intensity = 1.18f;
                        glow.color = new Color(1f,.79f,.4f);
                        foreach (int sign in new[] { -1, 1 })
                        {
                            var fireflies = AddWoodlandMotes(valleyGate);
                            if (!fireflies) continue;
                            fireflies.transform.localPosition = new Vector3(sign * .63f, 1.58f, .74f);
                            var shape = fireflies.shape;
                            shape.radius = .53f;
                            shape.scale = new Vector3(.62f, 1.95f, 1f);
                            var main = fireflies.main;
                            main.startSize = new ParticleSystem.MinMaxCurve(.19f,.33f);
                            main.playOnAwake = true;
                            main.prewarm = true;
                        }
                    }
                }
                PlaceWayLight(entry + verge * 3.35f, toHome);
            }
            TickValleyLandmarks();
        }

        private bool PlaceWayLight(Vector3 at, Vector3 direction)
        {
            var marker = PlaceLandmark("StoneLamp", "引路石灯", at, direction, 1.19f, .76f);
            if (marker) KindleLandmark(marker, .79f, false);
            return marker != null;
        }

        // Check both the footprint and the space above it. Fit the lowest edge below the soil.
        private bool LandmarkFloor(Vector3 near, float radius, float height, out Vector3 floor)
        {
            floor = default;
            float best = float.PositiveInfinity;
            for (int sample = 0; sample < 55; sample++)
            {
                float angle = sample * 2.399963f;
                float offset = Mathf.Sqrt(sample) * (radius > 1 ? 1.07f : .45f);
                var p = near + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * offset;
                if (!Walkable(patrolTerrain, p, out var center)) continue;
                float lo = center.y, hi = center.y;
                bool fits = true;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 rim = ForestGround(patrolTerrain, center + Quaternion.Euler(0,45*i,0) * Vector3.forward * radius);
                    lo = Mathf.Min(lo, rim.y);
                    hi = Mathf.Max(hi, rim.y);
                    if (hi-lo > Mathf.Min(.36f, .21f * height) ||
                        Physics.CheckCapsule(rim + Vector3.up * .59f, rim + Vector3.up * Mathf.Max(.64f,height-.22f),
                            .45f, ~0, QueryTriggerInteraction.Ignore)) { fits = false; break; }
                }
                if (!fits || Physics.CheckCapsule(center + Vector3.up * 1.05f, center + Vector3.up * Mathf.Max(1.1f,height-.45f),
                    Mathf.Min(radius, .86f), ~0, QueryTriggerInteraction.Ignore)) continue;
                float cost = offset + (hi-lo)*18f;
                if (cost >= best) continue;
                best = cost;
                floor = new Vector3(center.x,lo-.045f,center.z);
                if (cost < .8f) break;
            }
            return !float.IsInfinity(best);
        }

        private Transform PlaceLandmark(string key, string label, Vector3 near, Vector3 face, float height, float radius)
        {
            if (!LandmarkFloor(near,radius,height,out var floor)) return null;
            string path = "ValleyLandmarks/" + key + "/";
            var prefab = Resources.Load<GameObject>(path + "model");
            if (!prefab) return null;
            if (!valleyMaterials.TryGetValue(key, out Material surface))
            {
                surface = new Material(Shader.Find("Standard")) { name = label };
                surface.mainTexture = Resources.Load<Texture2D>(path + "albedo");
                surface.SetFloat("_Glossiness", .16f);
                if (key == "Bower")
                {
                    surface.EnableKeyword("_EMISSION");
                    surface.SetTexture("_EmissionMap",surface.mainTexture);
                    surface.SetColor("_EmissionColor", new Color(.25f,.27f,.21f));
                }
                var normal = Resources.Load<Texture2D>(path + "normal");
                if (normal)
                {
                    surface.SetTexture("_BumpMap",normal);
                    surface.EnableKeyword("_NORMALMAP");
                    surface.SetFloat("_BumpScale",.8f);
                }
                valleyMaterials.Add(key,surface);
            }
            Transform site = new GameObject(label).transform;
            site.SetParent(patrolRoot,false);
            site.SetPositionAndRotation(floor, Quaternion.LookRotation(face));
            var model = Instantiate(prefab,site,false);
            var draw = model.GetComponentsInChildren<MeshRenderer>();
            if (draw.Length == 0) { Destroy(site.gameObject); return null; }
            var bounds = PropBounds(draw);
            model.transform.localScale *= height / Mathf.Max(.001f, bounds.size.y);
            bounds = PropBounds(draw);
            model.transform.position += floor - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach (var renderer in draw)
            {
                renderer.sharedMaterial = surface;
                var mesh = renderer.GetComponent<MeshFilter>();
                if (mesh && mesh.sharedMesh) renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
            }
            valleySites.Add(site);
            Physics.SyncTransforms();
            return site;
        }

        private void KindleLandmark(Transform site, float height, bool well)
        {
            var wick = new GameObject("聚萤").transform;
            wick.SetParent(site,false);
            wick.localPosition = Vector3.up * height;
            var lamp = wick.gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = well ? new Color(.4f,.87f,1f) : new Color(1f,.62f,.25f);
            lamp.range = well ? 4.8f : 5.2f;
            lamp.shadows = LightShadows.None;
            lamp.intensity = well ? 1.16f : 1.42f;
            RegisterLamp(lamp,well ? 3f : 6f,well ? 4.5f : 3.7f);
            var motes = AddWoodlandMotes(wick);
            if (!motes) return;
            motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            motes.transform.localPosition = Vector3.zero;
            var main = motes.main;
            main.startSpeed = well ? .1f : .014f;
            main.startSize = new ParticleSystem.MinMaxCurve(.14f,well ? .29f : .39f);
            main.startColor = well ? new Color(.42f,1f,.92f) : new Color(1f,.65f,.21f);
            main.maxParticles = well ? 28 : 11;
            main.gravityModifier = well ? -.01f : 0f;
            var shape = motes.shape;
            shape.radius = well ? .76f : .068f;
            shape.scale = new Vector3(1f,well ? .26f : .8f,1f);
            var emission = motes.emission;
            emission.rateOverTime = well ? 6f : 2.8f;
            main.prewarm = true;
            main.playOnAwake = true;
            motes.Play();
        }

        private void TickValleyLandmarks()
        {
            if (Time.unscaledTime < nextValleyVisibility) return;
            nextValleyVisibility = Time.unscaledTime + .35f;
            foreach (var site in valleySites)
            {
                float limit = site.gameObject.activeSelf ? 86f : 78f;
                bool visible = (head.position - site.position).sqrMagnitude < limit * limit;
                if (visible != site.gameObject.activeSelf) site.gameObject.SetActive(visible);
            }
        }

        private void DisposeValleyLandmarks()
        {
            foreach (var surface in valleyMaterials.Values) if (surface) Destroy(surface);
            valleyMaterials.Clear();
        }
    }
}
