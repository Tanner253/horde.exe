// Turns the picture under it into its negative: the sight's black-hot setting. The picture is linear and mostly
// dark, so it is brightened four times first; otherwise everything cold would come out the same white.
Shader "Horde/ThermalInvert"
{
    Properties { [HideInInspector] _MainTex("", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        HLSLINCLUDE
        #include "UnityCG.cginc"
        float4 vert(float4 p : POSITION) : SV_POSITION { return UnityObjectToClipPos(p); }
        float4 one() : SV_Target { return float4(1, 1, 1, 1); }
        float4 grey() : SV_Target { return float4(0.62, 0.62, 0.62, 1); }
        ENDHLSL
        Pass { Blend DstColor One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment one
            ENDHLSL }
        Pass { Blend DstColor One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment one
            ENDHLSL }
        Pass { Blend OneMinusDstColor Zero
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment grey
            ENDHLSL }
    }
}
