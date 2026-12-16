Shader "Hidden/LastLight/Fog"
{
    Properties
    {
        [HideInInspector] _MainTex ("Scene", 2D) = "white" {}
        [HideInInspector] _TerrainHeights ("Terrain heights", 2D) = "black" {}
        [HideInInspector] _BuiltLightMap ("Built lamp coverage", 2D) = "black" {}
        [HideInInspector] _MistNoise ("Mist noise", 3D) = "" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float3 _Eye, _CameraRay, _RayAcross, _RayUp, _SafeArea;
            float4 _MainLantern, _OffhandLantern, _ForestClear;
            float4 _MistRegions[4];
            float2 _LanternGlow;
            float4 _WickReveal, _TrailLight, _AnglerMist, _AnglerLure, _WoodlandLantern, _WoodlandShedGlow;
            float4 _BoltLights[8];
            int _BoltCount;
            float _AnglerMistStrength;
            float4 _MistStrengths;
            sampler3D _MistNoise;
            sampler2D _TerrainHeights, _BuiltLightMap, _PatrolClearMap;
            float4 _PatrolVolumes[4];
            float _PatrolStrengths[4];
            float _HasPatrolClear;
            float _HasBuiltLights;
            float4 _TerrainBounds, _TerrainAltitude;
            float _MistHasNoise;

            struct FogVertex
            {
                float4 position : SV_POSITION;
                float2 colorUV : TEXCOORD0;
                float2 depthUV : TEXCOORD1;
            };

            FogVertex fogVertex(appdata_img v)
            {
                FogVertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.colorUV = o.depthUV = v.texcoord;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) o.depthUV.y = 1 - o.depthUV.y;
                #endif
                return o;
            }

            float remainingMist(float3 world, float4 light)
            {
                if (light.w < 0.1) return 1;
                return smoothstep(light.w * 0.35, light.w * 0.97, distance(world, light.xyz));
            }

            float wardMist(float3 world)
            {
                if (_ForestClear.w < 0.1) return 1;
                float3 offset = world - _ForestClear.xyz;
                offset.y *= 2.1;
                return smoothstep(_ForestClear.w * 0.64, _ForestClear.w, length(offset));
            }

            float lanternLight(float3 world, float4 lantern, float brightness)
            {
                if (lantern.w < 0.1) return 0;
                // Exposure falls off faster than the lamp clears mist, preserving a darker perimeter.
                float falloff = 1 - smoothstep(lantern.w * 0.14, lantern.w * 0.82, distance(world, lantern.xyz));
                return falloff * saturate(brightness);
            }

            half3 gradeScene(half3 scene, float shelter, float lamplight, float sky, float depth)
            {
                half luminance = dot(scene, half3(0.2126, 0.7152, 0.0722));
                half chroma = lerp(1.13, 1.24, max(shelter, lamplight));
                chroma = lerp(chroma, 0.94, lamplight * smoothstep(0.38, 0.88, luminance));
                half3 restored = max(0, luminance + (scene - luminance) * lerp(chroma, 0.97, sky));
                half contrast = lerp(0.87, 1.04, smoothstep(0.025, 0.54, luminance));
                float distanceLight = smoothstep(24, 110, depth);
                half ambient = lerp(lerp(0.61, 0.91, distanceLight), 0.98, shelter);
                half exposure = lerp(ambient,
                    1 + 0.105 * (1 - smoothstep(0.48, 1, luminance)), lamplight);
                half3 warmth = lerp(half3(1, 1, 1), half3(1.045, 1.015, 0.99), lamplight);
                half3 lit = restored * lerp(contrast * exposure * warmth, half3(1, 1, 1), sky);
                // A soft highlight shoulder preserves detail where grass sits close to the wick.
                half peak = max(lit.r, max(lit.g,lit.b));
                return lit / (1 + .46 * lamplight * max(0,peak - .35));
            }

            float mistPattern(float3 world)
            {
                if (_MistHasNoise < 0.5) return 0.5;
                float3 wind = float3(0.015, 0.004, -0.010) * _Time.y;
                float3 uv = world * float3(.074,.119,.074);
                float cloud = tex3Dlod(_MistNoise, float4(uv + wind, 0)).r;
                float lace = tex3Dlod(_MistNoise, float4(uv.zxy * 2.34 - wind.yzx * 1.37 + cloud * .13, 0)).r;
                return saturate(cloud + (lace-.5)*.31);
            }

            // Only the closest normalized pool matters. One falloff for all active lights.
            float boltDistance(float3 world)
            {
                float nearest = 1.0;
                [loop]
                for (int i = 0; i < _BoltCount; i++)
                {
                    float4 lamp = _BoltLights[i];
                    float3 delta = world - lamp.xyz;
                    nearest = min(nearest, dot(delta,delta) / max(.0001, lamp.w * lamp.w));
                }
                return sqrt(nearest);
            }

            float localLamp(float3 world, float bolt)
            {
                return max(max(1 - smoothstep(.14, .82, bolt), lanternLight(world, _TrailLight, .82)),
                    max(lanternLight(world, _MainLantern, _LanternGlow.x),
                        lanternLight(world, _OffhandLantern, _LanternGlow.y)));
            }

            float3 mixAirAndLamp(float3 world, float amount, float shade)
            {
                float bolt = boltDistance(world);
                float woodlandRelief = min(smoothstep(.35, .97, bolt), min(remainingMist(world, _WoodlandLantern), remainingMist(world, _WoodlandShedGlow)));
                // Disturb just the edge of the moving light pool with the existing 3D mist field.
                float hand = min(remainingMist(world, _MainLantern), remainingMist(world, _OffhandLantern));
                float veil = hand * (1 - hand);
                float relief = min(remainingMist(world, _TrailLight) * lerp(.14, 1, woodlandRelief),
                    saturate(hand + (shade - .5) * veil * 1.32));
                if (_WickReveal.w > .01)
                    relief = min(relief,smoothstep(_WickReveal.w*.58,_WickReveal.w,distance(world.xz,_WickReveal.xz)));
                if (_HasBuiltLights > .5)
                {
                    float2 lampUV = (world.xz - _TerrainBounds.xy) * _TerrainBounds.zw;
                    if (all(lampUV >= 0) && all(lampUV <= 1))
                        relief = min(relief, 1 - tex2Dlod(_BuiltLightMap, float4(lampUV, 0, 0)).r);
                }
                float warmth = localLamp(world, bolt);
                float extinction = lerp(0.045, 1, relief);
                return amount * float3(extinction, warmth * (0.085 + 0.53 * relief + 1.65 * veil), extinction * shade);
            }

            float clearedRegion(float3 world, float4 volume, float strength)
            {
                if (volume.w < 0.1 || strength >= 0.999) return 1;
                float3 offset = world - volume.xyz;
                offset.y *= 1.65;
                float edge = smoothstep(volume.w * 0.66, volume.w, length(offset));
                return lerp(0.035, 1, max(strength, edge));
            }

            float groundElevation(float3 world)
            {
                float2 map = (world.xz - _TerrainBounds.xy) * _TerrainBounds.zw;
                if (_TerrainAltitude.w < 0.5 || any(map < 0) || any(map > 1)) return 10000;
                float height = tex2Dlod(_TerrainHeights, float4(map * _TerrainAltitude.y + _TerrainAltitude.z, 0, 0)).r
                    + _TerrainAltitude.x;
                return world.y - height;
            }

            float groundMistRemaining(float3 world)
            {
                float3 baseOffset = world - _SafeArea;
                baseOffset.y *= 2.5;
                float safe = smoothstep(5, 12, length(baseOffset));
                float region = 1;
                [unroll]
                for (int zone = 0; zone < 4; zone++)
                    region = min(region, clearedRegion(world, _MistRegions[zone], _MistStrengths[zone]));
                if (_HasPatrolClear > .5)
                {
                    float2 uv = (world.xz - _TerrainBounds.xy) * _TerrainBounds.zw;
                    if (all(uv >= 0) && all(uv <= 1))
                        region = min(region, 1.0 - .99 * tex2Dlod(_PatrolClearMap, float4(uv, 0, 0)).r);
                }
                return safe * min(region, clearedRegion(world, _AnglerMist, _AnglerMistStrength));
            }

            float3 groundMist(float3 direction, float surfaceDistance)
            {
                if (_TerrainAltitude.w < 0.5) return 0;
                float range = min(360, surfaceDistance);
                float previous = 0;
                float3 air = 0;
                [loop]
                for (int step = 1; step <= 10; step++)
                {
                    float fraction = step * 0.10;
                    float next = pow(fraction, 2.35) * range;
                    float3 world = _Eye + direction * ((previous + next) * 0.5);
                    float elevation = groundElevation(world);
                    float march = next - previous;
                    previous = next;
                    if (elevation < -1.6 || elevation > 14) continue;

                    float grain = mistPattern(world);
                    float density = smoothstep(.30, .79, grain);
                    float top = lerp(7.1, 12.7, grain);
                    float band = smoothstep(-1.6, .35, elevation) * (1 - smoothstep(2.8, top, elevation));
                    air += mixAirAndLamp(world, march * band * groundMistRemaining(world) * lerp(.075, .295, density),
                        saturate(elevation * 0.12) * 0.65 + grain * 0.35);
                }
                return air;
            }

            float3 volumeDepth(float3 direction, float surfaceDistance, float4 volume, float strength)
            {
                if (strength <= 0.001 || volume.w < 0.1) return 0;
                // Limit samples to the actual intersection so nearby rock and trees occlude the mist.
                float3 extent = volume.w * float3(1.10, 0.51, 1.10);
                float3 origin = (_Eye - volume.xyz) / extent;
                float3 ray = direction / extent;
                float a = dot(ray, ray);
                float b = dot(origin, ray);
                float c = dot(origin, origin) - 1;
                float discriminant = b * b - a * c;
                if (discriminant <= 0) return 0;
                float root = sqrt(discriminant);
                float entry = max(0, (-b - root) / a);
                float exit = min(surfaceDistance, (-b + root) / a);
                if (exit <= entry) return 0;

                float3 air = 0;
                float stepLength = (exit - entry) / 12;
                [loop]
                for (int step = 0; step < 12; step++)
                {
                    float distance = entry + (step + 0.5) * stepLength;
                    float3 world = _Eye + direction * distance;
                    float3 local = (world - volume.xyz) / extent;
                    float grain = mistPattern(world);
                    float core = 1 - dot(local, local);
                    float edge = smoothstep(0.09, 0.69, core + (grain - 0.57) * 0.47);
                    float lift = 1 - smoothstep(0.04, 0.96, local.y + (grain - 0.5) * 0.23);
                    float density = smoothstep(0.30, 0.79, grain);
                    float upperLight = saturate(local.y * 0.65 + 0.45);
                    float shade = saturate(upperLight * 0.66 + (1 - density) * 0.34);
                    air += mixAirAndLamp(world, edge * lift * lerp(0.10, 0.59, density), shade);
                }
                return air * stepLength * strength;
            }

            sampler2D _AirTex;
            float4 _AirSize;
            float _ClearSky;
            float4 _SunNest;

            float4 airFragment(FogVertex i) : SV_Target
            {
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.depthUV);
                float depth = LinearEyeDepth(rawDepth);
                float sky = smoothstep(0.995, 0.9999, Linear01Depth(rawDepth));
                float3 ray = _CameraRay + _RayAcross * i.depthUV.x + _RayUp * i.depthUV.y;
                float sceneDistance = depth * length(ray);
                float distanceToSurface = min(360, sceneDistance);
                float3 direction = normalize(ray);
                float3 surface = _Eye + direction * (sky < .01 ? sceneDistance : distanceToSurface);
                if (_ClearSky >= .999) return float4(0,0,0,distanceToSurface);
                float3 air = groundMist(direction, distanceToSurface);
                if (sky < 0.01)
                {
                    // Preserve the low layer on slopes where a long ray step can miss the shallow band.
                    float elevation = groundElevation(surface);
                    float band = 1 - smoothstep(2.3, 8.6, elevation);
                    float reach = smoothstep(3.5, 35, distanceToSurface);
                    if (band > 0.001)
                        air += mixAirAndLamp(surface, band * reach * groundMistRemaining(surface)
                            * lerp(.51, 1.10, smoothstep(.30, .79, mistPattern(surface))), .57);
                }
                float4 density = _MistStrengths * float4(1, 1, .66, .54);
                [loop]
                for (int zone = 0; zone < 4; zone++)
                    air += volumeDepth(direction, distanceToSurface, _MistRegions[zone], density[zone]);
                air += volumeDepth(direction, distanceToSurface, _AnglerMist, _AnglerMistStrength * .48);
                [loop]
                for (int patrol = 0; patrol < 4; patrol++)
                    air += volumeDepth(direction, distanceToSurface, _PatrolVolumes[patrol], _PatrolStrengths[patrol] * .84);
                // A moving front leaves the foreground first while the far canopy stays in silhouette.
                float local=length((_Eye+direction*min(distanceToSurface,19)).xz-_SunNest.xy);
                float arena=1-.88*_SunNest.z*(1-smoothstep(15,30,local));
                float radius=max(_SunNest.w,0)*max(_SunNest.w,0)*2.8;
                float wave=arena*(_SunNest.w>0 ? 1-.89*smoothstep(0,14,radius-min(distanceToSurface,165)) : 1);
                return float4(min(air,64.0)*wave*(1-_ClearSky),distanceToSurface);
            }

            // Keep the full-resolution scene. Reject fog samples across a depth discontinuity.
            float3 resolveAir(float2 uv, float d)
            {
                float2 pos = uv * _AirSize.xy - .5;
                float2 w = frac(pos);
                float2 origin = (floor(pos) + .5) * _AirSize.zw;
                float4 a = tex2D(_AirTex, origin);
                float4 b = tex2D(_AirTex, origin + float2(_AirSize.z,0));
                float4 c = tex2D(_AirTex, origin + float2(0,_AirSize.w));
                float4 e = tex2D(_AirTex, origin + _AirSize.zw);
                float4 delta = (float4(a.w,b.w,c.w,e.w) - d) / max(.14,d*.04);
                float4 k = float4(1-w.x,w.x,1-w.x,w.x)*float4(1-w.y,1-w.y,w.y,w.y)/(1+delta*delta);
                float3 blended = a.xyz*k.x + b.xyz*k.y + c.xyz*k.z + e.xyz*k.w;
                return blended / max(dot(k, float4(1,1,1,1)), .00001);
            }

            half4 fogFragment(FogVertex i) : SV_Target
            {
                half4 color = tex2D(_MainTex, i.colorUV);
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.depthUV);
                float depth = LinearEyeDepth(rawDepth);
                float sky = smoothstep(0.995, 0.9999, Linear01Depth(rawDepth));
                float3 ray = _CameraRay + _RayAcross * i.depthUV.x + _RayUp * i.depthUV.y;
                float sceneDistance = depth * length(ray);
                float distanceToSurface = min(360, sceneDistance);
                float3 direction = normalize(ray);
                float3 surface = _Eye + direction * (sky < .01 ? sceneDistance : distanceToSurface);
                float lantern = localLamp(surface, boltDistance(surface));
                float shelter = max(1 - smoothstep(20, 32, distance(surface.xz, _SafeArea.xz)),
                    (1 - wardMist(surface)) * 0.85);
                float towerClear = min(clearedRegion(surface, _MistRegions[2], _MistStrengths.z),
                    clearedRegion(surface, _MistRegions[3], _MistStrengths.w));
                shelter = max(shelter, (1 - towerClear) * .92);
                float towerView = (1 - smoothstep(5, 11, distance(_Eye.xz, _SafeArea.xz)))
                    * (1 - smoothstep(3, 6, abs(_Eye.y - _SafeArea.y)));
                half3 graded = gradeScene(color.rgb, shelter, lantern, sky, distanceToSurface);
                // The cabin has baked daylight. Preserve its timber colour, with a cooler window fill.
                half3 room = color.rgb * lerp(half3(.63,.65,.73), half3(1,1,1),
                    max(sky, max(lantern, smoothstep(7, 15, distanceToSurface))));
                color.rgb = lerp(graded, room, towerView);
                float3 air = resolveAir(i.colorUV, distanceToSurface);
                float transmission = exp(-air.x);
                half mistShade = saturate(air.z / max(air.x, 0.0001));
                half3 distantMist = lerp(half3(.006, .014, .033), half3(.043, .083, .143), mistShade);
                half scatter = 1 - exp(-air.y * 0.44);
                half3 amberAir = half3(.145, .075, .025) * scatter;
                half3 result = lerp(distantMist, color.rgb, transmission) + amberAir;
                if (_AnglerLure.w > .2)
                {
                    float3 toLure = _AnglerLure.xyz - _Eye;
                    float entry = dot(toLure, direction);
                    if (entry > 0 && entry < min(sceneDistance, 18))
                    {
                        float radius = length(toLure - direction * entry);
                        float core = 1 - smoothstep(.014, .077, radius);
                        float halo = 1 - smoothstep(.034, .23, radius);
                        float glow = (core * .58 + halo * .093) * _AnglerLure.w * (1 - smoothstep(7, 18, entry));
                        result += half3(1, .67, .30) * glow;
                    }
                }
                if (_SunNest.w>0){
                    float dist=min(sceneDistance,165);
                    float front=_SunNest.w*_SunNest.w*2.8;
                    float aura=exp2(-abs(front-dist)*.19)*smoothstep(.8,2,_SunNest.w);
                    result+=half3(.36,.16,.038)*aura*(1-sky);
                    result=lerp(result,tex2D(_MainTex,i.colorUV).rgb,smoothstep(.32,1,_ClearSky));
                }
                return half4(result, color.a);
            }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex fogVertex
            #pragma fragment airFragment
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex fogVertex
            #pragma fragment fogFragment
            ENDCG
        }
    }
    Fallback Off
}
