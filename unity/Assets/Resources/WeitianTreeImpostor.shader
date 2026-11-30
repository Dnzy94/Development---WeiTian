// 016 远处树木的面片（只用于显示，程序自写）：每棵树一块面向相机的四边形，贴图是运行时用真树模型烘焙的图集
// （同一个相机俯角、同一个太阳；季节变化时重新烘焙），所以远景里的树和近处的真模型长得一样。
// 遮罩图集（_MaskTex，r 通道）决定哪里是树（树着色器的输出不写 alpha）。顶点色 = 这棵树的色调（与近处实例化的 _Inst 相同）；alpha 测试；远景雾。
Shader "Weitian/TreeImpostor"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.35
        _Brightness ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex, _MaskTex;
            float _Cutoff, _Brightness;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                clip(tex2D(_MaskTex, i.uv).r - _Cutoff);
                fixed4 c = fixed4(t.rgb * i.color.rgb * 2.0 * _Brightness, 1);   // 顶点色存的是色调的一半
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
