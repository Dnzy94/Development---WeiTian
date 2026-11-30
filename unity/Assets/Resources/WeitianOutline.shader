// 014 选中描边（只用于显示，程序自写）：反向外壳法。沿法线把背面向外推，画成白色，
// 宽度按到相机的距离缩放，使描边在屏幕上的宽度大致恒定。只画在被选中建筑的合并网格上。
Shader "Weitian/Outline"
{
    Properties
    {
        _OutlineColor ("Outline color", Color) = (1, 1, 1, 1)
        _OutlinePixels ("Outline width (pixels)", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlinePixels;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                float dist = distance(_WorldSpaceCameraPos, world);
                // 每像素对应的世界长度 ≈ 2 * dist * tan(fov/2) / 屏幕高度；unity_CameraProjection._m11 = 1 / tan(fov/2)
                float perPixel = 2.0 * dist / (unity_CameraProjection._m11 * _ScreenParams.y);
                world += n * perPixel * _OutlinePixels;
                o.pos = UnityWorldToClipPos(float4(world, 1.0));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return _OutlineColor; }
            ENDCG
        }
    }
}
