using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    // Sits on the original 004 rail. Keeping the coordinates in UI units also works in split view.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LastLightRechargeView : MaskableGraphic
    {
        private float amount, phase, strength;
        private Color hue;

        protected override void Awake()
        {
            base.Awake();
            useLegacyMeshGeneration = false;
        }

        internal void Refresh(LastLightPlayer player)
        {
            strength = player.RechargePulse;
            enabled = strength > .001f;
            if (!enabled) return;
            amount = player.LightEnergy / player.MaxLight;
            hue = player.RechargeCool ? new Color(.28f,.85f,1f) : new Color(1f,.77f,.32f);
            phase = Mathf.Repeat(phase + Time.deltaTime * (.67f + player.RechargePerSecond*.052f), 1f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float extent = r.width * amount;
            float tip = r.xMin + extent;
            if (extent < .2f) return;
            float wave = .5f - .5f*Mathf.Cos(phase*Mathf.PI*2f);
            float sweep = r.xMin + extent * phase;
            // A pair of smooth bands travel inside the fill, then flare at its actual leading edge.
            for (int i=0; i<=48; i++)
            {
                float x = r.xMin + extent*i/48f;
                float a = (x-sweep)/16f, b = (tip-x)/12f;
                float light = Mathf.Exp(-a*a) + Mathf.Exp(-b*b)*(.58f+.35f*wave);
                Color outer = hue;
                outer.a = strength * (.16f + light*.46f);
                Color inner = Color.Lerp(hue, Color.white, light);
                inner.a = strength * (.42f + .58f*Mathf.Clamp01(light));
                int n = vh.currentVertCount;
                Vertex(vh,x,-10f,Color.clear); Vertex(vh,x,-4f,outer); Vertex(vh,x,0f,inner);
                Vertex(vh,x,4f,outer); Vertex(vh,x,10f,Color.clear);
                if (i==0) continue;
                for(int j=n; j<n+4; j++)
                {
                    vh.AddTriangle(j-5,j-4,j);
                    vh.AddTriangle(j,j-4,j+1);
                }
            }
            Star(vh,sweep,0f,5f+wave*3f,strength);
            Star(vh,tip,0f,10f+wave*3f,strength);
            for (int i=0;i<5;i++)
            {
                float t=Mathf.Repeat(phase+i*.2f,1f);
                float alpha=strength*Mathf.Sin(t*Mathf.PI);
                Star(vh,tip-Mathf.Min(42f,extent)*(1-t), (i%2==0?1:-1)*(3f+8f*(1-t)), 1.4f+1.7f*t,alpha);
            }
        }

        private static void Vertex(VertexHelper vh, float x, float y, Color tint) =>
            vh.AddVert(new Vector3(x,y),tint,Vector2.zero);

        private void Star(VertexHelper vh,float x,float y,float size,float alpha)
        {
            int c=vh.currentVertCount;
            Vertex(vh,x,y,new Color(1f,1f,1f,alpha));
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;
                float r=(i%2==0 ? 1f : .25f)*size;
                Color tint=Color.Lerp(hue,Color.white,.45f);
                tint.a=alpha*(i%2==0?.14f:.98f);
                Vertex(vh,x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r*1.42f,tint);
            }
            for(int i=0;i<8;i++) vh.AddTriangle(c,c+1+i,c+1+(i+1)%8);
        }
    }
}
