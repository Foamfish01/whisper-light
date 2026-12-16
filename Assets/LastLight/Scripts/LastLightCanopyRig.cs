using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LastLight
{
    // A small manual graph per pooled creature; static plants and perches stay out of the model.
    internal sealed class LastLightCanopyRig : MonoBehaviour
    {
        private PlayableGraph graph;
        private AnimationMixerPlayable blend;
        private AnimationClipPlayable[] clips;
        private Material[] paints;
        private Transform anchor;
        private Transform model;
        private float clock;
        internal void Load(string key)
        {
            bool birdOfFire=key=="Dawn", rock=key=="Rune", frost=key=="Frost";
            bool wild=birdOfFire||rock||frost;
            string folder=(wild?"LastLightDusk/":"LastLightGrove/")+key+"/";
            model=Instantiate(Resources.Load<GameObject>(folder+"model"),transform).transform;
            bool spirit=key=="Drift", bird=key=="Bird";
            model.localScale*=birdOfFire?.39f:rock?.155f:frost?.00067f:spirit?.61f:bird?.224f:1.28f;
            if(rock)model.localPosition=new Vector3(-.03f,.08f,-.11f);
            if(frost){
                model.localRotation=Quaternion.Euler(0,180,0)*model.localRotation;
                model.localPosition=new Vector3(0,-.56f,.06f);
            }
            if(spirit)model.localPosition=new Vector3(-.06f,-.75f,.15f);
            if(bird)model.localRotation=Quaternion.Euler(0,90,0)*model.localRotation;
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if(birdOfFire)anchor=skins[0].bones[1];
            paints=new Material[skins.Length];
            int index=0;
            foreach(var skin in skins){
                skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if(!skin.sharedMaterial.mainTexture)continue;
                var paint=skin.sharedMaterial;
                var lightSkin=paints[index++]=new Material(Resources.Load<Shader>("LastLightMoonlit")){mainTexture=paint.mainTexture};
                lightSkin.SetColor("_Edge",spirit?new Color(.23f,.87f,.7f):bird?new Color(.67f,.42f,.08f):new Color(.17f,.12f,.061f));
                if(spirit)lightSkin.SetColor("_Color",new Color(.235f,.45f,.53f));
                lightSkin.SetFloat("_Aura",spirit?.31f:.03f);
                lightSkin.SetFloat("_Smooth",spirit?.46f:.23f);
                if(paint.GetTexture("_BumpMap"))lightSkin.SetTexture("_BumpMap",paint.GetTexture("_BumpMap"));
                if(wild){
                    lightSkin.SetColor("_Edge",birdOfFire?new Color(1,.38f,.06f):rock?new Color(.62f,.98f,.34f):new Color(.12f,.7f,1));
                    lightSkin.SetFloat("_Aura",.21f);
                    if(birdOfFire)lightSkin.SetFloat("_Cutoff",.34f);
                    if(paint.HasProperty("_EmissionMap") && paint.GetTexture("_EmissionMap"))
                        lightSkin.SetTexture("_EmissionMap",paint.GetTexture("_EmissionMap"));
                }
                skin.sharedMaterial=lightSkin;
            }
            var animator=model.GetComponent<Animator>();
            if(!animator)animator=model.gameObject.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("Woodland "+key);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            clips=new AnimationClipPlayable[rock?3:wild?1:spirit?4:2];
            string[] names={"rest","move","strike","depart"};
            blend=AnimationMixerPlayable.Create(graph,clips.Length);
            for(int i=0;i<clips.Length;i++){
                clips[i]=AnimationClipPlayable.Create(graph,Resources.Load<AnimationClip>(folder+names[i]));
                graph.Connect(clips[i],0,blend,i);
                blend.SetInputWeight(i,i==0?1:0);
            }
            AnimationPlayableOutput.Create(graph,key,animator).SetSourcePlayable(blend);
            graph.Play();
            clock=Random.value*3;
            Pose(0,0,0);
        }

        internal void Pose(int mode,float progress,float elapsed)
        {
            clock+=elapsed;
            if(mode>=clips.Length)mode=0;
            for(int i=0;i<clips.Length;i++)
            {
                float next=Mathf.Lerp(blend.GetInputWeight(i),i==mode?1f:0f,elapsed<=0?1f:1-Mathf.Exp(-elapsed*15));
                blend.SetInputWeight(i,next);
                if(next<.0001f)continue;
                float length=clips[i].GetAnimationClip().length;
                clips[i].SetTime(i<2?Mathf.Repeat(clock,length):length*Mathf.Clamp01(progress));
            }
            graph.Evaluate(0);
            if(anchor)model.position+=transform.position-anchor.position;
        }
        internal void Signal(float charge,float exposed,float hit,float fade)
        {
            foreach(var lightSkin in paints)if(lightSkin)lightSkin.SetVector("_State",new Vector4(charge,exposed,hit,fade));
        }

        private void OnDestroy()
        {
            if(graph.IsValid())graph.Destroy();
            if(paints!=null)foreach(var skin in paints)if(skin)Destroy(skin);
        }
    }
}
