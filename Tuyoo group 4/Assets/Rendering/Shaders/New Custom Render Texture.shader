Shader "Custom/InvertedSkybox"
{
    Properties
    {
        _Cubemap ("Day Cubemap", CUBE) = "" {}
        _NightCubemap ("Night Cubemap", CUBE) = "" {}
        _Blend ("Day Blend", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Front     // Renders inside faces
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _Cubemap;
            samplerCUBE _NightCubemap;
            float _Blend;
            float4 _Tint;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; float3 texcoord : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 day = texCUBE(_Cubemap, i.texcoord);
                fixed4 night = texCUBE(_NightCubemap, i.texcoord);
                return lerp(night, day, _Blend) * _Tint;
            }
            ENDCG
        }
    }
}