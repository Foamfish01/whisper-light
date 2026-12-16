using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastLight
{
    // One dynamic draw for world-space magic. No cameras, temporary render targets or per-mote objects.
    internal sealed class LastLightPrism
    {
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly List<Vector3> vertices = new List<Vector3>(4096);
        private readonly List<Vector3> uv = new List<Vector3>(4096);
        private readonly List<Color> colors = new List<Color>(4096);
        private readonly List<int> triangles = new List<int>(6144);
        private Vector3 eye, right, up;
        private float time;
        private static readonly Color Honey = new Color(1f,.42f,.045f);
        private static readonly Color Ice = new Color(.05f,.84f,1f);
        private static readonly Color Rose = new Color(1f,.17f,.37f);
        private static readonly Color Iris = new Color(.44f,.26f,1f);
        private const float Tau = Mathf.PI * 2f;

        internal LastLightPrism()
        {
            var go = new GameObject("折光 · 星轨");
            mesh = new Mesh { name = "星轨" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("LastLightPrism"));
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void Dispose()
        {
            if (renderer) Object.Destroy(renderer.gameObject);
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }

        internal void Begin(Transform view, float clock)
        {
            eye = view.position; right = view.right; up = view.up; time = clock;
            vertices.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
        }

        internal void End()
        {
            renderer.enabled = vertices.Count != 0;
            if (!renderer.enabled) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0, true);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float alpha, float mode)
        {
            if (alpha < .003f) return;
            int k = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uv.Add(new Vector3(-1,-1,mode)); uv.Add(new Vector3(-1,1,mode));
            uv.Add(new Vector3(1,1,mode)); uv.Add(new Vector3(1,-1,mode));
            color.a = alpha;
            for(int i=0;i<4;i++) colors.Add(color);
            triangles.Add(k); triangles.Add(k+1); triangles.Add(k+2);
            triangles.Add(k); triangles.Add(k+2); triangles.Add(k+3);
        }

        private Vector3 Axis(float angle) => right*Mathf.Cos(angle) + up*Mathf.Sin(angle);

        private void Star(Vector3 p, float size, Color color, float alpha, float angle=0f, float ratio=1f, bool halo=false)
        {
            Vector3 x = Axis(angle)*size*ratio, y = Axis(angle+Tau*.25f)*size;
            Quad(p-x-y,p-x+y,p+x+y,p+x-y,color,alpha,halo ? 2f : 1f);
        }

        private void Stroke(Vector3 a, Vector3 b, float wa, float wb, Color tint, float alpha)
        {
            Vector3 side = Vector3.Cross(b-a, a-eye).normalized;
            Quad(a-side*wa, a+side*wa, b+side*wb, b-side*wb, tint, alpha, 0f);
        }

        private void Arc(Vector3 center, Vector3 x, Vector3 y, float radius, float phase,
            float length, float width, Color tint, float alpha, int segments=24)
        {
            Vector3 last = default;
            float w=0;
            for(int i=0;i<=segments;i++)
            {
                float t = i/(float)segments, a = phase+t*length;
                Vector3 next = center + (x*Mathf.Cos(a)+y*Mathf.Sin(a))*radius;
                float half = width*Mathf.Sin(t*Mathf.PI);
                if(i!=0) Stroke(last,next,w,half,tint,alpha);
                last=next; w=half;
            }
        }

        // Gold primaries with cooler, trailing barbs. All feathers share one dynamic mesh.
        internal void SolarWings(Vector3 p,Vector3 side,Vector3 forward,float clock,int phase,bool open,float end)
        {
            float fade=end<0?1:1-Mathf.SmoothStep(0,1,Mathf.Clamp01(end/3.7f));
            var gold=new Color(1,.75f,.28f);
            float beat=Mathf.Sin(clock*4.6f);
            Star(p,open?2.4f:1.7f,Honey,.37f*fade,0,1,true);
            if(open){
                Star(p,1.08f,gold,1,.78f);
                Arc(p,right,up,1.55f,clock,5.9f,.028f,gold,.87f,44);
            }
            for(int sign=-1;sign<=1;sign+=2)
            for(int j=0;j<5;j++){
                float s=1-j*.135f;
                Vector3 root=p+side*sign*(.68f+2.35f*s)+Vector3.up*(.37f+beat*.5f*s)-forward*.38f;
                Vector3 prev=root;
                for(int k=1;k<=10;k++){
                    float u=k*.1f;
                    Vector3 tip=root-forward*(u*(1.85f+1.5f*s))+
                        side*sign*(u*s*(phase*.23f+.6f))+Vector3.up*(u*(s*1.7f-.9f)+u*.36f*Mathf.Sin(clock*4+j-u*6));
                    Stroke(prev,tip,.052f*(1-u+.1f),.049f*(1-u),j%2==0?Honey:gold,.65f*fade);
                    prev=tip;
                }
                Star(prev,.14f+.09f*s,gold,.9f*fade,clock*.5f+j,.46f);
            }
            int count=end<0?28:128;
            for(int i=0;i<count;i++){
                float u=Mathf.Repeat(clock*.34f+i*.618f,1);
                float a=i*2.4f+u*2+clock*.54f;
                Vector3 dir=side*Mathf.Cos(a)+forward*Mathf.Sin(a);
                Vector3 q=p+dir*(1.38f+u*2.5f)+Vector3.up*(u*3-1.5f);
                if(end>=0)q+=dir*(end*(2+i%8))+Vector3.up*end*(i%11-4);
                Star(q,.08f+.11f*u,i%4==0?gold:Honey,Mathf.Sin(u*Mathf.PI)*fade,a,.48f);
            }
        }
        internal void SunReturn(Vector3 p,float age)
        {
            var pearl=new Color(1,.81f,.47f);
            for(int i=0;i<5;i++){
                float u=Mathf.Clamp01((age-i*.43f)/4.9f);
                float a=2.4f*i+1.6f*u;
                if(u<=0||u>=1)continue;
                var c=p+Vector3.up*(1+i*1.7f+u*7f);
                for(int j=0;j<4;j++)
                    Arc(c,Vector3.right,Vector3.forward,1+u*u*72,a+j*Tau*.25f,1.5f,.085f+u*.14f,
                        i%2==0?pearl:Honey,(1-u)*.78f,36);
            }
            if(age>9)return;
            for(int j=0;j<156;j++){
                float u=Mathf.Clamp01((age-.023f*j)/5.15f);
                if(u<=0||u>=1)continue;
                float a=2.4f*j+u*2.85f;
                Vector3 direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var h=p+direction*((7+j%21)*u)+Vector3.up*(2+u*(15+j%23));
                Star(h,.24f+.045f*(j%6),pearl,.93f*Mathf.Sin(u*Mathf.PI),a,.37f);
                Stroke(h,h-Vector3.up*(1.55f*u)-direction*(.8f*u),.034f,.002f,Honey,.62f*(1-u));
            }
        }

        internal void Focus(Vector3 center, Vector3 lamp, float charge, bool reflected)
        {
            Color fire = reflected ? Ice : Honey, edge = reflected ? Iris : Ice;
            float radius = .18f-.069f*charge;
            float strength = Mathf.SmoothStep(0,1,charge*3f);
            for(int i=0;i<4;i++)
            {
                float a = Tau*i/4 + time*.56f;
                Arc(center,right,up,radius,a,Tau*.225f,.008f,fire,strength);
                Arc(center,right,up,radius*1.14f,-a,Tau*.16f,.004f,edge,strength*.86f);
                Star(center+Axis(a)*radius,.012f+.019f*charge,fire,strength,a);
                if(charge>=1f) Star(center+Axis(a+Tau*.125f)*radius*.79f,.014f,edge,.91f);
            }
            // Spirals converge on the moving glass rather than on the HUD.
            for(int i=0;i<3;i++)
            {
                Color tint = i == 1 ? edge : fire;
                float a = time*3.7f + Tau*i/3;
                float r = .19f - .057f*charge;
                Arc(lamp,right,up,r,a,1.9f,.007f,tint,strength*.9f,20);
                Star(lamp+Axis(a+1.8f)*r,.029f,tint,strength,a);
            }
            for(int i=0;i<14;i++)
            {
                float t=Mathf.Repeat(time*1.25f+i*.618f,1);
                Vector3 mote=center+Axis(i*2.4f+t*t)*radius*(2.7f-1.93f*t);
                Star(mote,.004f+.006f*t,i%3==0?edge:fire,strength*Mathf.Sin(t*Mathf.PI),t,.6f);
            }
        }

        internal void Shot(Vector3 from, Vector3 to, Vector3 normal, float age, float flight, bool full, bool reflected, bool hit)
        {
            Color fire = reflected ? Ice : Honey, split = reflected ? Iris : Rose;
            float distance = Vector3.Distance(eye,to);
            float life=full?.38f:.26f;
            float scale=Mathf.Min(full?1f:.55f, distance*.155f);
            if(age<life)
            {
                float f=age/life, fade=1-f*f;
                float front=Mathf.Clamp01(age/flight);
                for(int k=0;k<(full?4:2);k++)
                {
                    Color ink=k==0?fire:k==1?split:k==2?Ice:Honey;
                    Vector3 prev=from;
                    float w=0;
                    for(int i=0;i<=36;i++)
                    {
                        float t=i/36f, u=Mathf.Lerp(f*f*f*.86f,front*front,t*t);
                        // A helix opens out beside the hand and closes precisely on the ray hit.
                        float curve=Mathf.Sin(Mathf.PI*u);
                        float angle=k*2.094f+u*7.6f-f*3.8f;
                        Vector3 next=Vector3.Lerp(from,to,u)+Axis(angle)*scale*curve*(k==0?.036f:.27f);
                        float width=(k==0?.077f:.034f)*scale* Mathf.Sin(t*2.91f);
                        if(i!=0) Stroke(prev,next,w,width,ink,fade*(k==0?1f:.84f));
                        if(i%7==3 && k>0) Star(next,.042f*scale,ink,fade,angle);
                        w=width; prev=next;
                    }
                }
            }
            age -= flight;
            if(!hit || age<0f || age>.74f) return;
            float uLife=Mathf.Clamp01(age/.74f);
            float wave=1-Mathf.Pow(1-uLife,4f);
            float intensity=1-Mathf.SmoothStep(0,1,uLife);
            Vector3 root=to+normal*(.065f+.13f*wave)*scale;
            Star(root,1.36f*scale,fire,.78f*intensity,0,1,true);
            Star(root,.56f*scale*intensity,fire,intensity,.18f,1.45f);
            Star(root,.37f*scale*intensity,Ice,intensity,-.61f);
            Vector3 x=Vector3.Cross(normal,Mathf.Abs(normal.y)>.92f?Vector3.forward:Vector3.up).normalized;
            Vector3 y=Vector3.Cross(x,normal);
            for(int k=0;k<3;k++)
            {
                Arc(root,x,y,scale*wave*1.22f,k*Tau/3+age*2,1.99f,.046f,fire,intensity);
                Arc(root,x,y,scale*wave*1.33f,k*Tau/3-age*2,1.6f,.024f,Ice,intensity);
            }
            if(full)
            {
                for(int j=0;j<8;j++)
                {
                    float a=j*Tau/8f+.32f;
                    Vector3 tip=Axis(a)*scale*(j%2==0?1.2f:.74f)*wave;
                    Stroke(root+tip*.19f,root+tip,.055f*scale*intensity,0,j%2==0?fire:split,intensity);
                    Star(root+tip,.077f*scale*intensity,j%2==0?fire:Ice,intensity,a);
                }
            }
            for(int i=0;i<(full?32:15);i++)
            {
                float a=i*2.39996f;
                float h=.16f+.88f*Mathf.Repeat(i*.37f,1);
                Vector3 axis=(x*Mathf.Cos(a)+y*Mathf.Sin(a))*(.35f+.87f*h)+normal*(1.25f-h*.82f);
                Vector3 p=root+(axis*wave-Vector3.up*(uLife*uLife*.47f))*scale;
                Color color=i%4==0?Ice:i%4==1?split:fire;
                Stroke(p-axis*scale*.32f*intensity,p,0,.033f*scale*h,color,intensity);
                Star(p,scale*(.040f+.08f*h)*intensity,color,intensity,a,.65f);
            }
        }

        internal void Ember(Vector3 p, float age, float fade, bool reflected)
        {
            Color gold=reflected?Ice:Honey, blue=reflected?Iris:Ice;
            float s=Mathf.SmoothStep(0,1,age*3f)*fade;
            Vector3 core=p+Vector3.up*(.39f+.045f*Mathf.Sin(time*3.8f));
            Star(core,.82f,gold,.65f*s,0,1,true);
            Star(core,.22f,gold,s,0,.66f);
            Star(core,.125f,blue,s,.78f);
            for(int i=0;i<2;i++)
            {
                float a=(i==0?1:-1)*.56f;
                Vector3 x=Axis(a), y=Axis(a+Tau*.25f)*.34f+Vector3.Cross(right,up)*.94f;
                Arc(core,x,y,.41f,time*2.4f+i*3f,5.5f,.018f,i==0?blue:gold,s,48);
                Star(core+.41f*(x*Mathf.Cos(time*2.4f+i*3f)+y*Mathf.Sin(time*2.4f+i*3f)),.057f,gold,s);
            }
            for(int i=0;i<21;i++)
            {
                float t=Mathf.Repeat(i*.61f+time*(.35f+i*.011f),1);
                Vector3 mote=p+Quaternion.Euler(0,i*137f+time*40f,0)*Vector3.forward*(.23f+.56f*(1-t))+Vector3.up*t*1.28f;
                Star(mote,.03f+.033f*Mathf.Sin(t*Mathf.PI),i%3==1?blue:gold,s*Mathf.Sin(t*Mathf.PI),0,.6f);
            }
        }

        internal void Guard(Vector3 center, float remaining, float sinceBlock)
        {
            bool blocked = sinceBlock < .49f;
            float fade = blocked ? 1 - sinceBlock/.49f : Mathf.Clamp01(remaining*6f);
            float size = blocked ? .50f+.43f*(1-fade) : .51f*Mathf.SmoothStep(.7f,1f,(1.05f-remaining)*6f);
            for(int i=0;i<8;i++)
            {
                float a = i*Tau/8 + time*.25f;
                Vector3 p = center + Axis(a)*size;
                Arc(center,right,up,size,a,.74f,.019f,Ice,fade*.84f,14);
                Stroke(p,center+Axis(a+Tau*.25f)*size,.005f,.001f,Ice,fade*.55f);
                Star(p,.045f,blocked?Honey:Ice,fade,a);
                if(blocked) Star(p+Axis(a+.27f)*.13f,.093f*fade,Ice,fade,a);
            }
        }

        // Dew rises from the clearing and condenses around a small star. A warm edge
        // appears while the lantern is drawing light. Keep the effect out of the near plane.
        internal void DewSpring(Vector3 center, bool flowing)
        {
            float distance=(center-eye).magnitude;
            float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1.38f,distance)) *
                        Mathf.Clamp01((19f-distance)*.24f);
            if(alpha<=0)return;
            float beat=.5f+.5f*Mathf.Sin(time*2.5f);
            float phase=time*.92f;
            var middle=center+Vector3.up*(beat*.14f);
            var gold=new Color(1,.69f,.24f);
            var pearl=new Color(.68f,.99f,1f);
            Star(middle,.31f+beat*.09f,Ice,alpha*.43f,0,1,true);
            Star(middle,.16f,pearl,alpha*.92f,.13f*Mathf.Sin(phase),.54f);
            Star(middle,.053f,Color.white,alpha,.77f);
            for(int i=0;i<16;i++)
            {
                float u=Mathf.Repeat(i*.38197f+time*(flowing?.49f:.26f),1f);
                float spin=i*2.4f+phase+u*1.7f;
                float radius=(1f-u)*(.45f+.13f*Mathf.Sin(i*3.1f))+.055f;
                var p=middle+new Vector3(radius*Mathf.Cos(spin),-.74f+u*.97f,radius*Mathf.Sin(spin));
                Color color=flowing && i%2==0?gold:Color.Lerp(Ice,pearl,u);
                float strength=Mathf.Sin(Mathf.PI*u)*alpha;
                Star(p,.075f,color,strength*.35f,0,1,true);
                Star(p,.032f,color,strength,spin,.67f);
            }
        }

        internal void PostMotes(Vector3 center,bool enemy,int seed)
        {
            Color tint=enemy?Iris:Honey;
            float phase=time*(enemy?1.58f:.9f)+seed*4.8f;
            float radius=enemy?.44f:.28f;
            for(int i=0;i<6;i++)
            {
                float a=phase+i*Tau/6f;
                float height=Mathf.Sin(a*1.9f+seed)*.155f;
                var point=center+new Vector3(radius*Mathf.Cos(a),height+.12f,radius*Mathf.Sin(a));
                float pulse=.63f+.35f*Mathf.Sin(a*3+time*.8f);
                Star(point,.113f,tint,pulse*.37f,0,1,true);
                Star(point,.044f,tint,pulse,a);
            }
            if(!enemy)Star(center+Vector3.up*(.32f+.09f*Mathf.Sin(phase*2)),.096f,Honey,.96f,0,.6f);
        }

        internal void PostFlight(Vector3 a,Vector3 b,float t,bool draining)
        {
            var tint=draining ? Rose : Honey;
            var alt=draining ? Iris : Ice;
            var side=Vector3.Cross(Vector3.up,(b-a).normalized);
            float height=Mathf.Min(3.5f,.64f+(a-b).magnitude*.24f);
            Vector3 previous=default;
            for(int i=0;i<14;i++)
            {
                float u=Mathf.Clamp01(t-i*.0175f);
                float bend=Mathf.Sin(u*Mathf.PI);
                Vector3 p=Vector3.Lerp(a,b,u)+bend*(Vector3.up*height+side*(Mathf.Sin(u*Tau)*.42f));
                float w=1-i/14f;
                if(i==0) {
                    Star(p,.32f,tint,.5f,0,1,true);
                    Star(p,.125f,alt,.94f,time*1.7f);
                }
                else if(u>0f)
                {
                    Stroke(previous,p,.029f*w,.021f*w,tint,.89f*w);
                    if(i%2==1)Star(p+side*(Mathf.Sin(i+time*6f)*.12f),.048f*w,alt,w,time+i);
                }
                previous=p;
            }
        }

        internal void PostChord(Vector3 p,Color tone,float t,bool inward)
        {
            float q=inward?1-t:t;
            float r=.19f+.75f*q;
            float alpha=1-Mathf.SmoothStep(0,1,q);
            Vector3 x=Vector3.right, z=new Vector3(0,.34f,.94f);
            Star(p,.76f,tone,.54f*alpha,0,1,true);
            Star(p,.26f,tone,.82f*alpha,time*.95f);
            for(int i=0;i<3;i++)
                Arc(p,x,z,r,i*Tau/3f+time*1.6f,1.74f,.034f,tone,.85f*alpha,11);
            for(int j=0;j<9;j++) {
                float s=j*Tau/9+time*.75f;
                var point=p+(x*Mathf.Cos(s)+z*Mathf.Sin(s))*r+Vector3.up*(q*(.42f+.21f*Mathf.Cos(j*3)));
                Star(point,(j%3==0?.098f:.054f)*alpha,tone,alpha,s);
            }
        }

        internal void Link(Vector3 start, Vector3 end, bool connected)
        {
            Color tint = connected ? Ice : Honey;
            Stroke(start,end,.038f,.038f,tint,.88f);
            Star(start,.26f,tint,.83f,0,1,true);
            Star(start,.135f,tint,.88f,time*.44f);
            if(connected)
            {
                Vector3 axis=(end-start).normalized;
                Vector3 x=Vector3.Cross(axis,Vector3.up).normalized;
                Vector3 y=Vector3.Cross(x,axis);
                Arc(start,x,y,.232f,time*2f,2.96f,.024f,Ice,.98f);
                Arc(start,x,y,.232f,time*2f+Mathf.PI,2.96f,.024f,Honey,.98f);
            }
            for(int i=0;i<5;i++)
            {
                float t=Mathf.Repeat(time*.45f+i*.2f,1f);
                Star(Vector3.Lerp(start,end,t),.075f,tint,Mathf.Sin(t*Mathf.PI),time,.64f);
            }
        }

        internal void Cross(Vector3 center, float age)
        {
            float t=Mathf.Clamp01(age/.65f), fade=1f-t;
            for(int i=0;i<20;i++)
            {
                float a=i*Tau/20+t*.26f;
                Vector3 to = center+Axis(a)*(.61f+.64f*t);
                Stroke(to-Axis(a)*.32f*fade,to,0,.022f,i%2==0?Honey:Ice,fade);
                Star(to,.048f,i%2==0?Honey:Ice,fade,a);
            }
        }
    }
}
