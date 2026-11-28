#ifndef HORDE_CROWD_SKIN_INCLUDED
#define HORDE_CROWD_SKIN_INCLUDED

// GPU skinning for instanced crowds.
// _CrowdAnimTex holds one row per animation frame; each bone takes three texels (the rows of its 3x4 skinning
// matrix). Sampling between two rows with bilinear filtering interpolates the pose, so playback is smooth at any
// speed. Every instance carries its own frame rows, which is what lets thousands of bodies animate independently.

TEXTURE2D(_CrowdAnimTex);
float4 _CrowdAnimTexel;   // x = 1 / width, y = 1 / height

UNITY_INSTANCING_BUFFER_START(CrowdProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _CrowdAnim)   // x: frame row, y: second clip's frame row, z: weight of the second clip, w: gore 0..1
    UNITY_DEFINE_INSTANCED_PROP(float4, _CrowdTint)   // rgb: tint, a: burning 0..1
UNITY_INSTANCING_BUFFER_END(CrowdProps)

float3x4 CrowdBone(float bone, float v)
{
    float u = (bone * 3.0 + 0.5) * _CrowdAnimTexel.x;
    float4 r0 = SAMPLE_TEXTURE2D_LOD(_CrowdAnimTex, sampler_LinearClamp, float2(u, v), 0);
    float4 r1 = SAMPLE_TEXTURE2D_LOD(_CrowdAnimTex, sampler_LinearClamp, float2(u + _CrowdAnimTexel.x, v), 0);
    float4 r2 = SAMPLE_TEXTURE2D_LOD(_CrowdAnimTex, sampler_LinearClamp, float2(u + 2.0 * _CrowdAnimTexel.x, v), 0);
    return float3x4(r0, r1, r2);
}

float3x4 CrowdPose(float4 bones, float4 weights, float v)
{
#if defined(_CROWD_BONES_1)
    return CrowdBone(bones.x, v);
#elif defined(_CROWD_BONES_2)
    float w0 = weights.x / max(1e-5, weights.x + weights.y);
    return CrowdBone(bones.x, v) * w0 + CrowdBone(bones.y, v) * (1.0 - w0);
#else
    float3x4 m = CrowdBone(bones.x, v) * weights.x + CrowdBone(bones.y, v) * weights.y;
    m += CrowdBone(bones.z, v) * weights.z + CrowdBone(bones.w, v) * weights.w;
    return m;
#endif
}

void CrowdSkin(float4 bones, float4 weights, inout float3 positionOS, inout float3 normalOS)
{
    float4 anim = UNITY_ACCESS_INSTANCED_PROP(CrowdProps, _CrowdAnim);
    float3x4 m = CrowdPose(bones, weights, (anim.x + 0.5) * _CrowdAnimTexel.y);
#if defined(_CROWD_BLEND)
    if (anim.z > 0.002)
    {
        float3x4 mb = CrowdPose(bones, weights, (anim.y + 0.5) * _CrowdAnimTexel.y);
        m = m * (1.0 - anim.z) + mb * anim.z;
    }
#endif
    positionOS = mul(m, float4(positionOS, 1.0));
    normalOS = normalize(mul((float3x3)m, normalOS));
}

float CrowdHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float CrowdNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CrowdHash(i), CrowdHash(i + float2(1, 0)), f.x), lerp(CrowdHash(i + float2(0, 1)), CrowdHash(i + float2(1, 1)), f.x), f.y);
}

#endif
