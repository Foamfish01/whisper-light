// Made with Amplify Shader Editor v1.9.1.5
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "M_BlendMasterTwoS"
{
	Properties
	{
		[Header(Material_1)][Header(_________________)]_Mat1_UV("Mat1_UV", Range( 0 , 20)) = 0.77
		_Mat1_TextureDetails("Mat1_TextureDetails", Range( 0 , 1)) = 0.327
		_Mat1_BaseColor("Mat1_BaseColor", Range( 0 , 5)) = 1
		_Mat1_Roughness("Mat1_Roughness", Range( 0 , 2)) = 0.5
		_Mat1_Metallic("Mat1_Metallic", Range( 0 , 1)) = 0
		[Toggle(_USECOLOR_ON)] _UseColor("UseColor", Float) = 0
		_Mat1_Color("Mat1_Color", Color) = (1,1,1,0)
		[Toggle(_MAT1_BAKEDNORMAL_ON)] _Mat1_BakedNormal("Mat1_BakedNormal", Float) = 0
		[Toggle(_MAT1_BAKEDMASKUV_ON)] _Mat1_BakedMaskUV("Mat1_BakedMaskUV", Float) = 0
		[Toggle(_MAT1_COLORTEXTURE_ON)] _Mat1_ColorTexture("Mat1_ColorTexture", Float) = 0
		[Toggle(_MAT1_ROUGHNESSTEXTURE_ON)] _Mat1_RoughnessTexture("Mat1_RoughnessTexture", Float) = 0
		_Mat1_BakedUV1("Mat1_BakedUV1", Range( 0 , 20)) = 1
		_Mat1_BaseTexture("Mat1_BaseTexture", 2D) = "white" {}
		_BakedNormal("BakedNormal", 2D) = "bump" {}
		_Mat1_RoughnessT("Mat1_RoughnessT", 2D) = "white" {}
		_Mat1_Base_Normal("Mat1_Base_Normal", 2D) = "bump" {}
		[Header(Material_2)][Header(_________________)]_Mat2_UV("Mat2_UV", Range( 0 , 20)) = 2
		_Mat2_BaseColor("Mat2_BaseColor", Range( 0 , 5)) = 3.75
		_Mat2_Roughness("Mat2_Roughness", Range( 0 , 2)) = 0
		_Mat2_Metallic("Mat2_Metallic", Range( 0 , 1)) = 0
		[Toggle(_USECOLOR_2_ON)] _UseColor_2("UseColor_2", Float) = 0
		_Mat2_Color("Mat2_Color", Color) = (1,1,1,0)
		[Toggle(_MAT2_COLORTEXTURE_ON)] _Mat2_ColorTexture("Mat2_ColorTexture", Float) = 1
		[Toggle(_MAT2_ROUGHNESSTEXTURE_ON)] _Mat2_RoughnessTexture("Mat2_RoughnessTexture", Float) = 0
		_Mat2_RoughnessT("Mat2_RoughnessT", 2D) = "white" {}
		_Mat2_BaseTexture("Mat2_BaseTexture", 2D) = "white" {}
		_Mat2_Base_Normal("Mat2_Base_Normal", 2D) = "bump" {}
		_T_VertexBlend_Mask("T_VertexBlend_Mask", 2D) = "white" {}
		[Header(Vertex Color)][Header(_____________________)]_VColor_G_Scale("VColor_G_Scale", Range( 0 , 10)) = 1.37
		_Global_G("Global_G", Range( 0 , 10)) = 1.1
		_T_Mask_Variation_A1("T_Mask_Variation_A1", 2D) = "white" {}
		_Normal_Power("Normal_Power", Range( 0 , 0.01)) = 0.00015
		[HideInInspector] _texcoord( "", 2D ) = "white" {}
		[HideInInspector] __dirty( "", Int ) = 1
	}

	SubShader
	{
		Tags{ "RenderType" = "Opaque"  "Queue" = "Geometry+0" }
		Cull Off
		CGINCLUDE
		#include "UnityStandardUtils.cginc"
		#include "UnityPBSLighting.cginc"
		#include "Lighting.cginc"
		#pragma target 3.0
		#pragma shader_feature_local _MAT1_BAKEDNORMAL_ON
		#pragma shader_feature_local _MAT2_COLORTEXTURE_ON
		#pragma shader_feature_local _USECOLOR_2_ON
		#pragma shader_feature_local _MAT1_COLORTEXTURE_ON
		#pragma shader_feature_local _USECOLOR_ON
		#pragma shader_feature_local _MAT1_BAKEDMASKUV_ON
		#pragma shader_feature_local _MAT2_ROUGHNESSTEXTURE_ON
		#pragma shader_feature_local _MAT1_ROUGHNESSTEXTURE_ON
		#ifdef UNITY_PASS_SHADOWCASTER
			#undef INTERNAL_DATA
			#undef WorldReflectionVector
			#undef WorldNormalVector
			#define INTERNAL_DATA half3 internalSurfaceTtoW0; half3 internalSurfaceTtoW1; half3 internalSurfaceTtoW2;
			#define WorldReflectionVector(data,normal) reflect (data.worldRefl, half3(dot(data.internalSurfaceTtoW0,normal), dot(data.internalSurfaceTtoW1,normal), dot(data.internalSurfaceTtoW2,normal)))
			#define WorldNormalVector(data,normal) half3(dot(data.internalSurfaceTtoW0,normal), dot(data.internalSurfaceTtoW1,normal), dot(data.internalSurfaceTtoW2,normal))
		#endif
		struct Input
		{
			float2 uv_texcoord;
			float4 vertexColor : COLOR;
			float3 worldPos;
			float3 worldNormal;
			INTERNAL_DATA
		};

		uniform sampler2D _Mat2_Base_Normal;
		uniform float _Mat2_UV;
		uniform sampler2D _Mat1_Base_Normal;
		uniform float _Mat1_UV;
		uniform sampler2D _T_VertexBlend_Mask;
		uniform float _VColor_G_Scale;
		uniform float _Global_G;
		uniform float _Normal_Power;
		uniform sampler2D _BakedNormal;
		uniform float _Mat1_BakedUV1;
		uniform float _Mat2_BaseColor;
		uniform float4 _Mat2_Color;
		uniform sampler2D _Mat2_BaseTexture;
		uniform float _Mat1_BaseColor;
		uniform float4 _Mat1_Color;
		uniform sampler2D _Mat1_BaseTexture;
		uniform sampler2D _T_Mask_Variation_A1;
		uniform float _Mat1_TextureDetails;
		uniform float _Mat2_Metallic;
		uniform float _Mat1_Metallic;
		uniform float _Mat2_Roughness;
		uniform sampler2D _Mat2_RoughnessT;
		uniform float _Mat1_Roughness;
		uniform sampler2D _Mat1_RoughnessT;

		void surf( Input i , inout SurfaceOutputStandard o )
		{
			float2 temp_output_50_0 = ( i.uv_texcoord * _Mat2_UV );
			float2 temp_output_46_0 = ( i.uv_texcoord * _Mat1_UV );
			float lerpResult84 = lerp( 1.0 , ( i.vertexColor.g + ( i.vertexColor.g * tex2D( _T_VertexBlend_Mask, ( i.uv_texcoord * _VColor_G_Scale ) ).r ) ) , _Global_G);
			float clampResult58 = clamp( lerpResult84 , 0.0 , 1.0 );
			float3 lerpResult18 = lerp( UnpackNormal( tex2D( _Mat2_Base_Normal, temp_output_50_0 ) ) , UnpackNormal( tex2D( _Mat1_Base_Normal, temp_output_46_0 ) ) , clampResult58);
			float3 ase_worldPos = i.worldPos;
			float3 ase_worldNormal = WorldNormalVector( i, float3( 0, 0, 1 ) );
			float3 temp_output_4_0_g15 = ase_worldNormal;
			float3 temp_output_14_0_g15 = cross( ddy( ase_worldPos ) , temp_output_4_0_g15 );
			float3 temp_output_9_0_g15 = ddx( ase_worldPos );
			float dotResult21_g15 = dot( temp_output_14_0_g15 , temp_output_9_0_g15 );
			float clampResult62 = clamp( lerpResult84 , 0.0 , 1.0 );
			float lerpResult67 = lerp( 0.0 , clampResult62 , _Normal_Power);
			float3 temp_cast_0 = (saturate( lerpResult67 )).xxx;
			float3 temp_output_1_0_g8 = temp_cast_0;
			float3 temp_output_2_0_g8 = ddx( temp_output_1_0_g8 );
			float temp_output_2_0_g15 = temp_output_1_0_g8.x;
			float3 temp_output_7_0_g8 = ddy( temp_output_1_0_g8 );
			float ifLocalVar17_g15 = 0;
			if( dotResult21_g15 > 0.0 )
				ifLocalVar17_g15 = 1.0;
			else if( dotResult21_g15 == 0.0 )
				ifLocalVar17_g15 = 0.0;
			else if( dotResult21_g15 < 0.0 )
				ifLocalVar17_g15 = -1.0;
			float3 normalizeResult23_g15 = normalize( ( ( abs( dotResult21_g15 ) * temp_output_4_0_g15 ) - ( ( ( ( ( temp_output_1_0_g8 + temp_output_2_0_g8 ).x - temp_output_2_0_g15 ) * temp_output_14_0_g15 ) + ( ( ( temp_output_1_0_g8 + temp_output_7_0_g8 ).x - temp_output_2_0_g15 ) * cross( temp_output_4_0_g15 , temp_output_9_0_g15 ) ) ) * ifLocalVar17_g15 ) ) );
			float3 ase_worldTangent = WorldNormalVector( i, float3( 1, 0, 0 ) );
			float3 ase_worldBitangent = WorldNormalVector( i, float3( 0, 1, 0 ) );
			float3x3 ase_worldToTangent = float3x3( ase_worldTangent, ase_worldBitangent, ase_worldNormal );
			float3 worldToTangentDir57 = mul( ase_worldToTangent, normalizeResult23_g15);
			float3 temp_output_68_0 = BlendNormals( lerpResult18 , worldToTangentDir57 );
			float2 temp_output_87_0 = ( i.uv_texcoord * _Mat1_BakedUV1 );
			#ifdef _MAT1_BAKEDNORMAL_ON
				float3 staticSwitch80 = BlendNormals( temp_output_68_0 , UnpackNormal( tex2D( _BakedNormal, temp_output_87_0 ) ) );
			#else
				float3 staticSwitch80 = temp_output_68_0;
			#endif
			o.Normal = staticSwitch80;
			float4 temp_cast_4 = (_Mat2_BaseColor).xxxx;
			float4 tex2DNode12 = tex2D( _Mat2_BaseTexture, temp_output_50_0 );
			#ifdef _USECOLOR_2_ON
				float4 staticSwitch77 = ( _Mat2_Color * tex2DNode12 );
			#else
				float4 staticSwitch77 = temp_cast_4;
			#endif
			#ifdef _MAT2_COLORTEXTURE_ON
				float4 staticSwitch11 = tex2DNode12;
			#else
				float4 staticSwitch11 = staticSwitch77;
			#endif
			float4 temp_output_36_0 = ( _Mat2_BaseColor * staticSwitch11 );
			float4 temp_cast_5 = (_Mat1_BaseColor).xxxx;
			float4 tex2DNode10 = tex2D( _Mat1_BaseTexture, temp_output_46_0 );
			#ifdef _USECOLOR_ON
				float4 staticSwitch53 = ( _Mat1_Color * tex2DNode10 );
			#else
				float4 staticSwitch53 = temp_cast_5;
			#endif
			#ifdef _MAT1_COLORTEXTURE_ON
				float4 staticSwitch9 = tex2DNode10;
			#else
				float4 staticSwitch9 = staticSwitch53;
			#endif
			float4 temp_output_42_0 = ( _Mat1_BaseColor * staticSwitch9 );
			#ifdef _MAT1_BAKEDMASKUV_ON
				float2 staticSwitch83 = temp_output_87_0;
			#else
				float2 staticSwitch83 = temp_output_46_0;
			#endif
			float4 tex2DNode40 = tex2D( _T_Mask_Variation_A1, staticSwitch83 );
			float4 lerpResult41 = lerp( temp_output_42_0 , temp_output_36_0 , tex2DNode40.r);
			float4 lerpResult44 = lerp( temp_output_42_0 , lerpResult41 , _Mat1_TextureDetails);
			float4 lerpResult17 = lerp( temp_output_36_0 , lerpResult44 , clampResult58);
			o.Albedo = lerpResult17.rgb;
			float lerpResult20 = lerp( _Mat2_Metallic , _Mat1_Metallic , clampResult58);
			o.Metallic = lerpResult20;
			float4 temp_cast_7 = (_Mat2_Roughness).xxxx;
			#ifdef _MAT2_ROUGHNESSTEXTURE_ON
				float4 staticSwitch15 = tex2D( _Mat2_RoughnessT, temp_output_50_0 );
			#else
				float4 staticSwitch15 = temp_cast_7;
			#endif
			float4 temp_cast_8 = (_Mat1_Roughness).xxxx;
			#ifdef _MAT1_ROUGHNESSTEXTURE_ON
				float4 staticSwitch13 = tex2D( _Mat1_RoughnessT, temp_output_46_0 );
			#else
				float4 staticSwitch13 = temp_cast_8;
			#endif
			float4 lerpResult78 = lerp( staticSwitch13 , staticSwitch15 , tex2DNode40.r);
			float4 lerpResult19 = lerp( staticSwitch15 , lerpResult78 , clampResult58);
			o.Smoothness = lerpResult19.r;
			o.Alpha = 1;
		}

		ENDCG
		CGPROGRAM
		#pragma surface surf Standard keepalpha fullforwardshadows 

		ENDCG
		Pass
		{
			Name "ShadowCaster"
			Tags{ "LightMode" = "ShadowCaster" }
			ZWrite On
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.0
			#pragma multi_compile_shadowcaster
			#pragma multi_compile UNITY_PASS_SHADOWCASTER
			#pragma skip_variants FOG_LINEAR FOG_EXP FOG_EXP2
			#include "HLSLSupport.cginc"
			#if ( SHADER_API_D3D11 || SHADER_API_GLCORE || SHADER_API_GLES || SHADER_API_GLES3 || SHADER_API_METAL || SHADER_API_VULKAN )
				#define CAN_SKIP_VPOS
			#endif
			#include "UnityCG.cginc"
			#include "Lighting.cginc"
			#include "UnityPBSLighting.cginc"
			struct v2f
			{
				V2F_SHADOW_CASTER;
				float2 customPack1 : TEXCOORD1;
				float4 tSpace0 : TEXCOORD2;
				float4 tSpace1 : TEXCOORD3;
				float4 tSpace2 : TEXCOORD4;
				half4 color : COLOR0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};
			v2f vert( appdata_full v )
			{
				v2f o;
				UNITY_SETUP_INSTANCE_ID( v );
				UNITY_INITIALIZE_OUTPUT( v2f, o );
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO( o );
				UNITY_TRANSFER_INSTANCE_ID( v, o );
				Input customInputData;
				float3 worldPos = mul( unity_ObjectToWorld, v.vertex ).xyz;
				half3 worldNormal = UnityObjectToWorldNormal( v.normal );
				half3 worldTangent = UnityObjectToWorldDir( v.tangent.xyz );
				half tangentSign = v.tangent.w * unity_WorldTransformParams.w;
				half3 worldBinormal = cross( worldNormal, worldTangent ) * tangentSign;
				o.tSpace0 = float4( worldTangent.x, worldBinormal.x, worldNormal.x, worldPos.x );
				o.tSpace1 = float4( worldTangent.y, worldBinormal.y, worldNormal.y, worldPos.y );
				o.tSpace2 = float4( worldTangent.z, worldBinormal.z, worldNormal.z, worldPos.z );
				o.customPack1.xy = customInputData.uv_texcoord;
				o.customPack1.xy = v.texcoord;
				TRANSFER_SHADOW_CASTER_NORMALOFFSET( o )
				o.color = v.color;
				return o;
			}
			half4 frag( v2f IN
			#if !defined( CAN_SKIP_VPOS )
			, UNITY_VPOS_TYPE vpos : VPOS
			#endif
			) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID( IN );
				Input surfIN;
				UNITY_INITIALIZE_OUTPUT( Input, surfIN );
				surfIN.uv_texcoord = IN.customPack1.xy;
				float3 worldPos = float3( IN.tSpace0.w, IN.tSpace1.w, IN.tSpace2.w );
				half3 worldViewDir = normalize( UnityWorldSpaceViewDir( worldPos ) );
				surfIN.worldPos = worldPos;
				surfIN.worldNormal = float3( IN.tSpace0.z, IN.tSpace1.z, IN.tSpace2.z );
				surfIN.internalSurfaceTtoW0 = IN.tSpace0.xyz;
				surfIN.internalSurfaceTtoW1 = IN.tSpace1.xyz;
				surfIN.internalSurfaceTtoW2 = IN.tSpace2.xyz;
				surfIN.vertexColor = IN.color;
				SurfaceOutputStandard o;
				UNITY_INITIALIZE_OUTPUT( SurfaceOutputStandard, o )
				surf( surfIN, o );
				#if defined( CAN_SKIP_VPOS )
				float2 vpos = IN.pos;
				#endif
				SHADOW_CASTER_FRAGMENT( IN )
			}
			ENDCG
		}
	}
	Fallback "Diffuse"
}
/*ASEBEGIN
Version=19105
Node;AmplifyShaderEditor.TextureCoordinatesNode;23;-4484.465,448.303;Inherit;False;0;-1;2;3;2;SAMPLER2D;;False;0;FLOAT2;1,1;False;1;FLOAT2;0,0;False;5;FLOAT2;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.RangedFloatNode;22;-4529.367,596.6958;Inherit;False;Property;_VColor_G_Scale;VColor_G_Scale;28;1;[Header];Create;True;2;Vertex Color;_____________________;0;0;False;0;False;1.37;1.37;0;10;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;25;-4161.965,492.603;Inherit;False;2;2;0;FLOAT2;0,0;False;1;FLOAT;0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.VertexColorNode;21;-3968.584,55.49733;Inherit;False;0;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;26;-3940.165,456.1935;Inherit;True;Property;_T_VertexBlend_Mask;T_VertexBlend_Mask;27;0;Create;True;0;0;0;False;0;False;-1;abc00000000013913144832383490117;abc00000000013913144832383490117;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;29;-3508.72,308.133;Inherit;False;2;2;0;FLOAT;0;False;1;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleAddOpNode;34;-3369.11,233.4552;Inherit;False;2;2;0;FLOAT;0;False;1;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;38;-3127.088,527.9711;Inherit;False;Property;_Global_G;Global_G;29;0;Create;True;0;0;0;False;0;False;1.1;1.1;0;10;0;1;FLOAT;0
Node;AmplifyShaderEditor.TextureCoordinatesNode;45;-3007.203,-1292.344;Inherit;False;0;-1;2;3;2;SAMPLER2D;;False;0;FLOAT2;1,1;False;1;FLOAT2;0,0;False;5;FLOAT2;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.RangedFloatNode;47;-2871.466,-831.1132;Inherit;False;Property;_Mat1_UV;Mat1_UV;0;1;[Header];Create;True;2;Material_1;_________________;0;0;False;0;False;0.77;14.4;0;20;0;1;FLOAT;0
Node;AmplifyShaderEditor.TextureCoordinatesNode;49;-2175.782,794.9487;Inherit;False;0;-1;2;3;2;SAMPLER2D;;False;0;FLOAT2;1,1;False;1;FLOAT2;0,0;False;5;FLOAT2;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.LerpOp;84;-2759.16,441.9735;Inherit;False;3;0;FLOAT;1;False;1;FLOAT;0;False;2;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;48;-2148.188,982.5687;Inherit;False;Property;_Mat2_UV;Mat2_UV;16;1;[Header];Create;True;2;Material_2;_________________;0;0;False;0;False;2;20;0;20;0;1;FLOAT;0
Node;AmplifyShaderEditor.ClampOpNode;62;-2565.708,622.1094;Inherit;False;3;0;FLOAT;0;False;1;FLOAT;0;False;2;FLOAT;1;False;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;63;-2710.291,923.7932;Inherit;False;Property;_Normal_Power;Normal_Power;31;0;Create;True;0;0;0;False;0;False;0.00015;0.00042;0;0.01;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;50;-1895.286,812.7576;Inherit;False;2;2;0;FLOAT2;0,0;False;1;FLOAT;0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;46;-2571.679,-1035.918;Inherit;False;2;2;0;FLOAT2;0,0;False;1;FLOAT;0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.LerpOp;67;-2392.476,862.1581;Inherit;False;3;0;FLOAT;0;False;1;FLOAT;0;False;2;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.SamplerNode;10;-2297.417,-619.2255;Inherit;True;Property;_Mat1_BaseTexture;Mat1_BaseTexture;12;0;Create;True;0;0;0;False;0;False;-1;abc00000000012436328587221969967;abc00000000006836548049067728764;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.ColorNode;52;-2350.779,-870.9109;Inherit;False;Property;_Mat1_Color;Mat1_Color;6;0;Create;True;0;0;0;False;0;False;1,1,1,0;0.09071048,0.1713419,0.3829999,0;True;0;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.ColorNode;76;-2046.572,551.8091;Inherit;False;Property;_Mat2_Color;Mat2_Color;21;0;Create;True;0;0;0;False;0;False;1,1,1,0;1,1,1,0;True;0;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;12;-1621.021,724.7871;Inherit;True;Property;_Mat2_BaseTexture;Mat2_BaseTexture;25;0;Create;True;0;0;0;False;0;False;-1;abc00000000007041358304285632009;abc00000000007041358304285632009;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SaturateNode;69;-1914.903,1692.971;Inherit;False;1;0;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;86;-3122.144,-1110.737;Inherit;False;Property;_Mat1_BakedUV1;Mat1_BakedUV1;11;0;Create;True;0;0;0;False;0;False;1;1;0;20;0;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;2;-2081.693,-964.5801;Inherit;False;Property;_Mat1_BaseColor;Mat1_BaseColor;2;0;Create;True;1;Material_1;0;0;False;0;False;1;1;0;5;0;1;FLOAT;0
Node;AmplifyShaderEditor.RangedFloatNode;6;-1740.719,421.8404;Inherit;False;Property;_Mat2_BaseColor;Mat2_BaseColor;17;0;Create;True;0;0;0;False;0;False;3.75;0.26;0;5;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;85;-1729.428,526.2179;Inherit;False;2;2;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;79;-1979.947,-785.2712;Inherit;False;2;2;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.FunctionNode;56;-1720.362,1672.341;Inherit;False;PreparePerturbNormalHQ;-1;;8;ce0790c3228f3654b818a19dd51453a4;0;1;1;FLOAT3;0,0,0;False;4;FLOAT3;0;FLOAT3;4;FLOAT3;6;FLOAT;9
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;87;-2695.929,-1372.63;Inherit;False;2;2;0;FLOAT2;0,0;False;1;FLOAT;0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.StaticSwitch;77;-1475.833,526.3207;Inherit;False;Property;_UseColor_2;UseColor_2;20;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.StaticSwitch;53;-1821.177,-832.5112;Inherit;False;Property;_UseColor;UseColor;5;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.StaticSwitch;9;-1580.43,-762.0961;Inherit;False;Property;_Mat1_ColorTexture;Mat1_ColorTexture;9;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.ClampOpNode;58;-2510.797,414.049;Inherit;False;3;0;FLOAT;0;False;1;FLOAT;0;False;2;FLOAT;1;False;1;FLOAT;0
Node;AmplifyShaderEditor.StaticSwitch;11;-1258.789,660.0801;Inherit;False;Property;_Mat2_ColorTexture;Mat2_ColorTexture;22;0;Create;True;0;0;0;False;0;False;0;1;1;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.SamplerNode;1;-1440.477,-568.6525;Inherit;True;Property;_Mat1_Base_Normal;Mat1_Base_Normal;15;0;Create;True;0;0;0;False;0;False;-1;abc00000000006103509228571946067;abc00000000006103509228571946067;True;0;True;bump;Auto;True;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;FLOAT3;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.FunctionNode;75;-1367.138,1682.894;Inherit;False;PerturbNormalHQ;-1;;15;45dff16e78a0685469fed8b5b46e4d96;0;4;1;FLOAT;0;False;2;FLOAT;0;False;3;FLOAT;0;False;4;FLOAT3;0,0,0;False;1;FLOAT3;0
Node;AmplifyShaderEditor.SamplerNode;5;-1276.416,770.4982;Inherit;True;Property;_Mat2_Base_Normal;Mat2_Base_Normal;26;0;Create;True;0;0;0;False;0;False;-1;abc00000000006103509228571946067;abc00000000006103509228571946067;True;0;True;bump;Auto;True;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;FLOAT3;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.StaticSwitch;83;-2080.71,-1099.329;Inherit;False;Property;_Mat1_BakedMaskUV;Mat1_BakedMaskUV;8;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;FLOAT2;0,0;False;0;FLOAT2;0,0;False;2;FLOAT2;0,0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT2;0,0;False;6;FLOAT2;0,0;False;7;FLOAT2;0,0;False;8;FLOAT2;0,0;False;1;FLOAT2;0
Node;AmplifyShaderEditor.LerpOp;18;-514.5466,-46.95919;Inherit;False;3;0;FLOAT3;0,0,0;False;1;FLOAT3;0,0,0;False;2;FLOAT;0;False;1;FLOAT3;0
Node;AmplifyShaderEditor.RangedFloatNode;3;-1721.088,-323.2767;Inherit;False;Property;_Mat1_Roughness;Mat1_Roughness;3;0;Create;True;0;0;0;False;0;False;0.5;0.5;0;2;0;1;FLOAT;0
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;42;-1219.9,-829.0978;Inherit;False;2;2;0;FLOAT;0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.SamplerNode;40;-1235.062,-1106.16;Inherit;True;Property;_T_Mask_Variation_A1;T_Mask_Variation_A1;30;0;Create;True;0;0;0;False;0;False;-1;abc00000000008775636167068768934;abc00000000008775636167068768934;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;14;-1768.151,-206.3795;Inherit;True;Property;_Mat1_RoughnessT;Mat1_RoughnessT;14;0;Create;True;0;0;0;False;0;False;-1;abc00000000014223320513168256840;abc00000000014223320513168256840;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SamplerNode;16;-1569.245,1097.788;Inherit;True;Property;_Mat2_RoughnessT;Mat2_RoughnessT;24;0;Create;True;0;0;0;False;0;False;-1;abc00000000014223320513168256840;abc00000000014223320513168256840;True;0;False;white;Auto;False;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;COLOR;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.SimpleMultiplyOpNode;36;-1003.413,517.7916;Inherit;False;2;2;0;FLOAT;0;False;1;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.RangedFloatNode;7;-1566.731,972.5568;Inherit;False;Property;_Mat2_Roughness;Mat2_Roughness;18;0;Create;True;0;0;0;False;0;False;0;0;0;2;0;1;FLOAT;0
Node;AmplifyShaderEditor.TransformDirectionNode;57;-856.8339,1693.267;Inherit;False;World;Tangent;False;Fast;False;1;0;FLOAT3;0,0,0;False;4;FLOAT3;0;FLOAT;1;FLOAT;2;FLOAT;3
Node;AmplifyShaderEditor.RangedFloatNode;43;-1058.529,-571.7177;Inherit;False;Property;_Mat1_TextureDetails;Mat1_TextureDetails;1;0;Create;True;0;0;0;False;0;False;0.327;0.13;0;1;0;1;FLOAT;0
Node;AmplifyShaderEditor.StaticSwitch;13;-1430.081,-261.2372;Inherit;False;Property;_Mat1_RoughnessTexture;Mat1_RoughnessTexture;10;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.StaticSwitch;15;-1245.402,1047.107;Inherit;False;Property;_Mat2_RoughnessTexture;Mat2_RoughnessTexture;23;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;COLOR;0,0,0,0;False;0;COLOR;0,0,0,0;False;2;COLOR;0,0,0,0;False;3;COLOR;0,0,0,0;False;4;COLOR;0,0,0,0;False;5;COLOR;0,0,0,0;False;6;COLOR;0,0,0,0;False;7;COLOR;0,0,0,0;False;8;COLOR;0,0,0,0;False;1;COLOR;0
Node;AmplifyShaderEditor.SamplerNode;81;-160.74,227.2795;Inherit;True;Property;_BakedNormal;BakedNormal;13;0;Create;True;0;0;0;False;0;False;-1;abc00000000014974086189499053042;abc00000000014974086189499053042;True;0;True;bump;Auto;True;Object;-1;Auto;Texture2D;8;0;SAMPLER2D;;False;1;FLOAT2;0,0;False;2;FLOAT;0;False;3;FLOAT2;0,0;False;4;FLOAT2;0,0;False;5;FLOAT;1;False;6;FLOAT;0;False;7;SAMPLERSTATE;;False;5;FLOAT3;0;FLOAT;1;FLOAT;2;FLOAT;3;FLOAT;4
Node;AmplifyShaderEditor.LerpOp;41;-830.6306,-709.9785;Inherit;False;3;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;2;FLOAT;0;False;1;COLOR;0
Node;AmplifyShaderEditor.BlendNormalsNode;68;-169.4203,-132.5318;Inherit;False;0;3;0;FLOAT3;0,0,0;False;1;FLOAT3;0,0,0;False;2;FLOAT3;0,0,0;False;1;FLOAT3;0
Node;AmplifyShaderEditor.RangedFloatNode;8;-1241.935,957.9409;Inherit;False;Property;_Mat2_Metallic;Mat2_Metallic;19;0;Create;True;0;0;0;False;0;False;0;0;0;1;0;1;FLOAT;0
Node;AmplifyShaderEditor.LerpOp;78;-694.4326,221.5442;Inherit;False;3;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;2;FLOAT;0;False;1;COLOR;0
Node;AmplifyShaderEditor.RangedFloatNode;4;-1283.155,-360.102;Inherit;False;Property;_Mat1_Metallic;Mat1_Metallic;4;0;Create;True;0;0;0;False;0;False;0;0;0;1;0;1;FLOAT;0
Node;AmplifyShaderEditor.BlendNormalsNode;82;29.28052,-25.37628;Inherit;False;0;3;0;FLOAT3;0,0,0;False;1;FLOAT3;0,0,0;False;2;FLOAT3;0,0,0;False;1;FLOAT3;0
Node;AmplifyShaderEditor.LerpOp;44;-727.3229,-591.3602;Inherit;False;3;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;2;FLOAT;0;False;1;COLOR;0
Node;AmplifyShaderEditor.LerpOp;17;-512.5402,-180.6163;Inherit;False;3;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;2;FLOAT;0;False;1;COLOR;0
Node;AmplifyShaderEditor.LerpOp;20;-516.1099,79.82659;Inherit;False;3;0;FLOAT;0;False;1;FLOAT;0;False;2;FLOAT;0;False;1;FLOAT;0
Node;AmplifyShaderEditor.LerpOp;19;-520.3776,206.3138;Inherit;False;3;0;COLOR;0,0,0,0;False;1;COLOR;0,0,0,0;False;2;FLOAT;0;False;1;COLOR;0
Node;AmplifyShaderEditor.StaticSwitch;80;224.0903,-145.3646;Inherit;False;Property;_Mat1_BakedNormal;Mat1_BakedNormal;7;0;Create;True;0;0;0;False;0;False;0;0;0;True;;Toggle;2;Key0;Key1;Create;True;True;All;9;1;FLOAT3;0,0,0;False;0;FLOAT3;0,0,0;False;2;FLOAT3;0,0,0;False;3;FLOAT3;0,0,0;False;4;FLOAT3;0,0,0;False;5;FLOAT3;0,0,0;False;6;FLOAT3;0,0,0;False;7;FLOAT3;0,0,0;False;8;FLOAT3;0,0,0;False;1;FLOAT3;0
Node;AmplifyShaderEditor.StandardSurfaceOutputNode;0;681.6649,-251.8612;Float;False;True;-1;2;;0;0;Standard;M_BlendMasterTwoS;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;False;Off;0;False;;0;False;;False;0;False;;0;False;;False;0;Opaque;0.5;True;True;0;False;Opaque;;Geometry;All;12;all;True;True;True;True;0;False;;False;0;False;;255;False;;255;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;0;False;;False;2;15;10;25;False;0.5;True;0;0;False;;0;False;;0;0;False;;0;False;;0;False;;0;False;;0;False;0;0,0,0,0;VertexOffset;True;False;Cylindrical;False;True;Relative;0;;-1;-1;-1;-1;0;False;0;0;False;;-1;0;False;;0;0;0;False;0.1;False;;0;False;;False;16;0;FLOAT3;0,0,0;False;1;FLOAT3;0,0,0;False;2;FLOAT3;0,0,0;False;3;FLOAT;0;False;4;FLOAT;0;False;5;FLOAT;0;False;6;FLOAT3;0,0,0;False;7;FLOAT3;0,0,0;False;8;FLOAT;0;False;9;FLOAT;0;False;10;FLOAT;0;False;13;FLOAT3;0,0,0;False;11;FLOAT3;0,0,0;False;12;FLOAT3;0,0,0;False;14;FLOAT4;0,0,0,0;False;15;FLOAT3;0,0,0;False;0
WireConnection;25;0;23;0
WireConnection;25;1;22;0
WireConnection;26;1;25;0
WireConnection;29;0;21;2
WireConnection;29;1;26;1
WireConnection;34;0;21;2
WireConnection;34;1;29;0
WireConnection;84;1;34;0
WireConnection;84;2;38;0
WireConnection;62;0;84;0
WireConnection;50;0;49;0
WireConnection;50;1;48;0
WireConnection;46;0;45;0
WireConnection;46;1;47;0
WireConnection;67;1;62;0
WireConnection;67;2;63;0
WireConnection;10;1;46;0
WireConnection;12;1;50;0
WireConnection;69;0;67;0
WireConnection;85;0;76;0
WireConnection;85;1;12;0
WireConnection;79;0;52;0
WireConnection;79;1;10;0
WireConnection;56;1;69;0
WireConnection;87;0;45;0
WireConnection;87;1;86;0
WireConnection;77;1;6;0
WireConnection;77;0;85;0
WireConnection;53;1;2;0
WireConnection;53;0;79;0
WireConnection;9;1;53;0
WireConnection;9;0;10;0
WireConnection;58;0;84;0
WireConnection;11;1;77;0
WireConnection;11;0;12;0
WireConnection;1;1;46;0
WireConnection;75;1;56;0
WireConnection;75;2;56;4
WireConnection;75;3;56;6
WireConnection;5;1;50;0
WireConnection;83;1;46;0
WireConnection;83;0;87;0
WireConnection;18;0;5;0
WireConnection;18;1;1;0
WireConnection;18;2;58;0
WireConnection;42;0;2;0
WireConnection;42;1;9;0
WireConnection;40;1;83;0
WireConnection;14;1;46;0
WireConnection;16;1;50;0
WireConnection;36;0;6;0
WireConnection;36;1;11;0
WireConnection;57;0;75;0
WireConnection;13;1;3;0
WireConnection;13;0;14;0
WireConnection;15;1;7;0
WireConnection;15;0;16;0
WireConnection;81;1;87;0
WireConnection;41;0;42;0
WireConnection;41;1;36;0
WireConnection;41;2;40;1
WireConnection;68;0;18;0
WireConnection;68;1;57;0
WireConnection;78;0;13;0
WireConnection;78;1;15;0
WireConnection;78;2;40;1
WireConnection;82;0;68;0
WireConnection;82;1;81;0
WireConnection;44;0;42;0
WireConnection;44;1;41;0
WireConnection;44;2;43;0
WireConnection;17;0;36;0
WireConnection;17;1;44;0
WireConnection;17;2;58;0
WireConnection;20;0;8;0
WireConnection;20;1;4;0
WireConnection;20;2;58;0
WireConnection;19;0;15;0
WireConnection;19;1;78;0
WireConnection;19;2;58;0
WireConnection;80;1;68;0
WireConnection;80;0;82;0
WireConnection;0;0;17;0
WireConnection;0;1;80;0
WireConnection;0;3;20;0
WireConnection;0;4;19;0
ASEEND*/
//CHKSM=27ABDAA065C809084D3E591B2645A7DE9819ADC9