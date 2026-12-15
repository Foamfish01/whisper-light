Shader "Hidden/LastLight/Passage"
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
            float4 _Passage;
            float seed(float p){return frac(sin(fmod(p+17,1107)*53.073)*18743.47);}
            float hash(float2 p){return seed(dot(p,float2(1,113)));}
            // One pass for both eyes, no scene copy, screen shake or camera motion.
            float motes(float2 p,float t,float density)
            {
                float2 q=(p-float2(.018,.068)*t)*density;
                float2 cell=floor(q);
                float z=hash(cell);
                float2 f=frac(q)-.5+.29*sin(z*float2(237,89)+t*float2(.72,.31));
                float r=dot(f,f);
                return (.075*exp(-r*85)+exp(-r*1150)) * smoothstep(.5,.86,z)*(.52+.44*sin(t*2.6+z*72));
            }
            half4 frag(Out i):SV_Target
            {
                float t=_Passage.x, fill=_Passage.y, aspect=_Passage.z;
                float2 p=(i.uv-.5)*float2(aspect,1);
                float d=length(p);
                float r=d/max(.5,length(float2(aspect,1))*.5);
                float edge=1.19-fill*1.44;
                float opacity=smoothstep(-.18,.18,r-edge);
                float2 q=p-float2(0,.056);
                float x=q.x,y=q.y, a=abs(x);
                float w=length(q);
                float3 ink=lerp(float3(.003,.011,.026),float3(.021,.071,.100),exp(-d*3.1));
                float3 amber=lerp(float3(1,.582,.214),float3(.54,.82,1),_Passage.w*(1-smoothstep(.65,2.1,t)));
                float3 silk=float3(1,.887,.555);
                float ripple=0;
                [unroll]for(int k=0;k<3;k++)
                {
                    float drift=.018*sin(7*x+t*.95+k*.65)+.012*sin(15*x-t*1.3+k*.89);
                    float ridge=y-drift*smoothstep(0,.22,a)-(.035+.016*k)*sin(x*5.7)*sin(x*3.8+t*.72+k);
                    ripple+=.5*exp(-abs(ridge)*685)+.069*exp(-abs(ridge)*78);
                }
                float stars=(motes(p,t,9)+.48*motes(p,t*.82,16))*smoothstep(.018,.085,abs(y+.15)+max(a-.32,0));
                float3 col=ink+amber*(.47*exp(-w*13)+.10*exp(-w*4));
                col+=silk*(stars+ripple*exp(-a*4));
                float diamond=a*1.5+abs(y)*.75;
                float ray=exp(-a*720-abs(y)*22)+exp(-abs(y)*760-a*13);
                col+=silk*(1.4*exp(-diamond*102)+.68*ray+.57*exp(-abs(diamond-.032)*725));
                float fringe=exp(-abs(r-edge)*23)*(1-smoothstep(.85,1,fill));
                col+=amber*fringe*.4;
                return half4(col,opacity*i.vertexColor.a);
            }
            ENDCG
        }
    }
}
