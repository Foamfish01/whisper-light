Shader "Hidden/LastLight/Unravel"
{
    Properties
    {
        _MainTex ("Surface",2D)="white"{}
        _Tint ("Surface tint",Color)=(1,1,1,1)
        _Edge ("Edge",Color)=(1,.76,.35,1)
        _Height ("Lower edge and inverse height",Vector)=(0,1,0,0)
        _Phase ("Phase",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest+10" }
        Cull Off
        CGINCLUDE
            #include "UnityCG.cginc"
            struct app { float4 p:POSITION; float2 uv:TEXCOORD0; float3 n:NORMAL; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 normal:TEXCOORD2; };
            sampler2D _MainTex;
            float4 _MainTex_ST,_Height;
            half4 _Tint,_Edge;
            float _Phase;
            v2f vert(app a)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(a.p);
                o.uv=TRANSFORM_TEX(a.uv,_MainTex);
                o.world=mul(unity_ObjectToWorld,a.p).xyz;
                o.normal=UnityObjectToWorldNormal(a.n);
                return o;
            }
            float hash(float2 p)
            {
                float3 v=frac(float3(p.xyx)*float3(.1031,.11369,.13787));
                v+=dot(v,v.yzx+19.19);
                return frac((v.x+v.y)*v.z);
            }
            float ripple(float2 p)
            {
                float2 k=floor(p), a=frac(p);
                a=a*a*(3-2*a);
                return lerp(lerp(hash(k),hash(k+float2(1,0)),a.x),
                    lerp(hash(k+float2(0,1)),hash(k+1),a.x),a.y);
            }
            float boundary(float3 world)
            {
                float2 uv=world.xy+float2(.61,.27)*world.z;
                float n=ripple(uv*5.2)*.24+ripple(uv*14.8)*.105;
                float h=saturate((world.y-_Height.x)*_Height.y);
                return h*.78+n+.045-_Phase*1.22;
            }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(v2f i):SV_Target
            {
                float front=boundary(i.world);
                clip(front);
                half3 albedo=tex2D(_MainTex,i.uv).rgb*_Tint.rgb;
                half facing=abs(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.world)));
                half rim=(1-facing)*(1-facing);
                half hot=1-smoothstep(0,.086,front);
                half3 lighting=albedo*(.44+.28*saturate(i.normal.y)) + _Edge.rgb*(.26*rim+hot*1.74);
                return half4(lighting+half3(1,.84,.53)*(1-smoothstep(0,.025,front)),1);
            }
            ENDCG
        }
        // Match the camera depth texture and shadow map to the remaining surface.
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #pragma multi_compile_shadowcaster
            struct shadowData { V2F_SHADOW_CASTER; float3 world:TEXCOORD2; };
            shadowData depthVert(appdata_base v)
            {
                shadowData o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            float4 depthFrag(shadowData i):SV_Target
            {
                clip(boundary(i.world));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
