// Uglasti oblaci (kocke): neosvetljeno, bez magle (stoje stotinama metara daleko),
// odozgo belo, odozdo plavicasto-sivo - lazno "sencenje" iz normale.
Shader "Beograd42/Cloud"
{
    Properties
    {
        _Top ("Vrh", Color) = (1, 1, 1, 1)
        _Side ("Strana", Color) = (0.90, 0.93, 0.97, 1)
        _Bottom ("Dno", Color) = (0.72, 0.78, 0.88, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Side, _Bottom;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.wn = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                float y = normalize(i.wn).y;
                half3 c = y > 0.5 ? _Top.rgb : y < -0.5 ? _Bottom.rgb : _Side.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
