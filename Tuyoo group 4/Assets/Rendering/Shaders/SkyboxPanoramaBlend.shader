// Latitude-longitude sky for the dome meshes the levels use, holding two
// panoramas at once so the night sky can fade into the day one. The mapping
// matches Skybox/Panoramic, so swapping a dome over keeps its framing.
Shader "Custom/InvertedSkyboxPanorama"
{
    Properties
    {
        _DayTex ("Day Panorama", 2D) = "grey" {}
        _NightTex ("Night Panorama", 2D) = "black" {}
        _Blend ("Day Blend", Range(0,1)) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _Rotation ("Rotation", Range(0,360)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _DayTex;
            sampler2D _NightTex;
            float _Blend;
            float4 _Tint;
            float _Rotation;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; float3 texcoord : TEXCOORD0; };

            float3 RotateAroundY(float3 vertex, float degrees)
            {
                float alpha = degrees * UNITY_PI / 180.0;
                float sina, cosa;
                sincos(alpha, sina, cosa);
                float2x2 m = float2x2(cosa, -sina, sina, cosa);
                return float3(mul(m, vertex.xz), vertex.y).xzy;
            }

            float2 ToRadialCoords(float3 coords)
            {
                float3 normalized = normalize(coords);
                float latitude = acos(normalized.y);
                float longitude = atan2(normalized.z, normalized.x);
                float2 sphereCoords = float2(longitude, latitude) * float2(0.5 / UNITY_PI, 1.0 / UNITY_PI);
                return float2(0.5, 1.0) - sphereCoords;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = RotateAroundY(v.vertex.xyz, _Rotation);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = ToRadialCoords(i.texcoord);
                fixed4 day = tex2D(_DayTex, uv);
                fixed4 night = tex2D(_NightTex, uv);
                return lerp(night, day, _Blend) * _Tint;
            }
            ENDCG
        }
    }
}
