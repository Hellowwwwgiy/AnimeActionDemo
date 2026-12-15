// 内置渲染管线卡通着色器
// - 两段式明暗（基于半兰伯特的 smoothstep 分层）
// - 边缘光、硬边高光、受击闪白（_Flash 由 MaterialPropertyBlock 驱动）
// - 同一 SubShader 内附带一次“背面外扩”描边 Pass（inverted hull）
Shader "AnimeDemo/AnimeToon"
{
    Properties
    {
        _Color ("基础颜色", Color) = (1,1,1,1)
        _MainTex ("主贴图", 2D) = "white" {}
        _NormalMap ("法线贴图", 2D) = "bump" {}
        _NormalStrength ("法线强度", Range(0,2)) = 1
        _ShadowColor ("阴影颜色", Color) = (0.35,0.35,0.5,1)
        _RampThreshold ("明暗分界", Range(0,1)) = 0.5
        _RampSmooth ("分界柔和度", Range(0.001,0.5)) = 0.05
        _RimColor ("边缘光颜色", Color) = (0.6,0.85,1,1)
        _RimPower ("边缘光锐度", Range(0.5,8)) = 3
        _RimIntensity ("边缘光强度", Range(0,3)) = 0.7
        _HighlightColor ("高光颜色", Color) = (1,1,1,1)
        _HighlightSize ("高光范围", Range(0,1)) = 0.93
        _OutlineColor ("描边颜色", Color) = (0.03,0.03,0.07,1)
        _OutlineWidth ("描边宽度", Range(0,0.2)) = 0.04
        _Flash ("受击闪白", Range(0,1)) = 0
        _FlashColor ("闪白颜色", Color) = (1,1,1,1)
        _ReflectionColor ("湿面反射颜色", Color) = (0.4,0.6,1,1)
        _ReflectionStrength ("湿面反射强度", Range(0,2)) = 0
        _ReflectionPower ("湿面反射锐度", Range(0.5,8)) = 3
        _ReflectionDistort ("反射扰动", Range(0,0.05)) = 0.008
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        // ================= 描边：正面剔除，沿法线外扩 =================
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual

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

        // ================= 卡通光照 =================
        CGPROGRAM
        #pragma surface surf AnimeToon addshadow fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;
        sampler2D _MainTex;
        sampler2D _NormalMap;
        half _NormalStrength;
        fixed4 _ShadowColor;
        half _RampThreshold;
        half _RampSmooth;
        fixed4 _RimColor;
        half _RimPower;
        half _RimIntensity;
        fixed4 _HighlightColor;
        half _HighlightSize;
        half _Flash;
        fixed4 _FlashColor;
        fixed4 _ReflectionColor;
        half _ReflectionStrength;
        half _ReflectionPower;
        half _ReflectionDistort;
        sampler2D _PlanarReflectionTex;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldNormal;
            float3 worldPos;
            float4 screenPos;
            // 使用法线贴图时，Unity 需要通过它把切线空间法线转到世界空间
            INTERNAL_DATA
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            half4 albedoSample = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = _Color.rgb * albedoSample.rgb;
            o.Alpha = 1.0;

            // 切线空间法线贴图：强度可调，默认 1
            half3 normalSample = UnpackNormal(tex2D(_NormalMap, IN.uv_MainTex));
            normalSample.xy *= _NormalStrength;
            o.Normal = normalize(normalSample);

            // 受击闪白（_Flash 由 MaterialPropertyBlock 每帧驱动）
            o.Emission = _FlashColor.rgb * _Flash;

            // 湿地面反射：菲涅尔 + 屏幕空间平面反射贴图（由 PlanarReflection 每帧写入全局纹理）
            // 世界法线取法线贴图扰动后的结果，保证反射与凹凸一致
            half3 worldNormal = WorldNormalVector(IN, o.Normal);
            half3 worldView = normalize(_WorldSpaceCameraPos - IN.worldPos);
            half fresnel = pow(1.0 - saturate(dot(worldNormal, worldView)), _ReflectionPower);

            half2 screenUv = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);

            // 雨夜涟漪：按世界坐标做正弦扰动，让倒影轻微晃动
            half2 ripple = half2(
                sin(IN.worldPos.x * 3.1 + _Time.y * 1.8),
                sin(IN.worldPos.z * 2.7 + _Time.y * 1.5)) * _ReflectionDistort;

            half3 reflection = tex2D(_PlanarReflectionTex, screenUv + ripple).rgb;

            o.Emission += reflection * fresnel * _ReflectionStrength * 0.9;
            o.Emission += _ReflectionColor.rgb * fresnel * _ReflectionStrength * 0.06;
        }

        half4 LightingAnimeToon (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 n = normalize(s.Normal);

            // 半兰伯特 -> 两段式明暗
            half wrapped = dot(n, lightDir) * 0.5 + 0.5;
            half ramp = smoothstep(_RampThreshold - _RampSmooth,
                                   _RampThreshold + _RampSmooth,
                                   wrapped);
            ramp *= saturate(atten);

            half3 diffuse = lerp(_ShadowColor.rgb * s.Albedo, s.Albedo, ramp) * _LightColor0.rgb;

            // 硬边高光
            half3 halfVector = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(n, halfVector)), 48.0);
            spec = smoothstep(_HighlightSize - 0.03, _HighlightSize + 0.03, spec) * atten;

            // 世界空间边缘光：必须乘 atten，否则点光在 range 边界外仍然贡献满额边缘光，
            // 物体在灯光范围边缘进出时会出现整层亮度跳变（画面忽明忽暗）
            half rim = 1.0 - saturate(dot(normalize(viewDir), n));
            half3 rimLight = _RimColor.rgb * pow(rim, _RimPower) * _RimIntensity * saturate(atten);

            return half4(diffuse + _HighlightColor.rgb * spec + rimLight, s.Alpha);
        }
        ENDCG
    }

    FallBack "Diffuse"
}
