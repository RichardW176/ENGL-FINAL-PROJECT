#ifndef CI_DEPTH_PASSES_INCLUDED
#define CI_DEPTH_PASSES_INCLUDED

// Minimal depth and depth-normals passes for the hand-written opaque shaders, so screen-space
// ambient occlusion and the camera depth texture treat them like any other URP surface.

struct CIDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct CIDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

CIDepthVaryings CIDepthVert(CIDepthAttributes v)
{
    CIDepthVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    return o;
}

half CIDepthFrag(CIDepthVaryings i) : SV_Target
{
    return i.positionCS.z;
}

half4 CIDepthNormalsFrag(CIDepthVaryings i) : SV_Target
{
    return half4(normalize(i.normalWS), 0.0);
}

#endif
