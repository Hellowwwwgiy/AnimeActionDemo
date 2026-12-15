// 赛博朋克后处理：亮度提取 → 高斯模糊 → Bloom 叠加 → ACES 色调映射 → 暗角 / 扫描线 / 色差
// 仅用于内置渲染管线，由 PostFXController 通过 OnRenderImage 调用
Shader "Hidden/AnimeDemo/PostFX"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;

    sampler2D _BloomTex;
    sampler2D _BloomTex2;

    float _Threshold;
    float _Knee;
    float _BloomIntensity;
    float _BloomWeight;
    float _BloomWeight2;
    float _Exposure;
    float _Aberration;
    float _VignetteStrength;
    float _ScanlineStrength;
    float _ScanlineCount;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    // ---------- Pass 0：亮度提取 ----------
    fixed4 fragBright(v2f i) : SV_Target
    {
        half3 color = tex2D(_MainTex, i.uv).rgb;
        half luminance = dot(color, half3(0.2126h, 0.7152h, 0.0722h));

        // 软阈值：阈值附近平滑过渡，避免光晕边缘出现硬边
        half soft = clamp(luminance - _Threshold + _Knee, 0.0h, 2.0h * _Knee);
        soft = soft * soft / (4.0h * _Knee + 0.0001h);

        half contribution = max(soft, luminance - _Threshold) / max(luminance, 0.0001h);
        return fixed4(color * contribution * _BloomIntensity, 1.0);
    }

    // ---------- Pass 1/2：可分离高斯模糊（5 抽样） ----------
    fixed4 fragBlurHorizontal(v2f i) : SV_Target
    {
        float2 texel = float2(_MainTex_TexelSize.x, 0.0);

        half3 sum = tex2D(_MainTex, i.uv).rgb * 0.2270270h;
        sum += tex2D(_MainTex, i.uv + texel * 1.3846154).rgb * 0.3162162h;
        sum += tex2D(_MainTex, i.uv - texel * 1.3846154).rgb * 0.3162162h;
        sum += tex2D(_MainTex, i.uv + texel * 3.2307692).rgb * 0.0702702h;
        sum += tex2D(_MainTex, i.uv - texel * 3.2307692).rgb * 0.0702702h;

        return fixed4(sum, 1.0);
    }

    fixed4 fragBlurVertical(v2f i) : SV_Target
    {
        float2 texel = float2(0.0, _MainTex_TexelSize.y);

        half3 sum = tex2D(_MainTex, i.uv).rgb * 0.2270270h;
        sum += tex2D(_MainTex, i.uv + texel * 1.3846154).rgb * 0.3162162h;
        sum += tex2D(_MainTex, i.uv - texel * 1.3846154).rgb * 0.3162162h;
        sum += tex2D(_MainTex, i.uv + texel * 3.2307692).rgb * 0.0702702h;
        sum += tex2D(_MainTex, i.uv - texel * 3.2307692).rgb * 0.0702702h;

        return fixed4(sum, 1.0);
    }

    // ---------- Pass 3：双线性降采样 ----------
    fixed4 fragCopy(v2f i) : SV_Target
    {
        return tex2D(_MainTex, i.uv);
    }

    // ---------- Pass 4：最终合成 ----------
    fixed4 fragComposite(v2f i) : SV_Target
    {
        float2 uv = i.uv;
        float2 centered = uv - 0.5;

        // 径向色差：R/B 通道沿径向错开，营造镜头味
        float2 offset = centered * _Aberration;

        half3 baseColor;
        baseColor.r = tex2D(_MainTex, uv + offset).r;
        baseColor.g = tex2D(_MainTex, uv).g;
        baseColor.b = tex2D(_MainTex, uv - offset).b;

        // 两级 Bloom 叠加
        half3 bloom = tex2D(_BloomTex, uv).rgb * _BloomWeight
                    + tex2D(_BloomTex2, uv).rgb * _BloomWeight2;

        half3 color = baseColor + bloom;
        color *= _Exposure;

        // ACES 近似曲线：压亮部、保中间调
        color = (color * (2.51h * color + 0.03h)) / (color * (2.43h * color + 0.59h) + 0.14h);
        color = saturate(color);

        // 扫描线
        half scan = 0.5h + 0.5h * sin(uv.y * _ScanlineCount * 6.2831853h);
        color *= lerp(1.0h, scan, _ScanlineStrength);

        // 暗角
        half vignette = saturate(1.0h - dot(centered, centered) * _VignetteStrength);
        color *= vignette;

        return fixed4(color, 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurHorizontal
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurVertical
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragCopy
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }

    FallBack Off
}
