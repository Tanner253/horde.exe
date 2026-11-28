// Ground thrown up by a blast: 1,381 pieces, each moved by its own recorded path (a row of the motion table),
// as the Zona project plays it. Lit simply: these are small, dark and moving.
Shader "Horde/FxBurst"
{
    Properties
    {
        [MainTexture] _BaseMap("Ground", 2D) = "white" {}
        _Motion("Motion", 2D) = "black" {}
        _Clock("Clock (s), size, turn, sink", Vector) = (0, 1, 0, 0)
        _Info("frames, pieces, big, fps", Vector) = (91, 1381, 0.238, 30)
        _Top("Top", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Motion);
            float4 _Clock, _Info, _Top;

            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 who : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float shade : TEXCOORD2; float fog : TEXCOORD3; };

            float3 Turn(float4 q, float3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

            V vert(A v)
            {
                int piece = (int)(v.who.x + 0.5);
                float fr = clamp(_Clock.x * _Info.w, 0.0, _Info.x - 1.001);
                int f = (int)fr;
                float w = fr - f;
                float4 pa = LOAD_TEXTURE2D_LOD(_Motion, int2(f * 2, piece), 0), qa = LOAD_TEXTURE2D_LOD(_Motion, int2(f * 2 + 1, piece), 0);
                float4 pb = LOAD_TEXTURE2D_LOD(_Motion, int2(f * 2 + 2, piece), 0), qb = LOAD_TEXTURE2D_LOD(_Motion, int2(f * 2 + 3, piece), 0);
                float there = lerp(pa.w, pb.w, w) * smoothstep(0.0, 0.07, _Clock.x);
                float3 own = Turn(normalize(lerp(qa, qb, w)), v.pos * _Info.z * there);
                float3 p = lerp(pa.xyz, pb.xyz, w) + own;
                float c = cos(_Clock.z), s = sin(_Clock.z);
                p = float3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c) * _Clock.y;
                p.y -= _Clock.w;
                V o;
                o.ws = TransformObjectToWorld(p);
                o.cs = TransformWorldToHClip(o.ws);
                o.uv = v.uv;
                o.shade = (0.82 + 0.36 * frac(v.who.x * 0.61803)) * lerp(1.0, 0.6, v.who.y);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.ws), ddx(i.ws)));
                n *= sign(dot(n, GetWorldSpaceViewDir(i.ws)));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Top.rgb * i.shade;
                half3 c = albedo * (l.color * l.shadowAttenuation * saturate(dot(n, l.direction)) + SampleSH(n));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
