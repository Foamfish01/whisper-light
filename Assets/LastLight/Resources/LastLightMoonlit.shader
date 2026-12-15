Shader "LastLight/MoonlitHide"
{
    Properties
    {
        _MainTex("Painted hide",2D)="white"{}
        _BumpMap("Relief",2D)="bump"{}
        _EmissionMap("Embers",2D)="black"{}
        _Color("Albedo",Color)=(1,1,1,1)
        _EmissionColor("Heart",Color)=(0,0,0,0)
        _Edge("Spirit colour",Color)=(.15,.65,1,1)
        _Smooth("Wetness",Range(0,1))=.3
        _Aura("Aura",Float)=0
        _Cutoff("Feathers",Range(0,1))=0
        _State("Warning / exposed / impact / dissolve",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex,_BumpMap,_EmissionMap;
        fixed4 _Color,_Edge;
        half4 _State,_EmissionColor;
        half _Smooth,_Aura,_Cutoff;
        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 viewDir;
            float face:VFACE;
        };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float2 uv=IN.uv_MainTex;
            fixed4 tex=tex2D(_MainTex,uv);
            clip(tex.a-_Cutoff);
            float3 p=IN.worldPos-unity_ObjectToWorld._m03_m13_m23;
            float wave=sin(dot(p,float3(5,8,4))+1.2*sin(7*p.z-1.5*_Time.y));
            float thread=sin(18*p.y+3*wave+3*p.x+_Time.y*1.65);
            float erosion=0.52+.24*thread+.24*wave-_State.w*1.04;
            clip(erosion);
            half3 normal=UnpackNormal(tex2D(_BumpMap,uv));
            normal.z*=IN.face<0?-1:1;
            o.Normal=normal;
            half rim=1-saturate(abs(dot(normalize(IN.viewDir),normal)));
            rim*=rim;
            half3 hue=lerp(_Edge.rgb,half3(1,.72,.23),_State.y);
            hue=lerp(hue,half3(1,.136,.028),_State.x);
            half3 paint=tex.rgb*_Color.rgb;
            half glow=smoothstep(.82,1,thread)*(.38+.31*wave);
            half3 detail=tex2D(_EmissionMap,uv).rgb;
            half veins=(_Aura*.58+_State.x*.26+_State.y*.28)*glow;
            o.Albedo=paint*(.84+.16*wave*_Aura);
            o.Smoothness=_Smooth;
            o.Metallic=.06;
            half3 edge=hue*(rim*(.42+.42*_Aura+.45*_State.x)+veins);
            o.Emission=paint*.22+edge+_EmissionColor.rgb+
                detail*(.72+.19*sin(_Time.y*2.1)+.53*_State.y)+
                hue*(.14*_State.y+.12*_State.x)+_State.z*half3(.86,.61,.36);
            if(_State.w>.001)o.Emission+=half3(1,.59,.16)*(1-smoothstep(.0,.065,erosion));
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
