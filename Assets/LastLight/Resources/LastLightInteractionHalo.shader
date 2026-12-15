Shader "Hidden/LastLight/InteractionHalo"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Input { float4 position : POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; };

            Output Vert(Input input)
            {
                Output output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Output input) : SV_Target
            {
                if (input.uv.z > .5)
                {
                    float2 q = abs(input.uv.xy);
                    float star = 1 - smoothstep(.72,1.1,sqrt(q.x)+sqrt(q.y));
                    float air = .54 * exp2(-5*dot(q,q));
                    return half4(lerp(input.color.rgb,1,star), saturate((star+air)*input.color.a*1.48));
                }
                float t = input.uv.y;
                float wave = .5 + .5 * cos(12.56637 * input.uv.x);
                float sparkle = pow(wave, 12);
                float d = (t - .035) * (t < .035 ? 2.25 : 1);
                float soft = exp2(-8 * d*d) * saturate(1 - abs(t));
                float crest = exp2(-43 * d*d);
                float a = soft * (.45 + .21 * wave) + crest * (.07 + .33 * sparkle);
                half3 c = lerp(input.color.rgb, half3(1,1,.96), .46*crest*sparkle);
                return half4(c, saturate(input.color.a * a));
            }
            ENDCG
        }
    }
    Fallback Off
}
