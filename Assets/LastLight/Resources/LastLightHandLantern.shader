Shader "LastLight/Hand Lantern"
{
    Properties
    {
        _MainTex ("Lantern finish", 2D) = "white" {}
        _TintMap ("Amber glass", 2D) = "white" {}
        _LampPower ("Lamp power", Float) = 0
        _Glass ("Glass", Float) = 0
        _Charge ("Charge", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _TintMap;
        half _LampPower, _Glass, _Charge;
        float3 _Chamber, _ChamberUp;
        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            float3 worldPos;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 finish = tex2D(_MainTex, IN.uv_MainTex).rgb;
            half facing = saturate(abs(normalize(IN.viewDir).z));
            half rim = (1 - facing) * (1 - facing);
            o.Albedo = finish;
            o.Smoothness = .36;
            o.Metallic = .28;
            o.Alpha = 1;
            if (_Glass > .5)
            {
                // A lit core behind amber glass. The UV map adds detail, never gates emission.
                half3 tint = tex2D(_TintMap, IN.uv_MainTex).rgb;
                half height = dot(IN.worldPos - _Chamber, _ChamberUp) / .07;
                half wick = saturate(1 - abs(height + .14));
                half core = smoothstep(.05, .97, facing) * (.16 + .84 * wick * wick);
                o.Albedo = finish * .07;
                half pulse = .988 + .012 * sin(_Time.y * 6.1);
                half3 flame = lerp(half3(.61,.158,.015), half3(1.84,1.10,.41), core);
                half3 glow = flame * (.58 + .46 * tint) * pulse;
                glow += half3(1.55,1.46,1.26) * _Charge * (.9 + .1 * sin(_Time.y * 15));
                o.Emission = glow * _LampPower;
                o.Metallic = 0;
                o.Smoothness = .49;
            }
            else
            {
                // Catch warm reflected light on the dark cap, handle and cage.
                half3 metal = sqrt(max(finish, 0)) * half3(.122,.086,.052);
                o.Emission = (metal + half3(.048,.026,.009) * (rim + .038)) * _LampPower;
            }
        }
        ENDCG
    }
    FallBack "Diffuse"
}
