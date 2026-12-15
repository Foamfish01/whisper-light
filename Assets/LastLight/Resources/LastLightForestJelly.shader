Shader "LastLight/Forest Jellyfish"
{
    Properties
    {
        _MainTex ("Original texture", 2D) = "white" {}
        [HideInInspector] _WritesDepth ("Depth",Float) = 0
        _Tint ("Tint", Color) = (.30,.83,.93,.32)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite [_WritesDepth] Cull Back
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _Tint;
            half _ChargedSkin;
            struct Output
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
            Output vert(appdata_base input)
            {
                Output o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.normal = UnityObjectToWorldNormal(input.normal);
                o.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                o.uv = input.texcoord.xy;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half4 tissue = tex2D(_MainTex, i.uv);
                half facing = saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                half rim = pow(1 - facing, 2.3);
                half pulse = .89 + .11 * sin(_Time.y * 2.4 + i.world.x * .51);
                half filaments = saturate(tissue.r * .72 + tissue.g * .28);
                half3 color = lerp(_Tint.rgb * (.52 + .34 * filaments), half3(.69, 1.03, 1.11), rim);
                if (_ChargedSkin > .5)
                {
                    half edge = pow(1-facing, 1.2);
                    half veins = .5+.5*sin(i.world.y*27 - _Time.y*3.1 + filaments*6);
                    half3 living = _Tint.rgb * (.84 + .52*filaments + .19*veins);
                    living += half3(1.2,.56,.38)*edge + half3(.14,.22,.48)*veins*filaments;
                    return half4(living*pulse, saturate(_Tint.a*(.62+.38*filaments)+edge*.44));
                }
                return half4(color * pulse, saturate((_Tint.a * tissue.a * (.52 + .48 * filaments) + rim * .38) * pulse));
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
