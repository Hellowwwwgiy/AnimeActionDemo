// 地面专用卡通着色器（四块人行道 + 路缘石）
// 与 AnimeToon 的区别，全部是为了消除“转动视角时大片地面闪烁”：
// 1. 没有描边 Pass —— 描边会把背面壳体也画一遍并写深度，35 米级的大平面上
//    这层壳体和地面互相抢深度，低视角掠过时表现为整片明暗跳变
// 2. 不采样法线贴图 —— 大片水平面在掠射角下法线贴图被强烈缩小（mip 剧烈切换），
//    再经过硬边明暗分层，就会变成随视角抖动的噪点
// 3. 不接收阴影、不投射阴影（noshadow + 渲染器上关闭）
// 4. 明暗过渡放宽（_RampSmooth 0.45），避免分界线在掠射角下抖动
Shader "AnimeDemo/GroundSurface"
{
    Properties
    {
        _Color ("基础颜色", Color) = (1,1,1,1)
        _MainTex ("主贴图", 2D) = "white" {}
        _ShadowColor ("阴影颜色", Color) = (0.10,0.10,0.15,1)
        _RampThreshold ("明暗分界", Range(0,1)) = 0.5
        _RampSmooth ("分界柔和度", Range(0.01,0.8)) = 0.45
        _LightScale ("灯光强度", Range(0,3)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100

        CGPROGRAM
        #pragma surface surf GroundLit noshadow nolightmap
        #pragma target 3.0

        fixed4 _Color;
        sampler2D _MainTex;
        fixed4 _ShadowColor;
        half _RampThreshold;
        half _RampSmooth;
        half _LightScale;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            half4 albedo = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = _Color.rgb * albedo.rgb;
            o.Alpha = 1.0;
        }

        half4 LightingGroundLit (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            // 半兰伯特 + 宽过渡的两段明暗：完全不依赖视线方向
            half wrapped = dot(normalize(s.Normal), normalize(lightDir)) * 0.5 + 0.5;
            half ramp = smoothstep(_RampThreshold - _RampSmooth,
                                   _RampThreshold + _RampSmooth,
                                   wrapped) * saturate(atten);

            half3 shadow = _ShadowColor.rgb * s.Albedo;
            half3 lit = s.Albedo * _LightScale;
            return half4(lerp(shadow, lit, ramp) * _LightColor0.rgb, s.Alpha);
        }
        ENDCG
    }

    FallBack "Diffuse"
}
