// Gradient sky for the campus: zenith-to-horizon blend like the 「场景设定」 sheet, a soft sun disc,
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
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.dir = i.pos.xyz; return o; }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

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
