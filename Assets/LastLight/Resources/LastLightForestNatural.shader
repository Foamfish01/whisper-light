Shader "LastLight/Forest Natural"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _CutBlack ("Cut dark atlas edges", Range(0, 0.2)) = 0
        _Glossiness ("Gloss", Range(0,1)) = 0.14
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surfaceColor Standard fullforwardshadows addshadow
        sampler2D _MainTex;
        half _CutBlack, _Glossiness;
        struct Input { float2 uv_MainTex; };
        void surfaceColor(Input i, inout SurfaceOutputStandard o)
        {
            half3 rgb = tex2D(_MainTex, i.uv_MainTex).rgb;
            clip(max(rgb.r, max(rgb.g, rgb.b)) - _CutBlack);
            o.Albedo = rgb;
            o.Smoothness = _Glossiness;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
