// 016 炊烟（只用于显示，程序自写）：每团烟是一块面向相机的四边形（顶点着色器按相机方向展开），
// 柔和的圆形渐隐 + 噪声边缘，半透明，随上升变大变淡（透明度与大小由 WorldRenderer 每帧写进 TEXCOORD1）。远景雾。
Shader "Weitian/Smoke"
{
    Properties
    {
        _Color ("Smoke color", Color) = (0.78, 0.77, 0.76, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Opacity;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 info : TEXCOORD1; };   // info = (角 x, 角 y, 半径, 透明度)
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float alpha : TEXCOORD1; float seed : TEXCOORD2; UNITY_FOG_COORDS(3) };

            v2f vert(appdata v)
            {
                v2f o;
                float3 center = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 wp = center + (right * v.info.x + up * v.info.y) * v.info.z;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                o.uv = v.uv;
                o.alpha = v.info.w;
                o.seed = frac(center.x * 0.37 + center.z * 0.71);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 c = i.uv * 2 - 1;
                float r = length(c);
                float n = Noise(i.uv * 4.0 + i.seed * 17.0) * 0.6 + Noise(i.uv * 9.0 - i.seed * 5.0) * 0.4;
                float a = (1 - smoothstep(0.25, 1.0, r + (n - 0.5) * 0.45)) * i.alpha * _Opacity;
                fixed4 col = fixed4(_Color.rgb * (0.92 + n * 0.12), a);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
