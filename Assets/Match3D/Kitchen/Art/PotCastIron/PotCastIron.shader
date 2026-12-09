Shader "Pot/Cast Iron" {
    Properties {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 1)) = 0.65
        _MetallicGlossMap ("Metallic and smoothness", 2D) = "white" {}
        _GlossMapScale ("Smoothness", Range(0, 1)) = 0.6
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surface Standard vertex:Vertex noforwardadd
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _MetallicGlossMap;
        fixed4 _Color;
        half _BumpScale, _GlossMapScale;

        struct Input {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float2 uv_MetallicGlossMap;
            float2 bowlPosition;
        };

        void Vertex(inout appdata_full vertex, out Input input) {
            UNITY_INITIALIZE_OUTPUT(Input, input);
            // The mesh is centered at its bowl, with an outer radius of 0.181.
            input.bowlPosition = vertex.vertex.xz / 0.181;
        }

        void Surface(Input input, inout SurfaceOutputStandard surface) {
            half3 baseColor = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb;
            half2 bowl = input.bowlPosition;
            half radius = length(bowl);
            half wall = smoothstep(0.61, 0.88, radius);
            half lip = smoothstep(0.915, 0.955, radius) * (1 - smoothstep(0.981, 1.005, radius));
            half litEdge = smoothstep(-0.55, 0.85, dot(bowl, half2(0.85, -0.53)));
            half2 reflection = (bowl - half2(0.19, -0.25)) * half2(1.0, 1.28);
            half floorGlow = (1 - smoothstep(0.04, 0.54, length(reflection))) * (1 - wall);

            fixed4 metal = tex2D(_MetallicGlossMap, input.uv_MetallicGlossMap);
            surface.Albedo = baseColor * lerp(0.94, 0.58, wall);
            // A restrained environment reflection keeps the bowl readable in the pile's shadow.
            half ironGrain = lerp(0.88, 1.12, saturate(baseColor.r * 3));
            half ambientReflection = lerp(0.14, 0.085, wall)
                + floorGlow * 0.24 + lip * lerp(0.12, 0.31, litEdge);
            surface.Emission = half3(0.79, 0.76, 0.71) * ambientReflection * ironGrain;
            surface.Normal = UnpackScaleNormal(tex2D(_BumpMap, input.uv_BumpMap), _BumpScale);
            surface.Metallic = metal.r * 0.38;
            surface.Smoothness = metal.a * _GlossMapScale;
            surface.Occlusion = lerp(1, 0.69, wall * (1 - lip));
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
