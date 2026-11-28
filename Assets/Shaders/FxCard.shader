// Every card of fire, smoke, dust, blood, spark and flash, in one sorted mesh. Ported from the Zona project's
// blast and flame shaders: photographs of fire pushed about from inside so they boil, coloured by how hot each
// point is and cooling to soot; smoke lit from above and from the fire inside it. Premultiplied, so one draw
// both hides what is behind it and adds light.
Shader "Horde/FxCard"
{
    Properties
    {
        _Flames("Flames", 2D) = "black" {}
        _Sheet("Puffs", 2D) = "black" {}
        _Muzzle("Muzzle", 2D) = "black" {}
        _Ripple("Ripple", 2D) = "grey" {}
        _Day("Daylight", Float) = 0.95
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Flames); SAMPLER(sampler_Flames);
            TEXTURE2D(_Sheet);  SAMPLER(sampler_Sheet);
            TEXTURE2D(_Muzzle); SAMPLER(sampler_Muzzle);
            TEXTURE2D(_Ripple); SAMPLER(sampler_Ripple);
            float _HordeThermal;
            CBUFFER_START(UnityPerMaterial)
                float _Day;
            CBUFFER_END

            struct A
            {
                float3 pos  : POSITION;
                float4 on   : TEXCOORD0;   // xy: place on the card -1..1, zw: half width and height in metres
                float4 rect : TEXCOORD1;   // left, bottom, right, top on its sheet
                float4 tint : TEXCOORD2;
                float4 kind : TEXCOORD3;   // x: 0 puff, 1 fire, 2 muzzle, 3 puff that does not roll; y: glow; z: heat or fire light; w: its own number
                float4 more : TEXCOORD4;   // thick, heart, lit, how far over its floor (in soft lengths)
            };
            struct V
            {
                float4 cs   : SV_POSITION;
                float4 on   : TEXCOORD0;
                float4 rect : TEXCOORD1;
                float4 tint : TEXCOORD2;
                float4 kind : TEXCOORD3;
                float4 more : TEXCOORD4;
                float fog   : TEXCOORD5;
            };

            V vert(A v)
            {
                V o;
                o.cs = TransformWorldToHClip(v.pos);
                o.on = v.on; o.rect = v.rect; o.tint = v.tint; o.kind = v.kind; o.more = v.more;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            float2 Ripple(float2 uv) { return SAMPLE_TEXTURE2D(_Ripple, sampler_Ripple, uv).rg; }

            float4 frag(V i) : SV_Target
            {
                float fade = i.tint.a * smoothstep(0.0, 1.0, i.more.w);
                clip(fade - 0.003);
                float2 on = i.on.xy * 0.5 + 0.5;
                float own = i.kind.w;
                bool fire = i.kind.x > 0.5 && i.kind.x < 1.5;
                if (i.kind.x > 1.5 && i.kind.x < 2.5)
                {
                    // a tongue of burning gas along the barrel: its picture runs left to right
                    float2 uv = float2(lerp(i.rect.x, i.rect.z, on.y), on.x);
                    float m = SAMPLE_TEXTURE2D(_Muzzle, sampler_Muzzle, uv).r;
                    return float4(i.tint.rgb * m * fade * 1.4, m * fade * 0.4);
                }
                float rolls = i.kind.x < 2.5 ? 1.0 : 0.0;
                float2 at = i.on.xy * i.on.zw;
                float runs = _Time.y * (fire ? 2.3 : 0.42);
                float2 a = Ripple(at * 0.5 + float2(own * 3.7, own * 5.3 - runs * 0.5)) - 0.5;
                float2 b = Ripple(at * 1.5 + float2(own * 9.1 + runs * 0.3, own * 2.9 - runs * 0.9)).yx - 0.5;
                float2 push = (a * 0.2 + b * 0.08) * min(0.5 + 0.35 * max(i.on.z, i.on.w), 1.3) * rolls * (fire ? 1.0 : 0.8);
                float2 from = on + push / (2.0 * max(i.on.zw, 0.01));
                float edge = smoothstep(0.0, 0.08, from.x) * smoothstep(0.0, 0.08, 1.0 - from.x) * smoothstep(0.0, 0.08, from.y) * smoothstep(0.0, 0.08, 1.0 - from.y);
                edge = lerp(1.0, edge, rolls);
                float2 q = saturate(from);
                float2 uvq = float2(lerp(i.rect.x, i.rect.z, q.x), lerp(i.rect.y, i.rect.w, q.y));
                float3 body, light = 0;
                float alpha, covers;
                if (fire)
                {
                    float4 t = SAMPLE_TEXTURE2D(_Flames, sampler_Flames, uvq);
                    float hot = max(t.r, max(t.g, t.b));
                    float thin = smoothstep(0.02, 0.5, hot);
                    float heat = smoothstep(0.03, 0.75, dot(t.rgb, float3(0.3, 0.6, 0.1)));
                    float grain = Ripple(at * 2.9 + float2(own * 4.1 + runs * 0.2, own * 7.7 - runs * 1.2)).x;
                    heat = saturate(heat * (0.66 + 0.68 * grain));
                    float warm = min(i.kind.z, 1.0);
                    float cold = (1.0 - warm) * 1.3;
                    float burns = smoothstep(cold - 0.25, cold + 0.05, heat);
                    float red = lerp(0.75, 4.2, heat * heat) * max(i.kind.z, 1.0) * lerp(0.5, 1.0, warm);
                    // ACES whitens brights by itself: green carries the yellow, and a very hot core gets a little blue.
                    float g = min(t.g / max(t.r, 0.001), 0.56) * lerp(0.34, 0.80, warm * warm);
                    float3 flame = float3(red, red * g, red * (0.02 + 0.12 * heat * saturate(i.kind.z - 1.0)));
                    float3 soot = float3(0.045, 0.036, 0.03) * _Day + float3(0.35, 0.05, 0.0) * heat * warm;
                    // Soot that looks black to the eye is still hot to the thermal sight, and cools with the fire.
                    if (_HordeThermal > 0.5) { soot = (0.25 + 1.6 * heat) * (0.25 + 0.75 * warm); flame = red * 1.2; }
                    body = lerp(soot, flame, burns);
                    alpha = t.a * edge * fade * lerp(0.3, 1.0, thin) * smoothstep(0.02, 0.24, t.a) * lerp(0.6, 1.0, max(warm, 1.0 - burns));
                    light = body * 0.25 * burns;
                    covers = alpha;
                }
                else
                {
                    float d = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, uvq).r;
                    alpha = saturate(d * i.more.x) * edge * fade;
                    float dense = smoothstep(0.15, 0.85, d);
                    body = i.tint.rgb * lerp(1.0, i.more.y, dense) * _Day * i.more.z + float3(1.0, 0.36, 0.04) * i.kind.z * (0.12 + 0.88 * dense * dense);
                    body = lerp(body, i.tint.rgb, i.kind.y);
                    // The thermal sight sees through smoke and dust.
                    if (_HordeThermal > 0.5 && i.kind.y < 0.5) alpha *= 0.28;
                    covers = alpha * (1.0 - i.kind.y);
                }
                clip(alpha - 0.003);
                body = MixFog(body, i.fog);
                return float4(body * alpha + light * alpha, covers);
            }
            ENDHLSL
        }
    }
}
