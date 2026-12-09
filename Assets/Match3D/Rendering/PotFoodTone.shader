Shader "Pot/Food Tone" {
    Properties {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.3
        _HighlightCompression ("Bright texel compression", Range(0, 1)) = 0
        _RedSaturation ("Red saturation", Range(0, 1)) = 1
        _CitrusHueShift ("Citrus hue shift", Range(-0.3, 0.3)) = 0
        _BakedContrast ("Warm baked detail", Range(0, 1)) = 0
        _CreamTone ("Pale cream warmth", Range(0, 1.5)) = 0
        _LeafTone ("Green leaf correction", Range(0, 1.5)) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surface Standard
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _HighlightCompression, _RedSaturation, _CitrusHueShift, _BakedContrast, _CreamTone, _LeafTone;

        struct Input {
            float2 uv_MainTex;
        };

        void Surface(Input input, inout SurfaceOutputStandard surface) {
            half3 color = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb;
            half redDominance = color.r - max(color.g, color.b);
            half redMask = smoothstep(0.09, 0.34, redDominance);
            half luma = dot(color, half3(0.2126, 0.7152, 0.0722));
            color = lerp(color, half3(luma, luma, luma), redMask * (1 - _RedSaturation));

            // Limit the shift to warm peel tones so green leaves and neutral highlights retain their color.
            half warmChroma = max(color.r - color.b, 0);
            half warmMask = smoothstep(0.08, 0.35, warmChroma) * smoothstep(0.02, 0.19, color.r - color.g);
            warmMask *= smoothstep(0.27, 0.65, color.r);
            color.g = saturate(color.g + _CitrusHueShift * warmChroma * warmMask);

            // Darken warm baked texels while leaving the pale rim and butter readable.
            half baked = warmMask * (1 - smoothstep(0.63, 0.86, color.g));
            color *= 1 - _BakedContrast * baked * half3(0.38, 0.62, 0.80);

            // Affect pale frosting and green leaves selectively, preserving fruit and flower colors.
            half pale = smoothstep(0.71, 0.95, min(color.r, min(color.g, color.b)));
            color *= 1 - _CreamTone * pale * half3(0.33, 0.39, 0.46);
            half leaf = smoothstep(0.08, 0.21, color.g - color.b) * smoothstep(0.13, 0.37, color.g - color.r);
            color *= 1 + _LeafTone * leaf * half3(0.13, -0.20, -0.34);

            half brightest = max(color.r, max(color.g, color.b));
            half highlights = smoothstep(0.42, 0.94, brightest);
            surface.Albedo = color * (1 - highlights * _HighlightCompression);
            surface.Metallic = 0;
            surface.Smoothness = _Glossiness;
            surface.Occlusion = 1;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
