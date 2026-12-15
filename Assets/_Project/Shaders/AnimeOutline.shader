// 独立描边着色器（可选）：
// 把模型复制一份、赋给这个材质，即可得到纯描边效果。
// 主体材质 AnimeToon 已经自带描边 Pass，一般不需要单独使用本文件。
Shader "AnimeDemo/AnimeOutline"
{
    Properties
    {
        _OutlineColor ("描边颜色", Color) = (0.03,0.03,0.07,1)
        _OutlineWidth ("描边宽度", Range(0,0.2)) = 0.03
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _OutlineWidth;
            fixed4 _OutlineColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 position = v.vertex.xyz + normalize(v.normal) * _OutlineWidth;
                o.pos = UnityObjectToClipPos(float4(position, 1.0));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return fixed4(_OutlineColor.rgb, 1.0);
            }
            ENDCG
        }
    }
}
