// 016 树着色器（只用于显示，程序自写）。Quaternius Stylized Nature MegaKit 的树干与树叶共用：
// - 树叶贴图是白色遮罩 + alpha：颜色 = 季节色（底部 _LeafDark → 顶部 _LeafLight，按世界高度 / 树高）× 每棵树的色调 _Inst.rgb；
// - 树干贴图直接用（_IsLeaf = 0）；
// - 积雪：朝上的面按 _Snow 盖白，越靠上越多（冬季针叶树顶上有雪、下面露深绿；落叶树的枝上带雪）；
// - 双面（树叶是面片），背面翻转法线；alpha 测试 + 阴影；GPU 实例化（_Inst：rgb = 色调，a = 1 / 树高）。
// - keepalpha：烘焙远景面片时，画到的像素 alpha = 1，背景保持透明。
Shader "Weitian/Tree"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.45
        _IsLeaf ("Is leaf (0/1)", Float) = 1
        _LeafDark ("Leaf color (bottom)", Color) = (0.20, 0.33, 0.15, 1)
        _LeafLight ("Leaf color (top)", Color) = (0.42, 0.58, 0.24, 1)
        _BarkTint ("Bark tint", Color) = (1, 1, 1, 1)
        _Snow ("Snow amount", Range(0, 1)) = 0
        _SnowColor ("Snow color", Color) = (0.90, 0.92, 0.95, 1)
        _SnowMax ("Max snow on leaves", Range(0, 1)) = 0.78
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff addshadow keepalpha finalcolor:OpaqueAlpha
        #pragma multi_compile_instancing
        #pragma target 3.0

        sampler2D _MainTex;
        float _IsLeaf, _Snow, _SnowMax;
        fixed4 _LeafDark, _LeafLight, _BarkTint, _SnowColor;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Inst)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float face : VFACE;
        };

        // 烘焙远景面片时要靠 alpha 区分树和背景：画到的像素一律 alpha = 1（alpha 测试已经在前面丢掉了透明部分）
        void OpaqueAlpha(Input IN, SurfaceOutput o, inout fixed4 color) { color.a = 1; }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            float4 inst = UNITY_ACCESS_INSTANCED_PROP(Props, _Inst);
            if (inst.a <= 0) inst = float4(1, 1, 1, 1.0 / 14.0);
            float frac = saturate(IN.worldPos.y * inst.a);
            float3 leaf = lerp(_LeafDark.rgb, _LeafLight.rgb, smoothstep(0.25, 1.0, frac)) * inst.rgb;
            float3 c = _IsLeaf > 0.5 ? t.rgb * leaf : t.rgb * _BarkTint.rgb;
            float s;
            if (_IsLeaf > 0.5)
            {
                // 树叶面片：积雪与"从哪一面看"无关（远处面片从高处烘、近处真模型从低处看，两者要一样）：
                // 面片越平越容易积雪；越靠树顶越多；每片叶枝外侧（uv.y 大）积雪、靠树干的里侧露绿；上限 _SnowMax，保证看得到绿色
                // 016 阶段 4.1：针叶树的叶枝面片多是下垂、接近竖直的，原门槛（平 0.30–0.85、外侧 0.55–0.95）下几乎没雪，近景松树冬天仍是深绿、
                // 与远景已积雪的圆锥接不上；放宽门槛，并加一层与朝向无关的薄霜（0.15），让近景也一眼是雪季，同时仍露出叶枝里侧的深绿
                float flat = smoothstep(0.10, 0.70, abs(normalize(IN.worldNormal).y));
                float outer = smoothstep(0.30, 0.90, IN.uv_MainTex.y);
                float top = smoothstep(0.35, 1.0, frac);
                s = _Snow * saturate(flat * outer * 0.85 + top * outer * 0.35 + 0.15) * lerp(0.6, 1.0, frac);
                s = min(s, _SnowMax);
            }
            else
            {
                // 树干与枝（实心网格，看不到背面）：朝上的面积雪
                float ny = normalize(IN.worldNormal).y;
                s = _Snow * smoothstep(0.25, 0.80, ny) * lerp(0.35, 1.0, frac);
            }
            o.Albedo = lerp(c, _SnowColor.rgb, saturate(s));
            o.Alpha = t.a;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
