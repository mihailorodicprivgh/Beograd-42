// Silueta grada iza ulice (blokovi iz build_osm.py add_skyline nemaju UV):
// boja fasade po zgradi (hash pozicije) + mreza prozora iz svetske pozicije, sa maglom.
// Prozori se uglacavaju preko fwidth, pa iz daljine ne trepere nego se stapaju u ton fasade.
Shader "Beograd42/SkylineWindows"
{
    Properties
    {
        _Floor ("Visina sprata (m)", Float) = 3.2
        _Bay ("Razmak prozora (m)", Float) = 2.8
        _Glass ("Staklo", Color) = (0.24, 0.31, 0.42, 1)
        _Lit ("Osvetljeno staklo", Color) = (0.93, 0.86, 0.62, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Floor, _Bay;
                half4 _Glass, _Lit;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float fog : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                o.wp = TransformObjectToWorld(i.pos.xyz);
                o.wn = TransformObjectToWorldNormal(i.n);
                o.pos = TransformWorldToHClip(o.wp);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // meka traka [a, b] u 0..1 sa sirinom ivice w (anti-aliasing)
            float band(float x, float a, float b, float w) { return smoothstep(a - w, a + w, x) * (1 - smoothstep(b - w, b + w, x)); }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 p = i.wp;
                // jedna "zgrada" ~ celija od 16 m duz ulice; boje beogradskih fasada (bez, oker, opeka, siva, krem)
                float h = hash(floor(float2(p.z / 16.0, p.x / 30.0)));
                half3 wall = h < 0.2 ? half3(0.85, 0.79, 0.66) : h < 0.4 ? half3(0.78, 0.60, 0.46)
                           : h < 0.6 ? half3(0.68, 0.70, 0.72) : h < 0.8 ? half3(0.88, 0.84, 0.74) : half3(0.74, 0.66, 0.55);
                half3 col;
                if (abs(n.y) > 0.5)
                    col = wall * 0.62;                                   // krov tamniji
                else
                {
                    bool sideFace = abs(n.x) > abs(n.z);                 // lice okrenuto ka ulici
                    float u = (sideFace ? p.z : p.x) / _Bay;
                    float v = p.y / _Floor;
                    float wu = fwidth(u), wv = fwidth(v);
                    float win = band(frac(u), 0.28, 0.72, wu) * band(frac(v), 0.32, 0.78, wv) * step(1.0, v);
                    half3 glass = hash(floor(float2(u, v)) + h) > 0.82 ? _Lit.rgb : _Glass.rgb;
                    col = lerp(wall, glass, win) * (sideFace ? 1.0 : 0.82);
                }
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
