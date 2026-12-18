// Gradient sky for the campus: zenith-to-horizon blend like the 「场景设定」 sheet, a soft sun disc,
// drifting procedural clouds (lit from the sky colours, so they darken with the day cycle),
// and stars that fade in at night. DayLighting drives the colours per material from the game clock.
Shader "CampusRx/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.56, 0.71, 0.81, 1)
        _Horizon ("Horizon", Color) = (0.88, 0.92, 0.93, 1)
        _Ground ("Below Horizon", Color) = (0.83, 0.87, 0.88, 1)
        _SunColor ("Sun Disc", Color) = (1, 0.96, 0.88, 1)
        _SunDir ("Sun Direction (towards sun)", Vector) = (0.4, 0.7, 0.3, 0)
        _SunSize ("Sun Size", Range(0.0005, 0.02)) = 0.0025
        _Stars ("Star Strength", Range(0, 2)) = 0
        _HorizonSharpness ("Horizon Sharpness", Range(0.2, 2)) = 0.55
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.5
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.9
        _CloudScale ("Cloud Scale", Range(0.1, 4)) = 1.1
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.05)) = 0.006
        _CloudBrightness ("Cloud Brightness", Range(0.5, 2)) = 1.15
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Ground, _SunColor;
                float4 _SunDir;
                float _SunSize, _Stars, _HorizonSharpness;
                float _CloudCoverage, _CloudOpacity, _CloudScale, _CloudSpeed, _CloudBrightness;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.dir = i.pos.xyz; return o; }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(float3(i, 1.0)), b = Hash(float3(i + float2(1, 0), 1.0));
                float c = Hash(float3(i + float2(0, 1), 1.0)), d = Hash(float3(i + float2(1, 1), 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * Noise2(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 frag (V i) : SV_Target
            {
                float3 v = normalize(i.dir);
                float h = v.y;
                half3 col = h >= 0 ? lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(h), _HorizonSharpness))
                                   : lerp(_Horizon.rgb, _Ground.rgb, saturate(-h * 6.0));
                float3 s = normalize(_SunDir.xyz);
                float d = dot(v, s);
                float above = saturate(s.y * 8.0 + 0.2);
                col += _SunColor.rgb * (smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, d) * 2.0 + pow(saturate(d), 48.0) * 0.25) * above;
                if (h > 0.0 && _CloudOpacity > 0.001)
                {
                    // Project onto a flat cloud layer; fade towards the horizon where the layer gets thin.
                    float2 uv = v.xz / (h + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = Fbm(uv * 1.7);
                    float cover = smoothstep(1.0 - _CloudCoverage, 1.0 - _CloudCoverage + 0.28, n);
                    float shade = saturate((n - (1.0 - _CloudCoverage)) * 2.2); // thicker = darker underside
                    float lum = dot(_Horizon.rgb, float3(0.299, 0.587, 0.114));
                    half3 lit = lerp(half3(1, 1, 1), _SunColor.rgb, 0.25) * lum * _CloudBrightness;
                    half3 under = lerp(_Zenith.rgb, _Horizon.rgb, 0.5) * 0.85;
                    half3 cloud = lerp(lit, under, shade * 0.55);
                    col = lerp(col, cloud, cover * _CloudOpacity * saturate(h * 6.0));
                }
                if (_Stars > 0.001 && h > 0)
                {
                    float3 p = v * 220.0;
                    float3 cell = floor(p);
                    float r = Hash(cell);
                    float star = step(0.985, r) * saturate(1.0 - length(frac(p) - 0.5) * 3.0);
                    col += star * _Stars * saturate(h * 5.0) * (0.6 + 0.4 * Hash(cell + 7.0));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
