// 016 阶段 4 暖光光晕（只用于显示，程序自写）：加色混合、面向相机的柔和圆斑，用于亮着的窗户与中心空地的篝火。
// 顶点：位置 = 光晕中心；uv0 = 角（0..1）；uv1 = (半径米, 最少像素, 闪烁种子, 强度)。
// 半径取 max(米数, 最少像素对应的世界尺寸)，所以拉远时仍有几个像素大，远景看得见；中心朝相机挪一点，不被墙面切掉一半。
// 雾里按距离淡到黑（加色混合的正确雾处理）。
Shader "Weitian/Glow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.7, 0.32, 1)
        _Flicker ("Flicker amount", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Flicker;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 info : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float strength : TEXCOORD1; UNITY_FOG_COORDS(2) };

            v2f vert(appdata v)
            {
                v2f o;
                float3 center = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float3 toCam = _WorldSpaceCameraPos - center;
                float dist = length(toCam);
                float worldPerPixel = 2.0 * dist / (unity_CameraProjection[1][1] * _ScreenParams.y);
                float t = _Time.y * 7.0 + v.info.z * 31.0;
                float flick = 1.0 + _Flicker * (sin(t) * 0.6 + sin(t * 2.3 + 1.7) * 0.4);
                float radius = max(v.info.x, v.info.y * worldPerPixel) * flick;
                center += toCam / max(dist, 0.001) * min(radius * 0.8, 2.0);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float2 c = v.uv * 2.0 - 1.0;
                float3 p = center + (right * c.x + up * c.y) * radius;
                o.pos = mul(UNITY_MATRIX_VP, float4(p, 1));
                o.uv = c;
                // 远处光晕变大（最少像素），亮度按面积补偿一点，免得远景一片糊亮
                float grow = v.info.x / max(radius, 0.001);
                o.strength = v.info.w * flick * lerp(0.55, 1.0, saturate(grow));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float a = exp(-r2 * 4.0) * saturate(1.0 - r2);
                fixed4 col = fixed4(_Color.rgb * a * i.strength, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
}
