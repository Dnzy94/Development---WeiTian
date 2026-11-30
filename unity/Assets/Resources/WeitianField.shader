// 016 田块着色器（只用于显示，程序自写）：按世界坐标画垄（行距 _RowMeters 米，沿 z 方向），相邻田格的垄连成一片。
// 垄沟是土色（_Soil），垄上是作物（_Crop），作物占垄宽的比例 _Cover（0 = 翻过的土 / 休耕，1 = 长满）；
// 作物沿垄有疏密起伏（春天是一丛一丛的苗），由世界坐标的哈希决定。颜色来自 Core 的田块阶段 × 季节（WorldRenderer 设）。
Shader "Weitian/Field"
{
    Properties
    {
        _Soil ("Soil", Color) = (0.40, 0.30, 0.20, 1)
        _Crop ("Crop", Color) = (0.30, 0.50, 0.20, 1)
        _Cover ("Crop cover (0-1)", Range(0, 1)) = 0.6
        _Clump ("Clumpiness (0-1)", Range(0, 1)) = 0.2
        _RowMeters ("Row spacing (m)", Float) = 0.9
        _Glossiness ("Smoothness", Range(0, 1)) = 0.03
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        fixed4 _Soil, _Crop;
        float _Cover, _Clump, _RowMeters;
        half _Glossiness;
        struct Input { float3 worldPos; };

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 w = IN.worldPos.xz;
            float row = frac(w.x / _RowMeters);
            float d = abs(row - 0.5) * 2.0;                       // 0 = 垄中心，1 = 垄沟
            float along = Noise(float2(w.x / _RowMeters * 3.0, w.y / 0.45));
            float cover = _Cover * lerp(1.0, smoothstep(0.25, 0.75, along), _Clump);
            float crop = 1.0 - smoothstep(cover - 0.12, cover + 0.02, d);
            float soilShade = lerp(1.08, 0.78, smoothstep(0.55, 1.0, d));   // 垄沟略暗
            float n = Noise(w * 0.5);   // 016：一次噪声同时给土与作物明暗（原来三次，远景整片田时太贵）
            float3 soil = _Soil.rgb * soilShade * (0.92 + n * 0.22);
            float3 plant = _Crop.rgb * (0.85 + (1.0 - n) * 0.3) * lerp(0.9, 1.1, 1.0 - d);
            o.Albedo = lerp(soil, plant, crop * step(0.001, _Cover));
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
