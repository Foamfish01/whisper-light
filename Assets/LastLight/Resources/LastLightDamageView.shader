Shader "Hidden/LastLight/Damage View"
{
    Properties { _MainTex ("Scene", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Damage;

            half4 frag(v2f_img i) : SV_Target
            {
                float2 edge = abs(i.uv - .5) * 2;
                float ring = length(edge * float2(.85, .85));
                float peripheral = smoothstep(.48, 1.12, ring);
                float time = _Damage.y;
                float shimmer = sin(i.uv.y * 24 + time * 13) * sin(i.uv.x * 16 - time * 8);
                float2 frameShake = float2(sin(time * 53), sin(time * 47 + 1.4)) * .006;
                half4 scene = tex2D(_MainTex, saturate(i.uv + frameShake * peripheral * _Damage.x * _Damage.z));
                float rim = smoothstep(.60, 1.12, ring + shimmer * .075);
                half opacity = saturate(rim * _Damage.x * .72);
                scene.rgb = lerp(scene.rgb, half3(.40, .020, .033) * (.92 + shimmer * .11), opacity);
                return scene;
            }
            ENDCG
        }
    }
}
