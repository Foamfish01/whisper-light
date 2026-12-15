// Made with Amplify Shader Editor v1.9.1.5
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "M_Metallic"
{
	Properties
	{
		Material_Texture2D_1("Albedo", 2D) = "white" {}
		Material_Texture2D_0("Normal", 2D) = "bump" {}
		_BaseColor("BaseColor", Range( 0 , 5)) = 1
		_Roughness("Roughness", Range( 0 , 2)) = 0.5
		_Metallic("Metallic", Range( 0 , 1)) = 0
		[Toggle(_USECOLOR_ON)] _UseColor("UseColor", Float) = 0
		_Color("Color", Color) = (1,1,1,0)
		_UV("UV", Range( 1 , 10)) = 1
		[Toggle(_COLORTEXTURE_ON)] _ColorTexture("ColorTexture", Float) = 0
		[Toggle(_ROUGHNESSTEXTURE_ON)] _RoughnessTexture("RoughnessTexture", Float) = 0
		[Toggle(_METALLICTEXTURE_ON)] _MetallicTexture("MetallicTexture", Float) = 0
		_RoughnessT("RoughnessT", 2D) = "white" {}
		_TextureSample0("Texture Sample 0", 2D) = "white" {}
		[HideInInspector] _texcoord( "", 2D ) = "white" {}
		[HideInInspector] __dirty( "", Int ) = 1
	}

	SubShader
	{
		Tags{ "RenderType" = "Opaque"  "Queue" = "Geometry+0" }
		Cull Back
		CGPROGRAM
		#pragma target 3.0
		#pragma shader_feature_local _COLORTEXTURE_ON
		#pragma shader_feature_local _USECOLOR_ON
		#pragma shader_feature_local _METALLICTEXTURE_ON
		#pragma shader_feature_local _ROUGHNESSTEXTURE_ON
		#pragma surface surf Standard keepalpha addshadow fullforwardshadows 
		struct Input
		{
			float2 uv_texcoord;
		};

		uniform sampler2D Material_Texture2D_0;
		uniform float _UV;
		uniform float _BaseColor;
		uniform float4 _Color;
		uniform sampler2D Material_Texture2D_1;
		uniform float _Metallic;
		uniform sampler2D _TextureSample0;
		uniform float _Roughness;
		uniform sampler2D _RoughnessT;

		void surf( Input i , inout SurfaceOutputStandard o )
		{
			float2 temp_output_29_0 = ( i.uv_texcoord * _UV );
			o.Normal = UnpackNormal( tex2D( Material_Texture2D_0, temp_output_29_0 ) );
			float4 temp_cast_0 = (_BaseColor).xxxx;
			float4 tex2DNode11 = tex2D( Material_Texture2D_1, temp_output_29_0 );
			#ifdef _USECOLOR_ON
				float4 staticSwitch15 = ( _Color * tex2DNode11 );
			#else
				float4 staticSwitch15 = temp_cast_0;
			#endif
			#ifdef _COLORTEXTURE_ON
				float4 staticSwitch16 = tex2DNode11;
			#else
				float4 staticSwitch16 = staticSwitch15;
			#endif
			o.Albedo = ( _BaseColor * staticSwitch16 ).rgb;
			#ifdef _METALLICTEXTURE_ON
				float staticSwitch30 = tex2D( _TextureSample0, temp_output_29_0 ).r;
			#else
				float staticSwitch30 = _Metallic;
			#endif
			o.Metallic = staticSwitch30;
			#ifdef _ROUGHNESSTEXTURE_ON
				float staticSwitch25 = ( _Roughness * tex2D( _RoughnessT, temp_output_29_0 ).r );
			#else
				float staticSwitch25 = _Roughness;
			#endif
			o.Smoothness = staticSwitch25;
			o.Alpha = 1;
		}

		ENDCG
	}
	Fallback "Diffuse"
}
/*ASEBEGIN
Version=19105
Node;AmplifyShaderEditor.TextureCoordinatesNode;27;-2357.259,112.3641;Inherit;False;0;-1;2;3;2;SAMPLER2D;;False;0;FLOAT2;1,1;False;1;FLOAT2;0,0;False;5;FLOAT2;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.RangedFloatNode;28;-2432.489,359.1995;Inherit;False;Property;_UV;UV;7;0;Create;True;0;0;0;False;0;False;1;5.21;1;10;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;29;-2121.489,288.1995;Inherit;False;2;2;0;FLOAT2;0,0;False;1;FLOAT;0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.ColorNode;12;-1804.956,-508.3506;Inherit;False;Property;_Color;Color;6;0;Create;True;0;0;0;False;0;False;1,1,1,0;0.2980392,0.4581928,0.5960784,1;True;0;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;11;-1867.526,-295.7316;Inherit;True;Property;Material_Texture2D_1;Albedo;0;0;Create;False;0;0;0;False;0;False;-1;abc00000000011835080966170663043;abc00000000003652513706357481624;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;14;-1524.518,-437.0915;Inherit;False;2;2;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.RangedFloatNode;13;-1626.264,-616.4008;Inherit;False;Property;_BaseColor;BaseColor;2;0;Create;True;1;Material_1;0;0;False;0;False;1;1.17;0;5;0;1;FLOAT;0
Node;AmplifyShaderEditor.StaticSwitch;15;-1365.747,-484.3315;Inherit;False;Property;_UseColor;UseColor;5;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.SamplerNode;24;-1234.185,278.794;Inherit;True;Property;_RoughnessT;RoughnessT;11;0;Create;True;0;0;0;False;0;False;-1;abc00000000014223320513168256840;abc00000000014223320513168256840;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.RangedFloatNode;23;-1224.823,165.7971;Inherit;False;Property;_Roughness;Roughness;3;0;Create;True;0;0;0;False;0;False;0.5;0.5;0;2;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;26;-890.9659,249.2268;Inherit;False;2;2;0;FLOAT;0;False;1;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.StaticSwitch;16;-1125,-413.9164;Inherit;False;Property;_ColorTexture;ColorTexture;8;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.RangedFloatNode;10;-1329.738,-171.8484;Inherit;False;Property;_Metallic;Metallic;4;0;Create;True;0;0;0;False;0;False;0;0;0;1;0;1;FLOAT;0
Node;AmplifyShaderEditor.SamplerNode;31;-1599.449,-38.67294;Inherit;True;Property;_TextureSample0;Texture Sample 0;12;0;Create;True;0;0;0;False;0;False;-1;abc00000000006836548049067728764;abc00000000006836548049067728764;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;22;-1204.934,534.6415;Inherit;True;Property;Material_Texture2D_0;Normal;1;0;Create;False;0;0;0;False;0;False;-1;abc00000000016124000965088101700;abc00000000010912314784129947894;True;0;True;bump;Auto;True;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;FLOAT3;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.StaticSwitch;25;-747.9147,204.4365;Inherit;False;Property;_RoughnessTexture;RoughnessTexture;9;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;FLOAT;0;False;0;FLOAT;0;False;2;FLOAT;0;False;3;FLOAT;0;False;4;FLOAT;0;False;5;FLOAT;0;False;6;FLOAT;0;False;7;FLOAT;0;False;8;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.StaticSwitch;30;-997.8567,-102.0208;Inherit;False;Property;_MetallicTexture;MetallicTexture;10;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;FLOAT;0;False;0;FLOAT;0;False;2;FLOAT;0;False;3;FLOAT;0;False;4;FLOAT;0;False;5;FLOAT;0;False;6;FLOAT;0;False;7;FLOAT;0;False;8;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;17;-764.4704,-480.9181;Inherit;False;2;2;0;FLOAT;0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.StandardSurfaceOutputNode;0;61.51469,-47.53408;Float;False;True;-1;2;;0;0;Standard;M_Metallic;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;Back;0;False;;0;False;;False;0;False;;0;False;;False;0;Opaque;0.5;True;True;0;False;Opaque;;Geometry;All;12;all;True;True;True;True;0;False;;False;0;False;;255;False;;255;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;False;2;15;10;25;False;0.5;True;0;0;False;;0;False;;0;0;False;;0;False;;0;False;;0;False;;0;False;0;0,0,0,0;VertexOffset;True;False;Cylindrical;False;True;Relative;0;;-1;-1;-1;-1;0;False;0;0;False;;-1;0;False;;0;0;0;False;0.1;False;;0;False;;False;16;0;FLOAT3;0,0,0;False;1;FLOAT3;0,0,0;False;2;FLOAT3;0,0,0;False;3;FLOAT;0;False;4;FLOAT;0;False;5;FLOAT;0;False;6;FLOAT3;0,0,0;False;7;FLOAT3;0,0,0;False;8;FLOAT;0;False;9;FLOAT;0;False;10;FLOAT;0;False;13;FLOAT3;0,0,0;False;11;FLOAT3;0,0,0;False;12;FLOAT3;0,0,0;False;14;FLOAT4;0,0,0,0;False;15;FLOAT3;0,0,0;False;0
WireConnection;29;0;27;0
WireConnection;29;1;28;0
WireConnection;11;1;29;0
WireConnection;14;0;12;0
WireConnection;14;1;11;0
WireConnection;15;1;13;0
WireConnection;15;0;14;0
WireConnection;24;1;29;0
WireConnection;26;0;23;0
WireConnection;26;1;24;1
WireConnection;16;1;15;0
WireConnection;16;0;11;0
WireConnection;31;1;29;0
WireConnection;22;1;29;0
WireConnection;25;1;23;0
WireConnection;25;0;26;0
WireConnection;30;1;10;0
WireConnection;30;0;31;1
WireConnection;17;0;13;0
WireConnection;17;1;16;0
WireConnection;0;0;17;0
WireConnection;0;1;22;0
WireConnection;0;3;30;0
WireConnection;0;4;25;0
ASEEND*/
//CHKSM=24D28FC1AB074000223AED5A680EC42A63D6FEA8