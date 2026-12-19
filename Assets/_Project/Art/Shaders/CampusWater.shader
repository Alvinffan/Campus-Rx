// Lake / river water for the campus (镜湖、明湖、河道).
// - Animated ripples: sum of travelling waves + fine noise, normal by finite differences (no textures).
// - Refraction of what is under the surface (_CameraOpaqueTexture) tinted from shallow to deep colour by the
//   water thickness read from the depth texture; fish and the bank stones show through near the surface.
// - Fresnel reflection of the sky gradient (global colours from DayLighting), so it darkens at night by itself.
// - Sun glints from the main light, and a faint edge line where the water meets the banks.
Shader "CampusRx/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Colour", Color) = (0.36, 0.46, 0.38, 1)
        _DeepColor ("Deep Colour", Color) = (0.12, 0.21, 0.19, 1)
        _DepthMaxDistance ("Depth For Deep Colour (m)", Range(0.2, 6)) = 0.9
        _Clarity ("Clarity (how much shows through)", Range(0, 1)) = 0.45
        _WaveScale ("Wave Scale", Range(0.05, 2)) = 0.45
        _WaveSpeed ("Wave Speed", Range(0, 3)) = 0.6
        _WaveStrength ("Wave Normal Strength", Range(0, 2)) = 0.55
        _FlowDir ("Flow Direction (xz)", Vector) = (1, 0, 0.3, 0)
        _Refraction ("Refraction Offset", Range(0, 0.1)) = 0.03
        _ReflectionStrength ("Reflection Strength", Range(0, 1.5)) = 0.9
        _PlanarDistort ("Mirror Reflection Ripple Distortion", Range(0, 0.1)) = 0.025
        _PlanarBoost ("Mirror Reflection Extra Strength", Range(0, 1)) = 0.25
        _DayAmbientLum ("Sky Horizon Brightness At Noon", Range(0.05, 2)) = 0.85
        _SunGlint ("Sun Glint", Range(0, 20)) = 6
        _GlintPower ("Glint Sharpness", Range(16, 2048)) = 600
        _EdgeColor ("Edge Line", Color) = (0.85, 0.90, 0.88, 0.35)
        _EdgeWidth ("Edge Width (m)", Range(0, 0.6)) = 0.18
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend One Zero // refraction already contains what is behind
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            half4 _CampusSkyZenith, _CampusSkyHorizon; // globals
            float _CampusPlanarOn;                     // PlanarReflection
            TEXTURE2D(_CampusPlanarReflection); SAMPLER(sampler_CampusPlanarReflection);
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _EdgeColor;
                float4 _FlowDir;
                float _DepthMaxDistance, _Clarity, _WaveScale, _WaveSpeed, _WaveStrength, _Refraction;
                float _PlanarDistort, _PlanarBoost;
                float _ReflectionStrength, _DayAmbientLum, _SunGlint, _GlintPower, _EdgeWidth;
            CBUFFER_END

            struct A { float4 pos : POSITION; };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 ws : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            V vert (A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.screen = ComputeScreenPos(o.pos);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float Hash2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            // Water height at a world xz (metres), animated.
            float Height(float2 p, float t)
            {
                float2 flow = normalize(_FlowDir.xz + 1e-4);
                float2 q = p * _WaveScale;
                float h = 0.0;
                h += sin(dot(q, float2(0.83, 0.55)) * 3.1 + t * 1.30) * 0.28;
                h += sin(dot(q, float2(-0.47, 0.88)) * 4.7 + t * 1.75) * 0.18;
                h += sin(dot(q, float2(0.21, -0.98)) * 7.3 + t * 2.40) * 0.10;
                h += (Noise(q * 6.0 + flow * t * 0.9) - 0.5) * 0.55;
                h += (Noise(q * 13.0 - flow.yx * t * 1.3) - 0.5) * 0.25;
                return h;
            }

            half4 frag (V i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float e = 0.05;
                float h0 = Height(i.ws.xz, t);
                float hx = Height(i.ws.xz + float2(e, 0), t);
                float hz = Height(i.ws.xz + float2(0, e), t);
                float3 n = normalize(float3(-(hx - h0) / e * 0.1 * _WaveStrength, 1.0, -(hz - h0) / e * 0.1 * _WaveStrength));

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.ws));
                float2 uv = i.screen.xy / i.screen.w;

                // Thickness of water in front of the scene behind it.
                float waterEye = i.screen.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float2 ruv = uv + n.xz * _Refraction;
                float sceneEyeR = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (sceneEyeR < waterEye) { ruv = uv; sceneEyeR = sceneEye; } // do not refract things in front of the water
                float thick = max(0.0, sceneEyeR - waterEye) * saturate(dot(viewDir, float3(0, 1, 0)) + 0.15);
                float deep = saturate(thick / _DepthMaxDistance);

                half3 behind = SampleSceneColor(ruv);
                half3 body = lerp(behind * _ShallowColor.rgb * 1.6, _DeepColor.rgb, saturate(deep * (1.0 - _Clarity * 0.6) + (1.0 - _Clarity) * 0.35));

                // Sky reflection from the same gradient the skybox uses (globals set by DayLighting / ScenePalette),
                // so it follows the day cycle; reflection probes are not needed.
                float3 r = reflect(-viewDir, n);
                r.y = abs(r.y);
                half3 refl = lerp(_CampusSkyHorizon.rgb, _CampusSkyZenith.rgb, pow(saturate(r.y), 0.55));
                half amb = dot(_CampusSkyHorizon.rgb, half3(0.299, 0.587, 0.114));
                float ndv = saturate(dot(n, viewDir));
                float fres = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
                float reflAmount = saturate(fres * _ReflectionStrength + 0.08);
                if (_CampusPlanarOn > 0.5)
                {
                    // Mirror image of the banks (alpha 0 where only sky was rendered: keep the sky gradient there).
                    half4 mirror = SAMPLE_TEXTURE2D(_CampusPlanarReflection, sampler_CampusPlanarReflection, uv + n.xz * _PlanarDistort);
                    refl = lerp(refl, mirror.rgb, saturate(mirror.a));
                    reflAmount = saturate(reflAmount + _PlanarBoost * saturate(mirror.a));
                }
                half3 col = lerp(body, refl, reflAmount);

                // Sun glints.
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 hv = normalize(sun.direction + viewDir);
                float spec = pow(saturate(dot(n, hv)), _GlintPower) * _SunGlint;
                col += sun.color * spec * sun.shadowAttenuation;

                // Soft line where the water touches the bank.
                float edge = 1.0 - saturate(max(0.0, sceneEye - waterEye) / max(_EdgeWidth, 1e-3));
                col = lerp(col, _EdgeColor.rgb * (0.4 + 0.6 * saturate(amb / _DayAmbientLum)), edge * _EdgeColor.a);

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
