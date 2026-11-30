// 016 树木面片烘焙用的遮罩着色器（只用于显示，程序自写）：与 Weitian/Tree 同样的 alpha 测试，画到的地方输出白色。
// 烘焙时先用真材质画颜色图集，再用这个画遮罩图集；远处的面片用遮罩决定哪里是树。
Shader "Weitian/TreeMask"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Cutoff;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); return o; }
            fixed4 frag(v2f i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - _Cutoff); return fixed4(1, 1, 1, 1); }
            ENDCG
        }
    }
}
