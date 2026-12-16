Shader "LastLight/Sky/Star Vault"
{
    Properties
    {
        [NoScaleOffset] _Stars ("Galactic starmap (linear)", 2D) = "black" {}
        [NoScaleOffset] _CloudSky ("Daylight panorama (linear)", 2D) = "black" {}
    }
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
            sampler2D _Stars, _CloudSky;
            float4 _ValleyDawn;
            float3 _ValleySun;
            // The panorama is scene-linear Radiance. The solar disc is at u=.59534,
            // elevation 47.94 degrees. Centre that longitude on the key light's azimuth.
            float3 clearDay(float3 ray)
            {
                float2 uv = float2(atan2(ray.x,ray.z)*(.5/UNITY_PI)+.20089,
                                   asin(clamp(ray.y,-1,1))/UNITY_PI+.5);
                float alignment = saturate(dot(ray,_ValleySun));
                // Only the distant cloud field drifts. No motion of the horizon or sun.
                uv.x += .014*sin(_Time.y*.036) * (1-smoothstep(.77,.993,alignment))
                       * smoothstep(-.015,.16,ray.y);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float3 radiance = max(0,tex2Dgrad(_CloudSky,uv,dx,dy).rgb);
                // Preserve folds on bright cumulus even when the view includes the sun.
                float luma = dot(radiance,float3(.2126,.7152,.0722));
                float blue = smoothstep(.12,.46,(radiance.b-radiance.r)/max(.05,radiance.b));
                float3 rgb = radiance*lerp(float3(1.04,1.045,.99),float3(.79,1.125,1.33),blue);
                // Skylight in the direction opposite the sun stays blue rather than indigo.
                rgb += float3(.014,.029,.034)*blue*(1-smoothstep(.12,.42,luma));
                rgb *= lerp(1.33,.87,smoothstep(.18,.84,luma));
                float glare=smoothstep(.66,.993,alignment);
                rgb=lerp(rgb,dot(rgb,float3(.2126,.7152,.0722)).xxx*float3(1,.989,.94),.30*glare);
                rgb /= 1+.45*max(0,rgb-.5);
                float horizon = 1-smoothstep(-.065,.22,ray.y);
                rgb=lerp(rgb,float3(.30,.53,.77),.30*horizon);
                return rgb;
            }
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
                // Skip all starmap and sunrise work for the permanent daytime state.
                UNITY_BRANCH if (_ValleyDawn.x >= 1.0)
                {
                    float3 noon=clearDay(v);
                    #ifdef UNITY_COLORSPACE_GAMMA
                        noon=LinearToGammaSpace(noon);
                    #endif
                    return half4(noon,1);
                }
                float s,c;sincos(_ValleyDawn.z,s,c);
                float3 r=float3(v.x*c+v.z*s,v.y,v.z*c-v.x*s);
                float3 d = float3(dot(r,float3(.6,0,.8)), r.y, dot(r,float3(-.8,0,.6)));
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
                float day=_ValleyDawn.x,gold=_ValleyDawn.y;
                if(_ValleyDawn.w>0) {
                    float sun=saturate(dot(_ValleySun,v));
                    float swell=smoothstep(0,2,_ValleyDawn.w)*(1-smoothstep(3,6.9,_ValleyDawn.w));
                    float3 fire=lerp(float3(.09,.093,.28),float3(1,.325,.065),exp2(-height*3.2));
                    fire+=float3(.93,.54,.13)*pow(sun,12)*.92;
                    sky+=swell*(light*3.2+float3(.09,.021,.12)*exp2(-abs(d.y)*10));
                    sky=lerp(sky,fire+light*.6,gold);
                    sky+=float3(1,.84,.58)*(.15*pow(sun,8)+.61*pow(sun,180)+.76*pow(sun,1800))*gold;
                    if(day>0) sky=lerp(sky,clearDay(v),day);
                }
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
