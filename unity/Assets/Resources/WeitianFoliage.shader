// 012 装饰植被着色器（只用于显示，程序自写，不是外部资源）。
// 顶点色编码：r = 调色板序号 / 7，g = 每棵树的明暗抖动（0–1），b = 积雪系数（0–1）。
// 调色板 _Pal[8] 由 WorldRenderer 按季节设置（WeitianVisual.json，Provisional）；积雪只落在朝上的面。
// 所有装饰树、地图外的远景林冠共用这一个材质，按区块合并网格，每块一次绘制。
Shader "Weitian/Foliage"
{
    Properties
    {
        _SnowColor ("Snow color", Color) = (0.9, 0.92, 0.95, 1)
        _Snow ("Snow amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0

        float4 _Pal[8];
        fixed4 _SnowColor;
        float _Snow;

        struct Input
        {
            float4 vcol;
            float3 wn;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcol = v.color;
            o.wn = UnityObjectToWorldNormal(v.normal);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            int idx = (int)(IN.vcol.r * 7.0 + 0.5);
            float3 c = _Pal[idx].rgb * (0.80 + 0.40 * IN.vcol.g);
            // 侧面与下半部略暗（没有实时阴影时也有体积感）
            c *= lerp(0.62, 1.0, smoothstep(-0.5, 0.85, IN.wn.y));
            float s = _Snow * IN.vcol.b * smoothstep(0.45, 0.90, IN.wn.y);
            o.Albedo = lerp(c, _SnowColor.rgb, s);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
