Shader "Path of Shadow/Vesper"
{
    Properties
    {
        _Glow ("Ember intensity", Range(0, 6)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Glow;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.color = color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Keep the silhouette readable in the dark even when the light is parked.
                half3 n = normalize(i.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight();
                half rim = 1 - saturate(abs(dot(n, view)));
                half sky = 0.52h + 0.28h * n.y + 0.25h * saturate(dot(n, view));
                half3 lit = sky + saturate(dot(n, sun.direction)) * min(sun.color, 1.0h);
                lit += half3(0.4h, 0.32h, 0.65h) * rim * rim;
                // Vertex alpha identifies the emissive panes, eyes and clasp.
                half pulse = 1 + 0.07h * sin(_Time.y * 7) + 0.03h * sin(_Time.y * 17);
                half3 color = i.color.rgb * lerp(lit, _Glow * pulse, i.color.a);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
