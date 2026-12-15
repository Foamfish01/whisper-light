using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace LastLight
{
    // Clips are sampled only while the encounter is in range.
    internal sealed class LastLightWildRig : MonoBehaviour
    {
        private PlayableGraph graph;
        private SkinnedMeshRenderer[] skins;
        private LastLightHitReaction reaction;
        private Material bell, silk;
        internal bool Load(string path, float span, bool translucent)
        {
            var template = Resources.Load<GameObject>(path + "model");
            var motion = Resources.Load<AnimationClip>(path + "motion");
            if (!template || !motion) return false;
            var model = Instantiate(template, transform);
            skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length == 0) return false;
            var bounds = skins[0].bounds;
            foreach (var skin in skins) bounds.Encapsulate(skin.bounds);
            model.transform.localScale *= span / Mathf.Max(.001f, bounds.size.x, bounds.size.y, bounds.size.z);
            bounds = skins[0].bounds;
            if (translucent)
            {
                var shader = Resources.Load<Shader>("LastLightForestJelly");
                bell = new Material(shader);
                bell.SetFloat("_ChargedSkin",1f);
                bell.SetFloat("_WritesDepth",1f);
                bell.renderQueue = 2450;
                silk = new Material(shader) { mainTexture = Resources.Load<Texture2D>(path+"albedo") };
                silk.SetFloat("_ChargedSkin",1f);
                silk.SetFloat("_WritesDepth",1f);
                silk.renderQueue = 2450;
            }
            foreach (var skin in skins)
            {
                bounds.Encapsulate(skin.bounds);
                skin.shadowCastingMode = translucent ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (!translucent) continue;
                var slots = skin.sharedMaterials;
                for (int i=0;i<slots.Length;i++) slots[i] = slots[i] && slots[i].mainTexture ? silk : bell;
                skin.sharedMaterials = slots;
            }
            model.transform.position += transform.position - bounds.center;
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var clip = AnimationClipPlayable.Create(graph, motion);
            AnimationPlayableOutput.Create(graph,"flight",animator).SetSourcePlayable(clip);
            graph.Play();
            graph.Evaluate(0f);
            reaction = LastLightHitReaction.Bind(model.transform);
            return true;
        }
        internal void Kick(LastLightStrike hit) => reaction.Kick(hit,true,1f);
        internal void Sample(float dt) { if (graph.IsValid()) graph.Evaluate(dt); }
        internal void Tint(Color tint)
        {
            if (!bell) return;
            bell.SetColor("_Tint", tint);
            silk.SetColor("_Tint", Color.Lerp(tint, new Color(1f,.73f,.55f,.88f),.33f));
        }
        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (bell) Destroy(bell);
            if (silk) Destroy(silk);
        }
    }
}