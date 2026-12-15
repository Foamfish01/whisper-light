Shader "LastLight/Forest Spirit"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex spiritVertex
            #pragma fragment spiritFragment
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            Varyings spiritVertex(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            half4 spiritFragment(Varyings i) : SV_Target
            {
                half3 normal = normalize(i.normal);
                half facing = saturate(dot(normal, normalize(_WorldSpaceCameraPos - i.world)));
                half rim = pow(1 - facing, 2);
                half pulse = 0.94 + sin(_Time.y * 2.4 + i.world.x * 0.7) * 0.06;
                half3 color = lerp(half3(.92, .56, .23), half3(1, .90, .65), facing) * pulse;
                return half4(color + rim * half3(.65, .34, .09), .49 + rim * .32);
            }
            ENDCG
        }
    }
}
