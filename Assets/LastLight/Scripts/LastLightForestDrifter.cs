using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LastLight
{
    internal sealed class LastLightForestDrifter : MonoBehaviour
    {
        private Transform viewer;
        private Terrain terrain;
        private Vector3 home;
        private SkinnedMeshRenderer[] skins;
        private bool visible, jellyfish;
        private PlayableGraph graph;
        private float phase, radius, height;
        private bool spirit;
        private float visitAt=-10f;
        private Vector3 visitPoint;

        internal void VisitLamp(Vector3 destination)
        {
            visitPoint=destination;
            visitAt=Time.time;
        }

        internal bool Initialize(GameObject prefab, AnimationClip clip, Material material, Transform observer,
            Terrain ground, float offset, bool isSpirit, float size, Material tentacles = null)
        {
            viewer = observer;
            terrain = ground;
            spirit = isSpirit;
            jellyfish = tentacles;
            phase = offset;
            radius = jellyfish ? 1.65f : spirit ? .76f : 1.15f;
            height = jellyfish ? 2.41f : spirit ? 1.14f : .91f;
            home = transform.position;
            var model = Instantiate(prefab, transform);
            skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length == 0 || !clip) return false;
            Bounds bounds = skins[0].bounds;
            foreach (var skin in skins) bounds.Encapsulate(skin.bounds);
            Vector3 span = bounds.size;
            model.transform.localScale *= size / Mathf.Max(.001f, Mathf.Max(span.x, Mathf.Max(span.y, span.z)));
            bounds = skins[0].bounds;
            foreach (var skin in skins)
            {
                bounds.Encapsulate(skin.bounds);
                var slots = skin.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = tentacles && slots[i] && slots[i].mainTexture ? tentacles : material;
                skin.sharedMaterials = slots;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            model.transform.position += transform.position - bounds.center;
            visible = true;

            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Forest ambient animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var motion = AnimationClipPlayable.Create(graph, clip);
            motion.SetTime(offset % clip.length);
            motion.SetSpeed(jellyfish ? .74 : spirit ? .65 : .9);
            AnimationPlayableOutput.Create(graph, "Forest life", animator).SetSourcePlayable(motion);
            graph.Play();
            graph.Evaluate(0f);
            return true;
        }

        internal void Relocate(Vector3 location, float offset)
        {
            transform.position = home = location;
            phase = offset;
        }

        private void Update()
        {
            if (!viewer || !terrain || !graph.IsValid()) return;
            float range = jellyfish ? 31f : 27f;
            bool near = (viewer.position - home).sqrMagnitude < range * range;
            if (near != visible)
            {
                visible = near;
                foreach (var skin in skins) skin.enabled = near;
            }
            if (!near || Time.deltaTime <= 0f) return;

            float time = Time.time * (jellyfish ? .37f : spirit ? .58f : 1.12f) + phase;
            Vector3 swing = new Vector3(Mathf.Cos(time), 0f, Mathf.Sin(time * 1.17f) * .65f);
            Vector3 point = home + swing * radius;
            point.y = terrain.SampleHeight(point) + terrain.transform.position.y + height +
                Mathf.Sin(time * 1.9f) * (jellyfish ? .24f : spirit ? .16f : .23f);
            float t=(Time.time-visitAt)/2.8f;
            Vector3 before=transform.position;
            if(t>=0f && t<1f)
            {
                float ease=Mathf.SmoothStep(0f,1f,Mathf.Min(t*2.65f,(1f-t)*2.3f));
                var arc=Vector3.Cross(Vector3.up,(home-visitPoint).normalized);
                point=Vector3.Lerp(point,visitPoint,ease)+arc*(.32f*Mathf.Sin(2f*Mathf.PI*t));
                point.y+=.38f*Mathf.Sin(Mathf.PI*t)+.08f*Mathf.Sin(4f*Mathf.PI*t);
                point.y=Mathf.Max(terrain.SampleHeight(point)+terrain.transform.position.y+.72f,point.y);
            }
            else if(!spirit && !jellyfish)
            {
                // Brush past a wild butterfly and it lifts away from the grass.
                var delta=point-viewer.position;
                float lift=Mathf.Clamp01(1f-delta.sqrMagnitude/5.76f);
                point+=new Vector3(delta.x*.24f,.82f,delta.z*.24f)*lift;
            }
            transform.position = point;

            if (!spirit && !jellyfish)
            {
                Vector3 direction = new Vector3(-Mathf.Sin(time), 0f, Mathf.Cos(time * 1.17f) * .76f);
                if(t>=0f && t<1f && (point-before).sqrMagnitude>.00001f)
                    direction=(point-before).normalized;
                if (direction.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 210f * Time.deltaTime);
            }
            graph.Evaluate(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
