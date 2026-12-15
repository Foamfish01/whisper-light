Shader "Hidden/LastLight/StarChart"
{
    Properties
    {
        [PerRendererData] _MainTex ("Paper", 2D) = "white" {}
        _BuiltLightMap ("Hearths",2D)="black"{}
        _PatrolClearMap ("Patrols",2D)="black"{}
        _TerrainHeights ("Height",2D)="black"{}
        _Cover ("Terrain layers",2D)="black"{}
        _Trees ("Pines",2D)="black"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 col:COLOR)
            {
                V o; o.pos=UnityObjectToClipPos(p);o.uv=uv;o.color=col;return o;
            }
            sampler2D _TerrainHeights,_Cover,_Trees,_BuiltLightMap,_PatrolClearMap;
            float4 _TerrainBounds,_TerrainAltitude,_View,_Page,_Dial;
            float4 _Holes[20];
            int _HoleCount;

            float randAt(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float noiseAt(float2 p)
            {
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(randAt(i),randAt(i+float2(1,0)),f.x),
                            lerp(randAt(i+float2(0,1)),randAt(i+1),f.x),f.y);
            }
            float clouds(float2 p)
            {
                const float2x2 m=float2x2(1.73,1.21,-1.21,1.73);
                float v=noiseAt(p)*.52;
                p=mul(m,p)+21;v+=.27*noiseAt(p);
                p=mul(m,p)+51;v+=.14*noiseAt(p);
                p=mul(m,p)+31;return v+.07*noiseAt(p);
            }
            float ruling(float x,float size) {return 1-smoothstep(.08,size,abs(frac(x+.5)-.5)/max(fwidth(x),.00001));}
            float lineAt(float d,float w) {return 1-smoothstep(0,w,abs(d));}
            float heightAt(float2 uv)
            {
                return tex2Dlod(_TerrainHeights,float4(uv*_TerrainAltitude.y+_TerrainAltitude.z,0,0)).r+_TerrainAltitude.x;
            }
            half4 frag(V i):SV_Target
            {
                float2 q=i.uv-.5;
                float2 worldXZ=_View.xy+q*_View.zw;
                float2 uv=(worldXZ-_TerrainBounds.xy)*_TerrainBounds.zw;
                float2 pixels=q*float2(636,412);
                float mpp=_View.z/636;
                float2 off=worldXZ-_Page.xy;
                float radius=length(off);
                float edge=(radius-_Page.z)/mpp;
                float surveyed=step(.001,_Page.z)*step(0,min(min(uv.x,uv.y),min(1-uv.x,1-uv.y)))*(1-smoothstep(-.6,.6,edge));
                float grain=randAt(i.pos.xy);
                float2 chartUV=off/_Dial.y;
                float grid=max(ruling(chartUV.x,.94),ruling(chartUV.y,.94));
                float2 fine=chartUV*5;
                float wire=max(ruling(fine.x,.75),ruling(fine.y,.75));
                float3 brass=float3(.94,.76,.44);
                float3 ink=float3(.038,.092,.124);
                float3 blank=ink+float3(.05,.095,.106)*(1-length(q))+.013*wire+.022*grid;
                float r=length(pixels);
                float a=atan2(pixels.y,pixels.x+.00001);
                if(_Page.z<.001)
                {
                    float fineRing=lineAt(r-150,1.1)+lineAt(r-155,.87)+lineAt(r-110,.86)+lineAt(r-42,1.1);
                    float bearings=ruling(a*11.459156,.95)*smoothstep(136,149,r)*step(r,150);
                    float rays=ruling(a*2.54648,.92)*smoothstep(48,91,r)*(1-smoothstep(128,170,r));
                    float tip=pow(abs(cos(4*a)),14)*smoothstep(49,67,r)*(1-smoothstep(71,129,r));
                    blank+=brass*(fineRing*.24+bearings*.52+rays*.17+tip*.13);
                }

                // No contour, texture or surface colour is mixed through unexplored fog.
                float wet=max(tex2D(_BuiltLightMap,uv).r,tex2D(_PatrolClearMap,uv).r);
                [loop]for(int k=0;k<_HoleCount;k++)
                {
                    float4 h=_Holes[k];
                    float2 d=worldXZ-h.xy;
                    float u=dot(d,d)/max(.001,h.z*h.z);
                    wet=max(wet,h.w*(1-smoothstep(.28,1,u)));
                }
                float2 vapor=(worldXZ-_Page.xy)/max(12.,_View.z*.126);
                vapor.y*=1.56;
                float t=_Dial.x*.016;
                float wisps=clouds(vapor+float2(t,.3*t));
                float curl=clouds(vapor*2+wisps*1.74+float2(-t,.45*t));
                float v=wisps*.67+curl*.33;
                float fogInk=ruling(v*9,.86)*.036;
                float3 cloud=lerp(float3(.079,.159,.216),float3(.333,.463,.509),smoothstep(.14,.88,v));
                cloud+=float3(.056,.064,.072)*smoothstep(.58,.84,curl)+fogInk;
                float reveal=smoothstep(.20,.54,wet+(curl-.5)*.22);
                float shoreline=lineAt(wet+(curl-.5)*.22-.37,.16);
                float y=heightAt(uv);
                float2 sampleStep=_TerrainBounds.zw*2.4;
                float slopeX=heightAt(uv+float2(sampleStep.x,0))-heightAt(uv-float2(sampleStep.x,0));
                float slopeZ=heightAt(uv+float2(0,sampleStep.y))-heightAt(uv-float2(0,sampleStep.y));
                float shade=dot(normalize(float3(-slopeX,4.8,-slopeZ)),normalize(float3(-.72,.68,.54)));
                float3 splat=tex2D(_Cover,uv).rgb;
                float tree=tex2D(_Trees,uv).r;
                float2 grove=uv*1024.;
                float2 st=frac(grove)-.5;
                float pine=step(.7,tex2Dlod(_Trees,float4((floor(grove)+.5)/1024.,0,0)).r);
                float edgeAA=clamp(fwidth(grove.x),.008,.14);
                float branch=min(abs(st.x)+.5*st.y-.162,abs(st.x)+.64*st.y-.128);
                float treeInk=(1-smoothstep(-edgeAA,edgeAA,branch))*smoothstep(-.24,-.24+edgeAA,st.y);
                treeInk=max(treeInk,(1-smoothstep(.028,.028+edgeAA,abs(st.x)))*smoothstep(-.36,-.36+edgeAA,st.y)*step(st.y,0));
                pine*=treeInk*(1-smoothstep(190.,380.,_View.z));
                float3 land=lerp(float3(.16,.39,.33),float3(.52,.64,.40),saturate(shade*1.2+noiseAt(worldXZ*.42)*.18-.17));
                land=lerp(land,float3(.67,.61,.49),splat.g);
                land*=.75+shade*.35;
                land=lerp(land,float3(.068,.259,.215),saturate(tree*.86+pine*.88));
                float contours=ruling(y/(_View.z>510?10.:_View.z>195?2.:1.),1.1);
                land*=1-.275*contours;
                land+=.022*(noiseAt(worldXZ*1.62)-.5);
                land=lerp(land,float3(.945,.773,.46),smoothstep(.08,.84,splat.b));
                float h=y-63;
                float3 lake=lerp(float3(.052,.216,.31),float3(.15,.48,.54),saturate(1+h*.115));
                lake+=.105*ruling(h*.41,.87);
                land=lerp(lake,land,smoothstep(-.15,.25,h))+.26*lineAt(h,.65);
                float3 c=lerp(cloud,land,reveal)+brass*shoreline*.26;
                c+=grid*.056+wire*.012;
                c=lerp(blank,c,surveyed);
                if(_Page.z>.001)
                {
                    c+=brass*(lineAt(edge,1.85)*.66+lineAt(edge+5,.95)*.29);
                    c+=brass*exp(-abs(edge)*.062)*_Page.w*.36;
                }
                c*=1-.39*smoothstep(.17,.77,length(q));
                c+=(grain-.5)*.031;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(max(.0,c));
                #endif
                return half4(c,i.color.a);
            }
            ENDCG
        }
    }
}
