using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    // Vector ornaments for the HUD and the journal. Symbols remain crisp at every chart zoom.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LastLightEngraving : MaskableGraphic
    {
        internal enum Form { Symbol, Pin, Filigree, Wash, Compass, Gem, Reticle, Bearing, Beacon, Focus, Skull }
        protected override void Awake() { base.Awake(); useLegacyMeshGeneration=false; }
        private Form form;
        private AtlasKind symbol;
        private bool highlight;
        internal void Style(Form shape,AtlasKind kind,Color hue,bool selected=false)
        {
            if(form==shape && symbol==kind && color==hue && highlight==selected)return;
            form=shape;symbol=kind;highlight=selected;color=hue;SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r=rectTransform.rect;
            float w=r.width*.5f,h=r.height*.5f;
            Color dark=new Color32(9,26,33,251), tint=color;
            Color dim=tint;dim.a*=.46f;
            Vector2 P(float x,float y)=>new Vector2(x,y);
            void Tri(Vector2 a,Vector2 b,Vector2 c,Color ink)
            {
                int j=vh.currentVertCount;
                vh.AddVert(a,ink,Vector2.zero);vh.AddVert(b,ink,Vector2.zero);vh.AddVert(c,ink,Vector2.zero);
                vh.AddTriangle(j,j+1,j+2);
            }
            void Line(float x,float y,float u,float v,float d,Color ink)
            {
                Vector2 a=P(x,y),b=P(u,v),n=P(y-v,u-x).normalized*(d*.5f);
                Tri(a-n,a+n,b+n,ink);Tri(b+n,b-n,a-n,ink);
            }
            void Gem(float x,float y,float a,float b,Color ink)
            {
                Tri(P(x-a,y),P(x,y+b),P(x+a,y),ink);
                Tri(P(x-a,y),P(x,y-b),P(x+a,y),ink);
            }
            Vector2 Polar(float a,float length)=>P(Mathf.Cos(a),Mathf.Sin(a))*length;
            void Ring(float size,float pen,Color ink,int n)
            {
                for(int i=0;i<n;i++){
                    Vector2 a=Polar(i*Mathf.PI*2/n,size),b=Polar((i+1)*Mathf.PI*2/n,size);
                    Line(a.x,a.y,b.x,b.y,pen,ink);
                }
            }
            if(form==Form.Skull)
            {
                // Cut-out eye sockets and separated teeth remain legible at small sizes.
                for (int i=0;i<16;i++)
                    Tri(P(0,2),P(0,2)+Polar(i*Mathf.PI/8,7.4f),P(0,2)+Polar((i+1)*Mathf.PI/8,7.4f),tint);
                Line(-5,-4,5,-4,3,tint);
                for (int i=-1;i<=1;i++) Line(i*2.8f,-5,i*2.8f,-8.5f,2,tint);
                Gem(-3,1,2.7f,2.6f,dark);Gem(3,1,2.7f,2.6f,dark);
                Tri(P(0,-1),P(1.3f,-3.6f),P(-1.3f,-3.6f),dark);
                return;
            }
            if(form==Form.Wash)
            {
                var top=tint;var low=new Color(.013f,.062f,.088f,tint.a*.96f);
                vh.AddVert(P(-w,-h),low,Vector2.zero);vh.AddVert(P(-w,h),top,Vector2.zero);
                vh.AddVert(P(w,h),top,Vector2.zero);vh.AddVert(P(w,-h),low,Vector2.zero);
                vh.AddTriangle(0,1,2);vh.AddTriangle(2,3,0);return;
            }
            if(form==Form.Filigree)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    float a=side*w;
                    Line(a,0,a*.26f,0,.9f,dim);
                    Line(a*.26f,0,a*.16f,2,.96f,tint);
                    Line(a*.16f,2,7*side,2,.9f,tint);
                    Line(7*side,2,4*side,0,.9f,tint);
                    Gem(a*.32f,0,2,2,tint);Gem(a*.9f,0,1.45f,1.45f,tint);
                }
                Gem(0,0,3.2f,5,tint);Gem(0,0,1.2f,2.5f,dark);return;
            }
            if(form==Form.Compass)
            {
                Ring(h*.65f,.8f,dim,40);Ring(h*.78f,.74f,tint,40);
                for(int j=0;j<8;j++)
                {
                    float a=j*Mathf.PI/4;
                    var tip=Polar(a,j%2==0?h:h*.55f);var l=Polar(a+Mathf.PI*.5f,h*.123f);
                    Tri(Vector2.zero,tip,l,j==2?Color.white:tint);Tri(Vector2.zero,tip,-l,dim);
                }
                Gem(0,0,2,2,dark);return;
            }
            if(form==Form.Gem){Gem(0,0,w,h,tint);Gem(0,0,w*.51f,h*.51f,dark);return;}
            if(form==Form.Focus)
            {
                // Keep the opening at the bottom clear of the stack count.
                for (int a=-1;a<=1;a+=2)
                for (int b=-1;b<=1;b+=2)
                {
                    float x=a*w,y=b*h;
                    Line(x,y,x-13*a,y,3.4f,tint);
                    Line(x,y,x,y-13*b,3.4f,tint);
                    Gem(x,y,3.1f,3.1f,tint);
                    Gem(x,y,1.1f,1.1f,dark);
                    Line(x-13*a,y,x-20*a,y,1.1f,dim);
                    Line(x,y-13*b,x,y-23*b,1.1f,dim);
                }
                return;
            }
            if(form==Form.Bearing)
            {
                // A heading pennant orbits the place glyph when both share the same point.
                Ring(h*.75f,1.25f,tint,36);
                Tri(P(-6,h*.65f),P(6,h*.65f),P(0,h*1.15f),dark);
                Tri(P(-4,h*.7f),P(4,h*.7f),P(0,h*1.03f),tint);return;
            }
            if(form==Form.Beacon)
            {
                Gem(0,0,8,10,dark);Gem(0,0,6,8,tint);Gem(0,0,3,4,dark);
                Gem(0,0,1,2,Color.white);return;
            }
            if(form==Form.Reticle)
            {
                for(int j=0;j<4;j++)
                {
                    var a=Polar(j*Mathf.PI*.5f,w*.5f);var b=a*2;
                    Line(a.x,a.y,b.x,b.y,1.7f,dark);Line(a.x,a.y,b.x,b.y,1,tint);
                }
                Ring(w*.37f,1,tint,4);return;
            }
            float s=Mathf.Min(w,h);
            Color inkColor=tint;
            if(form==Form.Pin)
            {
                float x=s*.88f;
                for(int j=0;j<8;j++)Tri(Vector2.zero,Polar((j+.5f)*Mathf.PI/4,x),Polar((j+1.5f)*Mathf.PI/4,x),dark);
                Ring(x*.95f,2.6f,dark,8);Ring(x*.95f,1.15f,tint,8);
                if(highlight){Ring(s*1.12f,1.5f,Color.white,4);Gem(0,s*1.12f,1.8f,2.5f,tint);}
                s*=.65f;
            }
            void L(float x,float y,float u,float v,float d=.17f)=>Line(s*x,s*y,s*u,s*v,s*d,inkColor);
            void T(float x,float y,float u,float v,float m,float n,Color c)=>Tri(P(x*s,y*s),P(u*s,v*s),P(m*s,n*s),c);
            switch(symbol)
            {
                case AtlasKind.Danger:
                    T(-.88f,.85f,-.8f,-.26f,.0f,-.74f,tint);T(.88f,.85f,.8f,-.26f,0,-.74f,tint);
                    T(-.73f,.12f,0,.43f,.73f,.12f,tint);T(-.8f,.12f,0,-.89f,.8f,.12f,tint);
                    inkColor=dark;L(-.56f,.08f,-.16f,-.15f,.25f);L(.56f,.08f,.16f,-.15f,.25f);break;
                case AtlasKind.Tower:
                    T(-.82f,.38f,0,.92f,.82f,.38f,tint);L(-.74f,-.18f,.74f,-.18f);
                    for(int k=-1;k<=1;k+=2){L(.51f*k,.4f,.51f*k,-.12f);L(.42f*k,-.21f,.58f*k,-.94f,.21f);}
                    L(-.4f,-.18f,.49f,-.85f,.13f);L(.4f,-.18f,-.49f,-.85f,.13f);Gem(0,s*.104f,s*.165f,s*.17f,tint);break;
                case AtlasKind.Refuge:
                    L(-.92f,-.04f,0,.75f,.24f);L(0,.75f,.92f,-.04f,.24f);L(-.58f,.2f,-.58f,-.65f,.22f);
                    L(.58f,.2f,.58f,-.65f,.22f);L(-.68f,-.65f,.68f,-.65f);L(0,-.58f,0,-.07f,.33f);break;
                case AtlasKind.Camp:
                    L(-.79f,-.68f,.24f,.84f);L(.79f,-.68f,-.24f,.84f);L(-.85f,-.65f,.85f,-.65f);
                    T(-.6f,-.58f,.0f,.39f,.0f,-.6f,tint);break;
                case AtlasKind.Letter:
                    L(-.8f,.54f,.8f,.54f);L(-.8f,-.54f,.8f,-.54f);
                    for(int k=-1;k<=1;k+=2){L(.76f*k,.54f,.76f*k,-.54f);L(.76f*k,.45f,0,-.15f);}break;
                case AtlasKind.Bridge:
                    L(-.91f,.15f,.91f,.15f,.29f);for(int k=-1;k<=1;k+=2)L(.62f*k,.61f,.62f*k,-.6f);
                    L(-.82f,-.67f,.82f,-.67f,.13f);break;
                case AtlasKind.Lamp:
                    T(-.59f,-.35f,.18f,.97f,.63f,-.35f,tint);T(-.59f,-.31f,0,-.8f,.63f,-.31f,tint);
                    T(-.18f,-.44f,.05f,.21f,.26f,-.44f,dark);break;
                case AtlasKind.Arrow:
                    T(0,1,-.79f,-.85f,.79f,-.85f,dark);T(0,.75f,-.59f,-.69f,0,-.39f,tint);
                    T(0,.75f,.59f,-.69f,0,-.39f,Color.white);break;
                case AtlasKind.Mark:
                    Ring(s*.71f,s*.135f,tint,4);Gem(0,0,s*.24f,s*.32f,tint);break;
                default:Gem(0,0,s*.31f,s,tint);Gem(0,0,s,s*.32f,tint);break;
            }
        }
    }
}
