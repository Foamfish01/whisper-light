Shader "LastLight/Sky/Star Vault"
{
    Properties { [NoScaleOffset] _Stars ("Galactic starmap (linear)", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Stars;
            struct Varyings { float4 position : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Both eyes sample the same celestial sphere, with no camera translation.
                float3 v = normalize(i.ray);
                float3 d = float3(dot(v,float3(.6,0,.8)), v.y, dot(v,float3(-.8,0,.6)));
                d.yz = float2(.6*d.y - .8*d.z, .8*d.y + .6*d.z);
                float2 uv = float2(atan2(d.x,d.z)*(.5/UNITY_PI), asin(clamp(d.y,-1,1))/UNITY_PI) + .5;
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float3 stars = max(0,tex2Dgrad(_Stars,uv,dx,dy).rgb);
                float lum = dot(stars,float3(.2126,.7152,.0722));
                // Keep the faint dust lanes cool and let the brighter stars retain their colours.
                float3 light = lerp(lum*float3(.44,.68,1.12),stars,smoothstep(.045,.35,lum));
                light *= .31 + 1.95*smoothstep(.035,.32,lum);
                light /= 1 + light;
                float height = saturate(v.y);
                float3 air = lerp(float3(.003,.007,.024),float3(.043,.087,.145),exp2(-height*6.7));
                air += float3(.006,.012,.033)*exp2(-height*2.2);
                float3 sky = air + light*smoothstep(.012,.29,height);
                #ifdef UNITY_COLORSPACE_GAMMA
                    sky = LinearToGammaSpace(sky);
                #endif
                return half4(sky,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
