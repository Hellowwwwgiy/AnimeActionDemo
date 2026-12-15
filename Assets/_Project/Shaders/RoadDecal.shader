// 路面贴花（斑马线、车道虚线）专用无光照着色器
// 关键点：
// 1. Offset -1,-1 施加多边形偏移，彻底消除与地面共面/近共面时的深度冲突（Z-Fighting）
// 2. ZWrite Off + Queue Geometry+10，保证在不透明地面之后绘制，且不参与深度写入
// 3. 不采样阴影，避免薄片几何在软阴影下明暗跳变
Shader "AnimeDemo/RoadDecal"
{
    Properties
    {
        _Color ("Color", Color) = (0.72, 0.70, 0.50, 1)
        _MainTex ("Albedo", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            Name "DECAL"

            Offset -1, -1
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }

    FallBack Off
}
