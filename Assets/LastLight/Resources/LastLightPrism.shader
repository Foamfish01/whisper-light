Shader "Hidden/LastLight/Prism"
{
    SubShader
    {
        Tags { "Queue"="Transparent+80" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float4 color:COLOR; float3 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float4 color:COLOR; float3 uv:TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 q=abs(i.uv.xy);
                float core, bloom;
                if (i.uv.z < .5) // tapered silk ribbons
                {
                    core=1-smoothstep(.06,.29,q.y);
                    bloom=pow(saturate(1-q.y),2.6);
                }
                else
                {
                    float r=dot(q,q);
                    float diamond=sqrt(q.x)+sqrt(q.y);
                    core=1-smoothstep(.83,1,diamond);
                    bloom=exp2(-r*7)*saturate(1-r);
                    if(i.uv.z>1.5) core=0;
                }
                half a=i.color.a;
                half3 col=i.color.rgb;
                half3 light=lerp(col,half3(1,.98,.91),.58*core);
                return half4(a*(light*core*.96 + col*bloom*.58),a*(core*.92+bloom*.36));
            }
            ENDCG
        }
    }
}
