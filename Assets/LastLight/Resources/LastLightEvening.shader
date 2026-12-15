Shader "Hidden/LastLight/Evening"
{
    Properties { [PerRendererData] _MainTex ("Paper",2D)="white"{} }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Out { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 vertexColor:COLOR; };
            Out vert(float4 vertex:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            { Out o;o.pos=UnityObjectToClipPos(vertex);o.uv=uv;o.vertexColor=color;return o; }
            float _Clock;
            float seed(float p){return frac(sin(fmod(p+17,1107)*53.073)*18743.47);}
            float hash(float2 p){return seed(dot(p,float2(1,113)));}
            float hill(float q)
            {
                float x=floor(q);float f=frac(q);f=f*f*(3-2*f);
                return lerp(seed(x),seed(x+1),f);
            }
            float ridge(float x){return .62*hill(x)+.24*hill(x*2.45)+.1*hill(x*6.17)+.04*hill(x*19.41);}
            float fir(float2 p,float f,float height,float waves)
            {
                float u=p.x*f;
                float n=floor(u);
                float h=height*(.29+.71*seed(n+172));
                float y=p.y/h;
                float x=abs(frac(u)-.5+waves*y+.15*(seed(n)-.5));
                float w=(1-y)*(.23+.19*frac(y*7))*(.85+.3*hill(y*86+n*3));
                return (1-smoothstep(w-.015,w+.015,x))*step(.0,y)*step(y,1);
            }
            float box(float2 p,float x,float y,float w,float h)
            {
                float2 d=abs(p-float2(x,y))-float2(w,h);
                return 1-smoothstep(-.0011,.0011,max(d.x,d.y));
            }
            float beam(float2 p,float2 a,float2 b,float w)
            {
                float2 d=b-a;float2 v=p-a;
                return 1-smoothstep(w-.0008,w+.0008,length(v-d*saturate(dot(d,v)/dot(d,d))));
            }
            half4 frag(Out i):SV_Target
            {
                float2 p=i.uv*float2(1.89,1);
                float time=_Clock;
                float3 night=float3(.02,.068,.112);
                float3 horizon=float3(.88,.575,.316);
                float3 c=lerp(horizon,float3(.061,.207,.296),smoothstep(.31,.81,p.y));
                c=lerp(c,night,smoothstep(.69,1.12,p.y));
                float2 moon=p-float2(1.361,.628);
                float rm=length(moon);
                c+=float3(.355,.19,.055)*exp(-rm*4);
                float dust=hill(moon.x*25+hill(moon.y*19)*1.3)+.35*hill(moon.y*46+hill(moon.x*58));
                float3 porcelain=lerp(float3(1,.96,.83),float3(1,.812,.525),smoothstep(.02,.18,rm));
                c=lerp(c,porcelain-float3(.06,.08,.067)*dust,1-smoothstep(.148,.150,rm));
                c+=float3(.29,.212,.101)*(1-smoothstep(.0,.0015,abs(rm-.177)));
                float2 s=p*35;
                float key=hash(floor(s));
                float tw=.6+.4*sin(_Clock*.96+key*500);
                float2 star=frac(s)-.17-.65*float2(frac(key*47),frac(key*37));
                c+=step(.77,key)*tw*(1-smoothstep(.01,.075,length(star)))*smoothstep(.63,.88,p.y);
                float h=p.y+hill(p.x*3+time*.007)*.065;
                float mist=hill(h*57+hill(p.x*7+time*.005)*.37);
                c=lerp(c,float3(1,.849,.65),mist*.21*smoothstep(.10,.0,abs(h-.632)));
                float a=.22+ridge(p.x*4+16)*.282;
                float b=.106+ridge(p.x*4.7-8)*.262;
                c=lerp(c,float3(.24,.421,.446)+.092*mist,1-smoothstep(a-.001,a+.001,p.y));
                c+=float3(.61,.41,.235)*.46*exp(-abs(p.y-b-.03)*11);
                c=lerp(c,float3(.094,.282,.331),max(1-smoothstep(b-.001,b+.001,p.y),fir(float2(p.x,p.y-b+.004),117,.044,0)));
                c+=float3(.24,.38,.34)*(.65+.35*hill(p.x*4+time*.01))*exp(-abs(p.y-.17)*9);
                float2 l=p-float2(1.37,.555);
                float z=abs(l.x);
                float structure=max(box(l,0,-.036,.103,.006),box(l,0,-.047,.092,.004));
                structure=max(structure,box(l,0,.005,.074,.039));
                structure=max(structure,box(l,0,.042,.095,.004));
                structure=max(structure,step(.044,l.y)*(1-smoothstep(.098,.101,z+2.6*(l.y-.044))));
                structure=max(structure,box(l,0,.091,.002,.021));
                structure=max(structure,box(l,0,.114,.004,.004));
                float2 side=float2(z,l.y);
                structure=max(structure,beam(side,float2(.062,-.039),float2(.089,-.312),.005));
                structure=max(structure,beam(side,float2(.098,-.009),float2(.098,-.036),.002));
                structure=max(structure,box(l,0,-.012,.099,.0013));
                for(int k=0;k<3;k++)
                {
                    float yy=-.05-k*.084;
                    structure=max(structure,beam(l,float2(-.062-k*.008,yy),float2(.070+k*.008,yy-.084),.003));
                    structure=max(structure,beam(l,float2(.062+k*.008,yy),float2(-.070-k*.008,yy-.084),.003));
                    structure=max(structure,box(l,0,yy,.065+k*.008,.002));
                }
                c=lerp(c,float3(.042,.106,.138),structure);
                float panes=box(l,0,.01,.067,.021)*(1-step(.416,abs(frac(l.x*36+.5)-.5)));
                c=lerp(c,lerp(float3(1,.59,.174),float3(1,.955,.7),exp(-z*48)),panes);
                float glow=exp(-length(l-float2(.0,.01))*15);
                float ray=1-smoothstep(.004+z*.032,.015+z*.14,abs(l.y-.012-l.x*.067*sin(time*.44)));
                c+=float3(1,.68,.30)*(glow*.92+.31*ray*exp(-z*2.4)*(.7+.3*sin(time*.64)));
                float fg=.246-.49*abs(p.x-1.39)+ridge(p.x*6.7)*.076;
                float trees=fir(float2(p.x,p.y-fg+.01),37,.152,.03*sin(time));
                float shade=max(1-smoothstep(fg-.001,fg+.001,p.y),trees*smoothstep(.1,.18,z));
                c=lerp(c,float3(.028,.115,.137),shade);
                float near=.08+ridge(p.x*8)*.068+.32*smoothstep(1.57,2,p.x);
                c=lerp(c,night,max(1-step(near,p.y),fir(float2(p.x,p.y-near+.04),12,.33,.03*sin(time*.74))));
                float2 spot=p*float2(13,12)+float2(.05*sin(time*.4+floor(p.y*12)),.11*cos(time*.25+p.x*15));
                float spark=hash(floor(spot));
                float ds=length(frac(spot)-float2(.2+.56*spark,.34+.29*frac(spark*43)));
                c+=float3(1,.713,.305)*step(.53,spark)*step(p.y,.38)*(.45+.41*sin(time*1.45+spark*300))*(exp(-ds*14)+step(ds,.022));
                c=lerp(night+float3(.007,.028,.027),c,smoothstep(.26,1.17,p.x));
                c*=1-.38*smoothstep(.42,.73,length(i.uv-.5));
                c+=(hash(i.pos.xy)-.5)*.029;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(max(c,0));
                #endif
                return half4(c,i.vertexColor.a);
            }
            ENDCG
        }
    }
}
