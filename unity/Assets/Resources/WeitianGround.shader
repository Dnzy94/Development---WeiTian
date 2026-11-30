// 015 地面着色器（只用于显示，程序自写，不是外部资源）。
// _MainTex：WorldRenderer 画的地面贴图（每格约 0.6 m 一个像素：地形色、泥土、道路、水、烘焙阴影）；alpha = 陆地系数（水面 0），细节只加在陆地上。
// _DetailTex：程序生成的可平铺细节贴图（草叶斑点 + 中频起伏，灰度，0.5 = 不变），按世界坐标平铺（_DetailMeters 米一块），
// 低对比地乘到底色上；离相机 _FadeNear–_FadeFar 米之间淡出（远处不出现摩尔纹，远景与 014 相同）。
// 光照与 012/014 的地面一致（Standard，金属度 0，光滑度 _Glossiness）。
Shader "Weitian/Ground"
{
    Properties
    {
        _MainTex ("Ground", 2D) = "white" {}
        _DetailTex ("Detail", 2D) = "grey" {}
        _DetailMeters ("Detail tile size (m)", Float) = 6
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.35
        _FadeNear ("Detail fade start (m)", Float) = 60
        _FadeFar ("Detail fade end (m)", Float) = 160
        _Glossiness ("Smoothness", Range(0, 1)) = 0.02
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _DetailTex;
        float _DetailMeters, _DetailStrength, _FadeNear, _FadeFar;
        half _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 g = tex2D(_MainTex, IN.uv_MainTex);
            float2 duv = IN.worldPos.xz / _DetailMeters;
            // 两个尺度叠加（一个旋转过），减少平铺的重复感
            float d1 = tex2D(_DetailTex, duv).r;
            float d2 = tex2D(_DetailTex, float2(duv.x * 0.37 + duv.y * 0.21, duv.y * 0.37 - duv.x * 0.21) + 0.31).r;
            float d = d1 * 0.65 + d2 * 0.35;
            float dist = distance(_WorldSpaceCameraPos, IN.worldPos);
            float fade = 1.0 - smoothstep(_FadeNear, _FadeFar, dist);
            float k = _DetailStrength * fade * g.a;
            o.Albedo = g.rgb * (1.0 + (d - 0.5) * 2.0 * k);
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
