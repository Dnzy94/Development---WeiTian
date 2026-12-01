// 016 阶段 4 冬季屋顶（只用于显示，程序自写）：瓦片贴图 × 瓦色，再按位置盖一层不完整的积雪。
// - 只盖朝上的坡面（世界法线 y 越大雪越多），竖直的山墙、檐口侧面不盖；
// - 屋檐一条和屋脊一条露出瓦色：按物体空间高度在屋顶最低 / 最高之间的比例 t（_RoofY = 最低 y, 最高 y，由 WorldRenderer 每座建筑设）；
// - 边界用世界坐标噪声打散，不是一条直线；雪面有轻微的明暗起伏。
// 远景里房屋因此是"白顶 + 深色檐线 + 深色屋脊"，能和雪地分开。
Shader "Weitian/RoofSnow"
{
    Properties
    {
        _MainTex ("Tiles", 2D) = "white" {}
        _Color ("Tile tint", Color) = (1, 1, 1, 1)
        _SnowColor ("Snow", Color) = (0.9, 0.92, 0.95, 1)
        _Snow ("Snow amount", Range(0, 1)) = 1
        _RoofY ("Roof min y, max y (object space)", Vector) = (3, 6, 0, 0)
        _Eave ("Bare eave fraction", Range(0, 0.5)) = 0.16
        _Ridge ("Bare ridge fraction", Range(0, 0.5)) = 0.09
        _Glossiness ("Smoothness", Range(0, 1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color, _SnowColor;
        float _Snow, _Eave, _Ridge;
        float4 _RoofY;
        half _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float objY;
            float upness;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objY = v.vertex.y;
            o.upness = UnityObjectToWorldNormal(v.normal).y;
        }

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 tile = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            float2 w = IN.worldPos.xz;
            float n = Noise(w * 1.3) * 0.65 + Noise(w * 4.1) * 0.35;      // 0..1
            float t = saturate((IN.objY - _RoofY.x) / max(0.01, _RoofY.y - _RoofY.x));
            float eave = smoothstep(_Eave * (0.55 + 0.9 * n), _Eave * (0.55 + 0.9 * n) + 0.07, t);
            float ridge = 1 - smoothstep(1 - _Ridge * (0.6 + 0.8 * n) - 0.05, 1 - _Ridge * (0.6 + 0.8 * n), t);
            float up = smoothstep(0.25, 0.55, IN.upness);
            float snow = saturate(eave * ridge * up * _Snow * 1.15);
            fixed3 snowCol = _SnowColor.rgb * (0.9 + 0.12 * n);
            o.Albedo = lerp(tile, snowCol, snow);
            o.Metallic = 0;
            o.Smoothness = lerp(_Glossiness, 0.18, snow);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
