Shader "Pot/Projected Food Detail" {
    Properties {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Original smoothness", Range(0,1)) = .3
        _Metallic ("Metallic", Range(0,1)) = 0
        _DetailSurface ("Height (R) and roughness (G)", 2D) = "gray" {}
        _DetailCenter ("Mesh center", Vector) = (0,0,0,0)
        _DetailScale ("Mesh scale", Float) = 1
        _Strength ("Height in scene units", Float) = .035
        _RoughMix ("Roughness weight", Range(0,1)) = .75
        _Glaze ("Glaze response", Range(0,1)) = 0
        _BodyMaskWeight ("Preserve neutral trim", Range(0,1)) = 0
        _BodyColorThreshold ("Trim color threshold", Range(0,1)) = .1
        _DetailReferenceScale ("Board scale", Float) = 1
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:projectVertex
        #pragma target 3.0
        sampler2D _MainTex, _DetailSurface;
        half4 _Color;
        half _Glossiness, _Metallic, _Strength, _RoughMix, _Glaze;
        half _BodyMaskWeight, _BodyColorThreshold;
        float3 _DetailCenter;
        float _DetailScale, _DetailReferenceScale;
        struct Input {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float3 localPosition;
            float4 localNormalAndScale;
            INTERNAL_DATA
        };
        void projectVertex(inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.localPosition = (v.vertex.xyz - _DetailCenter) * _DetailScale + 0.5;
            o.localNormalAndScale.xyz = v.normal;
            o.localNormalAndScale.w = length(mul((float3x3)unity_ObjectToWorld, float3(1,0,0))) / _DetailReferenceScale;
            // Color palette UVs may be constant. Build a basis from the mesh normal.
            float3 axis = abs(v.normal.x) < .8 ? float3(1,0,0) : float3(0,1,0);
            v.tangent = float4(normalize(axis - v.normal * dot(axis, v.normal)), 1);
        }
        void surf(Input input, inout SurfaceOutputStandard o) {
            half3 albedo = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb;
            float3 n = normalize(WorldNormalVector(input, float3(0,0,1)));
            float3 localNormal = normalize(input.localNormalAndScale.xyz);
            float3 weights = pow(abs(localNormal), 5);
            weights /= weights.x + weights.y + weights.z;
            float3 p = input.localPosition;
            float2 material = tex2D(_DetailSurface, p.zy).rg * weights.x +
                              tex2D(_DetailSurface, p.xz).rg * weights.y +
                              tex2D(_DetailSurface, p.xy).rg * weights.z;
            float glaze = _Glaze * saturate((.58 - albedo.g) * 3);
            float coloredBody = smoothstep(_BodyColorThreshold, _BodyColorThreshold + .07, albedo.r - albedo.b);
            float detailMask = lerp(1, coloredBody, _BodyMaskWeight);
            float height = (material.r - .5 * _BodyMaskWeight) * _Strength *
                           input.localNormalAndScale.w * (1 - .60 * glaze) * detailMask;
            // Convert the height gradient in screen space to a world-space normal.
            float3 dx = ddx(input.worldPos);
            float3 dy = ddy(input.worldPos);
            float3 r1 = cross(dy, n);
            float3 r2 = cross(n, dx);
            float determinant = dot(dx, r1);
            float3 detail = normalize(max(1e-8, abs(determinant)) * n -
                           sign(determinant) * (ddx(height) * r1 + ddy(height) * r2));
            float3 t = normalize(WorldNormalVector(input, float3(1,0,0)));
            float3 b = normalize(WorldNormalVector(input, float3(0,1,0)));
            o.Normal = float3(dot(detail,t), dot(detail,b), dot(detail,n));
            o.Albedo = albedo;
            o.Alpha = 1;
            o.Metallic = _Metallic;
            o.Smoothness = lerp(_Glossiness, 1 - saturate(material.g - .31 * glaze), _RoughMix * detailMask);
        }
        ENDCG
    }
    FallBack "Standard"
}
