using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightInteractionHalo : MonoBehaviour
    {
        private const float ShowDistance = 13f;
        private static readonly List<LastLightInteractionHalo> targets = new List<LastLightInteractionHalo>();
        private static readonly Dictionary<Mesh, Vector3[]> exteriorCache = new Dictionary<Mesh, Vector3[]>();
        private static readonly RaycastHit[] sightHits = new RaycastHit[12];
        internal static Material OutlineMaterial { get; private set; }

        private sealed class Part
        {
            internal Renderer renderer;
            internal Vector3[] exterior;
        }

        private LastLightObject target;
        private readonly List<Part> parts = new List<Part>();
        private readonly List<Vector2> projected = new List<Vector2>(64);
        private readonly List<Vector2> contour = new List<Vector2>(32);
        private float fade, aim;
        private int updatedFrame = -1;
        private bool visible;
        private Color currentColor;

        internal static void Attach(LastLightObject interaction)
        {
            if (!OutlineMaterial)
            {
                var shader = Resources.Load<Shader>("LastLightInteractionHalo");
                if (!shader || !shader.isSupported) return;
                OutlineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            var owner = new GameObject("Interaction halo");
            owner.transform.SetParent(interaction.transform, false);
            var halo = owner.AddComponent<LastLightInteractionHalo>();
            halo.target = interaction;
            foreach (var renderer in interaction.GetComponentsInChildren<Renderer>())
            {
                if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    halo.parts.Add(new Part { renderer = renderer, exterior = Exterior(filter.sharedMesh) });
                else if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                    halo.parts.Add(new Part { renderer = skin, exterior = MeshCorners(skin.localBounds) });
            }
            if (halo.parts.Count == 0) Destroy(owner);
        }

        private static Vector3[] Exterior(Mesh mesh)
        {
            if (exteriorCache.TryGetValue(mesh, out var points)) return points;
            if (!mesh.isReadable || mesh.vertexCount == 0)
                points = MeshCorners(mesh.bounds);
            else
            {
                Vector3[] model = mesh.vertices;
                var support = new HashSet<Vector3>();
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0) continue;
                    Vector3 direction = new Vector3(x, y, z);
                    float maximum = float.NegativeInfinity;
                    Vector3 best = model[0];
                    foreach (Vector3 vertex in model)
                    {
                        float distance = Vector3.Dot(direction, vertex);
                        if (distance <= maximum) continue;
                        maximum = distance;
                        best = vertex;
                    }
                    support.Add(best);
                }
                points = new Vector3[support.Count];
                support.CopyTo(points);
            }
            exteriorCache.Add(mesh, points);
            return points;
        }

        private static Vector3[] MeshCorners(Bounds bounds)
        {
            var points = new Vector3[8];
            for (int index = 0; index < 8; index++)
                points[index] = new Vector3(
                    (index & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (index & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (index & 4) == 0 ? bounds.min.z : bounds.max.z);
            return points;
        }

        // The eye cameras share the head-distance test. Their frusta and projections stay separate.
        private static readonly List<LastLightInteractionHalo> nearby = new List<LastLightInteractionHalo>(32);
        private static int proximityFrame = -1;
        private static LastLightPlayer observer;
        private void OnEnable() { targets.Add(this); proximityFrame = -1; }
        private void OnDisable()
        {
            targets.Remove(this);
            proximityFrame = -1;
            if (targets.Count == 0) { nearby.Clear(); observer = null; }
        }

        internal static bool CollectVisible(Camera view, LastLightPlayer player, Plane[] planes,
            List<LastLightInteractionHalo> visibleTargets)
        {
            if (proximityFrame != Time.frameCount || observer != player)
            {
                observer = player;
                proximityFrame = Time.frameCount;
                nearby.Clear();
                Vector3 eye = player.head.position;
                foreach (var halo in targets)
                {
                    if (!halo || !halo.target || (eye - halo.transform.position).sqrMagnitude > ShowDistance * ShowDistance) continue;
                    if (halo.fade > .001f || halo.target.HaloColor.a > 0f) nearby.Add(halo);
                }
            }

            visibleTargets.Clear();
            if (nearby.Count == 0) return false;
            GeometryUtility.CalculateFrustumPlanes(view, planes);
            foreach (var halo in nearby)
            {
                foreach (var part in halo.parts)
                {
                    if (!part.renderer || !part.renderer.enabled || !part.renderer.gameObject.activeInHierarchy) continue;
                    // Leave a margin for the outer glow when the mesh crosses the edge of the image.
                    var bounds = part.renderer.bounds;
                    bounds.Expand(.2f + .14f * Vector3.Distance(bounds.center, view.transform.position));
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                    visibleTargets.Add(halo);
                    break;
                }
            }
            return visibleTargets.Count > 0;
        }

        internal void Draw(Camera view, LastLightPlayer player, int width, int height)
        {
            if (!target || !target.isActiveAndEnabled) return;
            Vector3 delta = player.head.position - transform.position;
            if (delta.sqrMagnitude > ShowDistance * ShowDistance) return;
            if (updatedFrame != Time.frameCount)
            {
                updatedFrame = Time.frameCount;
                var categoryColor = target.HaloColor;
                bool pointing = player.AimTarget == target;
                if (categoryColor.a > 0f) currentColor = categoryColor;
                visible = pointing || (categoryColor.a > 0f || fade > .001f) && VisibleFrom(player);
                bool available = visible && categoryColor.a > 0f;
                if (available && fade < .68f) fade = .68f;
                fade = Mathf.MoveTowards(fade, available ? 1f : 0f, Time.unscaledDeltaTime * 6f);
                aim = Mathf.MoveTowards(aim, pointing ? 1f : 0f, Time.unscaledDeltaTime * 11f);
            }
            if (!visible || fade < .001f) return;

            projected.Clear();
            foreach (var part in parts)
            {
                if (!part.renderer || !part.renderer.enabled || !part.renderer.gameObject.activeInHierarchy) continue;
                Matrix4x4 world = part.renderer.localToWorldMatrix;
                foreach (Vector3 model in part.exterior)
                {
                    Vector3 screen = view.WorldToViewportPoint(world.MultiplyPoint3x4(model));
                    if (screen.z <= view.nearClipPlane) return;
                    projected.Add(new Vector2(screen.x * width, screen.y * height));
                }
            }
            if (projected.Count < 3) return;
            BuildContour();
            if (contour.Count < 4) return;

            Color tint = Color.Lerp(currentColor, Color.white, .085f + aim * .12f);
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 2.35f + transform.position.x);
            tint.a = fade * currentColor.a * (.80f + .16f * pulse + .24f * aim) *
                (1f - Mathf.InverseLerp(7f, ShowDistance, delta.magnitude));
            float scale = Mathf.Max(.7f, height / 1080f);
            DrawAura(width, height, tint, (18f + 4f * pulse + 6f * aim) * scale);
        }

        private void BuildContour()
        {
            projected.Sort(ComparePoints);
            contour.Clear();
            foreach (Vector2 point in projected) ExtendContour(point, 0);
            int lower = contour.Count - 1;
            for (int index = projected.Count - 2; index >= 0; index--)
                ExtendContour(projected[index], lower);
        }

        private void ExtendContour(Vector2 point, int floor)
        {
            while (contour.Count >= floor + 2)
            {
                Vector2 before = contour[contour.Count - 2], tail = contour[contour.Count - 1];
                Vector2 a = tail - before, b = point - before;
                if (a.x * b.y - a.y * b.x > 0f) break;
                contour.RemoveAt(contour.Count - 1);
            }
            contour.Add(point);
        }

        private static int ComparePoints(Vector2 a, Vector2 b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);

        // Share the corner bevel between adjacent strips, so the glow stays even at each corner.
        private Vector2 Outward(int i, int count)
        {
            Vector2 previous = (contour[i] - contour[(i + count - 1) % count]).normalized;
            Vector2 next = (contour[(i + 1) % count] - contour[i]).normalized;
            Vector2 tangent = (previous + next).normalized;
            return new Vector2(tangent.y, -tangent.x) / Mathf.Max(.62f, Vector2.Dot(tangent, next));
        }

        private void DrawAura(int width, int height, Color tint, float spread)
        {
            float perimeter = 0f;
            int count = contour.Count - 1;
            for (int i=0; i<count; i++) perimeter += Vector2.Distance(contour[i],contour[i+1]);
            if (perimeter < 8f) return;
            spread = Mathf.Min(spread,perimeter * .09f);
            float u = Mathf.Repeat(transform.position.z * .31f - Time.time * .29f, 1f);
            Vector2 offset = Outward(0,count)*spread;
            GL.Color(tint);
            for (int i=0; i<count; i++)
            {
                Vector2 a = contour[i], b = contour[i+1];
                Vector2 next = Outward((i+1)%count,count)*spread;
                float v = u + Vector2.Distance(a,b) / perimeter;
                Emit(a,offset,u,-.32f,width,height); Emit(a,offset,u,1f,width,height); Emit(b,next,v,1f,width,height);
                Emit(a,offset,u,-.32f,width,height); Emit(b,next,v,1f,width,height); Emit(b,next,v,-.32f,width,height);
                // Two highlights orbit the projected perimeter, not the object's pivot.
                for (int bead=0; bead<4; bead++)
                {
                    float mark = bead * .5f;
                    if (mark < u || mark >= v) continue;
                    float t = (mark-u)/(v-u);
                    Vector2 pos = Vector2.Lerp(a,b,t) + Vector2.Lerp(offset,next,t)*.115f;
                    Glint(pos, spread * (.37f + .075f * aim), width, height);
                }
                u=v;
                offset=next;
            }
        }

        private static void Glint(Vector2 p, float r, int width, int height)
        {
            Vector2 x = Vector2.right*r, y = Vector2.up*r;
            EmitStar(p-x-y,-1,-1,width,height); EmitStar(p-x+y,-1,1,width,height); EmitStar(p+x+y,1,1,width,height);
            EmitStar(p-x-y,-1,-1,width,height); EmitStar(p+x+y,1,1,width,height); EmitStar(p+x-y,1,-1,width,height);
        }

        private static void EmitStar(Vector2 p, float u, float v, int width, int height)
        {
            GL.TexCoord3(u,v,1);
            GL.Vertex3(p.x / width,p.y / height,.5f);
        }

        private static void Emit(Vector2 point, Vector2 offset, float u, float across, int width, int height)
        {
            point += offset * across;
            GL.TexCoord3(u, across, 0f);
            GL.Vertex3(point.x / width, point.y / height, .5f);
        }

        private bool VisibleFrom(LastLightPlayer player)
        {
            if (parts.Count == 0 || !parts[0].renderer) return false;
            Vector3 eye = player.head.position;
            Bounds bounds = parts[0].renderer.bounds;
            for (int part = 1; part < parts.Count; part++)
                if (parts[part].renderer) bounds.Encapsulate(parts[part].renderer.bounds);
            return ClearTo(player, eye, bounds.center) ||
                ClearTo(player, eye, bounds.center + Vector3.up * bounds.extents.y * .78f);
        }

        private bool ClearTo(LastLightPlayer player, Vector3 eye, Vector3 point)
        {
            Vector3 ray = point - eye;
            float distance = ray.magnitude;
            if (distance <= .05f) return true;
            int count = Physics.RaycastNonAlloc(eye, ray / distance, sightHits, distance, ~0,
                QueryTriggerInteraction.Ignore);
            float nearest = distance;
            Transform hit = null;
            for (int index = 0; index < count; index++)
            {
                RaycastHit sample = sightHits[index];
                Transform occupied = sample.collider.transform;
                if (occupied.IsChildOf(player.transform) || sample.distance >= nearest) continue;
                nearest = sample.distance;
                hit = occupied;
            }
            return !hit || hit.IsChildOf(target.transform);
        }
    }
}
