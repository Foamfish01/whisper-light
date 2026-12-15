using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    // The visual departs independently. Quest state, drop and respawn references stay on the owner.
    internal sealed class LastLightDeparture : MonoBehaviour
    {
        private const float Duration = .92f;
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private readonly List<Material> surfaces = new List<Material>();
        private readonly List<(Renderer renderer,Material[] original)> parts = new List<(Renderer,Material[])>();
        private float elapsed;
        private Bounds bounds;
        private Color hue;
        private ParticleSystem sparks;
        private int emitted;

        internal static void Fade(Transform model, bool restored, Color edge)
        {
            if (!model) return;
            if (restored || !model.gameObject.activeInHierarchy) { model.gameObject.SetActive(false); return; }
            var fade = model.gameObject.AddComponent<LastLightDeparture>();
            fade.Begin(edge);
        }

        private void Begin(Color edge)
        {
            hue=edge;
            var shader=Resources.Load<Shader>("LastLightUnravel");
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (parts.Count==0) bounds=r.bounds; else bounds.Encapsulate(r.bounds);
                parts.Add((r,r.sharedMaterials));
            }
            if (parts.Count==0) { gameObject.SetActive(false); return; }
            if (shader && shader.isSupported)
            {
                foreach (var part in parts)
                {
                    var replacements=new Material[part.original.Length];
                    for(int i=0;i<replacements.Length;i++)
                    {
                        var source=part.original[i];
                        var m=replacements[i]=new Material(shader);
                        if(source && source.HasProperty("_MainTex"))
                        {
                            m.mainTexture=source.mainTexture;
                            m.mainTextureScale=source.mainTextureScale;
                            m.mainTextureOffset=source.mainTextureOffset;
                        }
                        if(source && source.HasProperty("_Color"))m.SetColor("_Tint",source.color);
                        m.SetVector("_Height",new Vector4(bounds.min.y,1f/Mathf.Max(.1f,bounds.size.y),0,0));
                        m.SetColor("_Edge",edge);
                        surfaces.Add(m);
                    }
                    part.renderer.sharedMaterials=replacements;
                }
            }
            sparks=Cloud(bounds.center);
            LastLightSfx.PlayAt("prism_ember",bounds.center,.42f,.035f);
        }

        private static ParticleSystem Cloud(Vector3 center)
        {
            var ps=LastLightWorldParticles.Create(null,"散入流萤");
            if(!ps)return null;
            ps.transform.position=center;
            var main=ps.main;
            main.maxParticles=96;
            main.gravityModifier=-.024f;
            ps.Play();
            Destroy(ps.gameObject,2.5f);
            return ps;
        }

        internal static void Scatter(Vector3 at, Color hue)
        {
            var ps=Cloud(at);
            if(!ps)return;
            for(int i=0;i<32;i++) Raise(ps,at+Random.insideUnitSphere*.23f,hue);
        }

        private static void Raise(ParticleSystem ps,Vector3 at, Color hue)
        {
            var gold=new Color(1f,.8f,.39f);
            ps.Emit(new ParticleSystem.EmitParams{
                position=at,velocity=Random.insideUnitSphere*.52f+Vector3.up*Random.Range(.28f,1.1f),
                startColor=Color.Lerp(hue,gold,Random.value),startSize=Random.Range(.036f,.108f),
                startLifetime=Random.Range(.52f,1.28f)
            },1);
        }

        private void Update()
        {
            elapsed+=Time.deltaTime;
            float t=Mathf.SmoothStep(0,1,elapsed/Duration);
            foreach(var surface in surfaces) surface.SetFloat(Phase,t);
            while(sparks && emitted<Mathf.RoundToInt(t*75))
            {
                var point=bounds.center+Vector3.Scale(Random.insideUnitSphere,bounds.extents)*.67f;
                point.y=Mathf.Lerp(bounds.min.y,bounds.max.y,emitted++/75f);
                Raise(sparks,point,hue);
            }
            if(t>=1f)gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            foreach(var part in parts)if(part.renderer)part.renderer.sharedMaterials=part.original;
            foreach(var surface in surfaces)if(surface)Destroy(surface);
            parts.Clear();surfaces.Clear();
            Destroy(this);
        }
    }
}
