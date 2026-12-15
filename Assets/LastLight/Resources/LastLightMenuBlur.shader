Shader "Hidden/LastLight/MenuBlur"
{
    Properties { _MainTex ("Scene", 2D) = "black" {} }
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
            float2 _Direction;
            half4 frag(v2f_img i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv) * .227027;
                c += (tex2D(_MainTex, i.uv + _Direction * 1.384615) +
                      tex2D(_MainTex, i.uv - _Direction * 1.384615)) * .316216;
                c += (tex2D(_MainTex, i.uv + _Direction * 3.230769) +
                      tex2D(_MainTex, i.uv - _Direction * 3.230769)) * .070270;
                return c;
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment downsample
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 downsample(v2f_img i) : SV_Target
            {
                float2 d = abs(_MainTex_TexelSize.xy);
                return (tex2D(_MainTex, i.uv + d) + tex2D(_MainTex, i.uv - d) +
                    tex2D(_MainTex, i.uv + d * float2(1, -1)) +
                    tex2D(_MainTex, i.uv + d * float2(-1, 1))) * .25;
            }
            ENDCG
        }
    }
}