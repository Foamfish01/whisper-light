Shader "LastLight/Weathered Masonry"
{
    Properties
    {
        _Color ("Stone tint", Color) = (1, 1, 1, 1)
        _MainTex ("Stone", 2D) = "white" {}
        _BumpMap ("Stone normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 0.69
        _Glossiness ("Smoothness", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 230

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap;
        half4 _Color;
        half _BumpScale, _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        half2 courses(float horizontal, float height)
        {
            float row = floor(height);
            float stagger = frac(row * .5) + frac(sin(row * 7.11) * 14.78) * .19;
            float2 brick = float2(horizontal + stagger, height);
            float2 tile = floor(brick);
            float2 inside = frac(brick);
            float chip = sin(inside.x * 43 + tile.x * 12.3) * sin(inside.y * 28 + row * 1.7);
            float edge = min(min(inside.x, 1 - inside.x) * 1.6, min(inside.y, 1 - inside.y));
            float width = max(.018, min(.10, max(fwidth(horizontal), fwidth(height))));
            half mortar = 1 - smoothstep(.021 - width, .037 + width, edge + chip * .012);
            half variation = .87 + frac(sin(dot(tile, float2(17.13, 29.77))) * 743.17) * .23;
            return half2(mortar, variation);
        }

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            float3 normal = normalize(WorldNormalVector(input, float3(0, 0, 1)));
            float3 world = input.worldPos;
            float height = world.y * 2.35 + sin(world.x * 2.6 + world.z * 2.1) * .034;
            half blend = smoothstep(.35, .65, abs(normal.x) / max(.01, abs(normal.x) + abs(normal.z)));
            half2 masonry = lerp(courses(world.x * 1.25, height), courses(world.z * 1.25, height), blend);
            half mortar = masonry.x * (1 - smoothstep(.5, .91, abs(normal.y)));
            half3 rock = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb;
            output.Albedo = rock * lerp(masonry.y, .46, mortar * .78);
            output.Normal = UnpackScaleNormal(tex2D(_BumpMap, input.uv_BumpMap), _BumpScale);
            output.Smoothness = _Glossiness * (1 - mortar * .45);
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
