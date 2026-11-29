// Blood, scorch marks and tracers in the browser: one small shader with one batch size.
Shader "Horde/FlatWeb"
{
    Properties
    {
        _BaseMap("Map", 2D) = "white" {}
        _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Lit("Lit", Float) = 1
        _Src("Src", Float) = 5
        _Dst("Dst", Float) = 10
        _Z("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_Z]
            Offset -1, -1
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options forcemaxcount:250 assumeuniformscaling nolightprobe nolightmap
            #define _MAIN_LIGHT_SHADOWS_CASCADE 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float4 _BaseColor, _HordeSky;
            float _Lit;

            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; };

            V vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                o.ws = TransformObjectToWorld(v.pos);
                o.cs = TransformWorldToHClip(o.ws);
                o.uv = v.uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                if (_Lit > 0.5)
                {
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                    c.rgb *= _HordeSky.rgb + sun.color * (saturate(sun.direction.y) * sun.shadowAttenuation);
                }
                float f = unity_FogParams.x * length(i.ws - _WorldSpaceCameraPos);
                c.rgb = lerp(unity_FogColor.rgb, c.rgb, saturate(exp2(-f * f)));
                return c;
            }
            ENDHLSL
        }
    }
}
