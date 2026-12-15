Shader "Hidden/LastLight/Firefly"
{
    SubShader
    {
        Tags { "Queue"="Transparent+21" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct AppData { float4 vertex:POSITION; float3 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings vert(AppData v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv.xy * 2 - 1;
                float seed = v.uv.z;
                float t = _Time.y * (1.65 + 1.52 * seed) + seed * 43;
                float pulse = saturate(.47 + .34 * sin(t) + .19 * sin(1.67*t + seed));
                float d = length(UnityObjectToViewPos(v.vertex.xyz));
                float fade = smoothstep(.72, 2.05, d) * (1 - smoothstep(25, 35, d));
                o.color = v.color;
                o.color.a *= (.24 + .76 * pulse) * fade;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half rr = dot(i.uv, i.uv);
                half core = exp2(-105 * rr);
                half edge = saturate(1 - rr);
                half halo = edge * edge * (.115 + .32 * exp2(-14 * rr));
                half3 light = i.color.rgb * halo + lerp(i.color.rgb, half3(1,.98,.72), .56) * (1.65 * core);
                return half4(light, i.color.a);
            }
            ENDCG
        }
    }
}
