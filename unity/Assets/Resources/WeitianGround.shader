// 016 地面着色器（只用于显示，程序自写；贴图是 Poly Haven 的 CC0 纹理）。
// _MainTex：WorldRenderer 画的地面底色（每格约 0.6 m 一个像素：地形色、水；不含泥土、阴影、暖光），alpha = 陆地系数。
// _MaskTex：r = 院子与中心空地的踩实泥土，g = 道路，b = 烘焙阴影的亮度系数（1 = 不变暗），a = 暖色光晕强度。
// 草地：底色 × 草地纹理（按世界坐标平铺，除以纹理平均色，只取明暗与色相的起伏）× 大尺度深浅（同一纹理放大到几十米）；
// 泥土、道路：季节泥土色 × 对应纹理；边缘用纹理的明暗做"高度混合"，边界不规则、不是模糊的一圈；
// 细节随距离淡出（远景只保留大尺度深浅），积雪时减弱。光照与 015 相同（Standard，金属度 0）。
Shader "Weitian/Ground"
{
    Properties
    {
        _MainTex ("Ground", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "black" {}
        _GrassTex ("Grass", 2D) = "grey" {}
        _DirtTex ("Dirt", 2D) = "grey" {}
        _PathTex ("Path", 2D) = "grey" {}
        _GrassAvg ("Grass average", Color) = (0.5, 0.5, 0.5, 1)
        _DirtAvg ("Dirt average", Color) = (0.5, 0.5, 0.5, 1)
        _PathAvg ("Path average", Color) = (0.5, 0.5, 0.5, 1)
        _DirtColor ("Dirt color", Color) = (0.56, 0.46, 0.32, 1)
        _GlowColor ("Glow color", Color) = (1, 0.66, 0.3, 1)
        _Tiles ("Tile meters: grass, dirt, path, macro", Vector) = (3.5, 7, 3.5, 45)
        _Strength ("Strength: grass, dirt, path, macro", Vector) = (0.6, 0.7, 0.7, 0.35)
        _Fade ("Detail fade start, end (m)", Vector) = (70, 220, 0, 0)
        _Snow ("Snow", Range(0, 1)) = 0
        _Glossiness ("Smoothness", Range(0, 1)) = 0.02
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex, _MaskTex, _GrassTex, _DirtTex, _PathTex;
        fixed4 _GrassAvg, _DirtAvg, _PathAvg, _DirtColor, _GlowColor;
        float4 _Tiles, _Strength, _Fade;
        float _Snow;
        half _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        float Lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 g = tex2D(_MainTex, IN.uv_MainTex);
            fixed4 m = tex2D(_MaskTex, IN.uv_MainTex);
            float2 w = IN.worldPos.xz;
            float dist = distance(_WorldSpaceCameraPos, IN.worldPos);
            float near = 1.0 - smoothstep(_Fade.x, _Fade.y, dist);
            float snowK = 1.0 - _Snow * 0.75;
            float land = g.a;

            // 草地：细节（近处）+ 大尺度深浅（任何距离）
            // 远处（超过淡出距离）不采样细节纹理，省三次采样
            float3 gt = float3(1, 1, 1), dt = _DirtAvg.rgb, pt = _PathAvg.rgb;
            if (near > 0.001)
            {
                gt = tex2D(_GrassTex, w / _Tiles.x).rgb / max(_GrassAvg.rgb, 0.05);
                if (m.r > 0.02) dt = tex2D(_DirtTex, w / _Tiles.y).rgb;   // 只在有泥土 / 道路的地方采样
                if (m.g > 0.02) pt = tex2D(_PathTex, w / _Tiles.z).rgb;
            }
            float3 gm = tex2D(_GrassTex, float2(w.x * 0.83 + w.y * 0.56, w.y * 0.83 - w.x * 0.56) / _Tiles.w).rgb / max(_GrassAvg.rgb, 0.05);
            float3 grass = g.rgb * lerp(1.0, gt, _Strength.x * near * snowK * land) * lerp(1.0, Lum(gm), _Strength.w * snowK * land);

            // 泥土与道路：高度混合（纹理明暗决定边界往哪边吃）
            float edgeNoise = Lum(gt) - 1.0;
            float wd = smoothstep(0.38, 0.62, m.r + (Lum(dt) / max(Lum(_DirtAvg.rgb), 0.05) - 1.0) * 0.22 - edgeNoise * 0.18) * land;
            float wr = smoothstep(0.40, 0.60, m.g + (Lum(pt) / max(Lum(_PathAvg.rgb), 0.05) - 1.0) * 0.18 - edgeNoise * 0.12) * land;
            float3 dirt = _DirtColor.rgb * lerp(1.0, dt / max(_DirtAvg.rgb, 0.05), _Strength.y * lerp(0.5, 1.0, near) * snowK);
            float3 path = _DirtColor.rgb * 1.04 * lerp(1.0, pt / max(_PathAvg.rgb, 0.05), _Strength.z * lerp(0.5, 1.0, near) * snowK);
            float3 c = lerp(grass, dirt, wd);
            c = lerp(c, path, wr);

            // 烘焙阴影、暖光
            c *= m.b;
            c = c + c * _GlowColor.rgb * m.a * 1.6 + _GlowColor.rgb * m.a * 0.35;

            o.Albedo = c;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
