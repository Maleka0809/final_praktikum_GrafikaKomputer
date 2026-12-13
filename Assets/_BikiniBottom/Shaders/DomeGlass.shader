// Kaca kubah Treedome (shader HLSL URP buatan sendiri) - kaca mulus seperti cermin bening.
// - Normal dihitung dari arah terhadap pusat kubah: bola sempurna, pantulan tidak patah-patah walau mesh low-poly
// - Pantulan lingkungan dari Reflection Probe (GlossyEnvironmentReflection) dengan Fresnel (Schlick)
// - Kilau lembut yang bergerak pelan (pantulan cahaya air) + dua lobus specular (tajam + lebar)
// - Tekstur noda tipis (T_KacaKubah_Noda) diproyeksikan dalam meter, sengaja sangat halus
Shader "BikiniBottom/DomeGlass"
{
    Properties
    {
        _TintColor ("Warna Kaca (alpha = transparansi)", Color) = (0.55, 0.85, 0.97, 0.06)
        _ReflectColor ("Warna Pantulan", Color) = (0.85, 0.95, 1, 1)
        _ReflectStrength ("Kekuatan Pantulan (cermin)", Range(0, 2)) = 0.9
        _F0 ("Pantulan Tegak Lurus (F0)", Range(0, 0.5)) = 0.06
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 4
        _Smoothness ("Smoothness", Range(0, 1)) = 0.97
        _SheenColor ("Warna Kilau Bergerak", Color) = (0.8, 0.95, 1, 1)
        _SheenStrength ("Kekuatan Kilau Bergerak", Range(0, 1)) = 0.18
        _SheenSpeed ("Kecepatan Kilau", Float) = 0.05
        _SmudgeTex ("Tekstur Noda Kaca", 2D) = "black" {}
        _SmudgeScale ("Skala Noda (ulangan per meter)", Float) = 0.15
        _SmudgeStrength ("Kekuatan Noda", Range(0, 1)) = 0.08
        _CenterOS ("Pusat Kubah (object space, diisi builder)", Vector) = (0, 0, 0, 0)
        _Radius ("Jari-jari Kubah (m, diisi builder)", Float) = 12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha      // premultiplied: pantulan menambah cahaya, tidak menggelapkan
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SmudgeTex); SAMPLER(sampler_SmudgeTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor, _ReflectColor, _SheenColor, _SmudgeTex_ST, _CenterOS;
                float _Radius, _ReflectStrength, _F0, _FresnelPower, _Smoothness, _SheenStrength, _SheenSpeed;
                float _SmudgeScale, _SmudgeStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 rel : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.rel = p.positionWS - TransformObjectToWorld(_CenterOS.xyz);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 d = normalize(i.rel);                     // normal bola sempurna (mulus)
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 n = dot(d, v) >= 0 ? d : -d;              // dilihat dari dalam: normal ke dalam

                float ndv = saturate(dot(n, v));
                float fres = _F0 + (1.0 - _F0) * pow(1.0 - ndv, _FresnelPower);

                // pantulan lingkungan (Reflection Probe / skybox)
                float3 r = reflect(-v, n);
                half perceptualRough = 1.0 - _Smoothness;
                half3 env = GlossyEnvironmentReflection(r, i.positionWS, perceptualRough, 1.0h);
                float3 refl = env * _ReflectColor.rgb * _ReflectStrength;

                // cahaya utama: specular tajam + lobus lebar (kilau kaca)
                Light light = GetMainLight();
                float3 h = normalize(light.direction + v);
                float nh = saturate(dot(n, h));
                float spec = pow(nh, exp2(10.0 * _Smoothness + 1.0)) * 3.0 + pow(nh, 24.0) * 0.12;

                // kilau lembut bergerak: pita cahaya air yang menyapu kubah perlahan
                float lon = atan2(d.z, d.x);
                float wave = sin(lon * 3.0 + d.y * 4.0 + _Time.y * _SheenSpeed * 6.2832) * 0.5 + 0.5;
                float wave2 = sin(lon * 5.0 - d.y * 7.0 - _Time.y * _SheenSpeed * 4.0) * 0.5 + 0.5;
                float sheen = smoothstep(0.82, 1.0, wave) * 0.7 + smoothstep(0.9, 1.0, wave2) * 0.3;
                sheen *= _SheenStrength * (0.35 + 0.65 * fres);

                // noda sangat tipis
                float3 wn = abs(d);
                float2 uvSide = float2(atan2(d.z, d.x) * _Radius, i.rel.y) * _SmudgeScale;
                float2 uvTop = i.rel.xz * _SmudgeScale;
                half smudge = lerp(SAMPLE_TEXTURE2D(_SmudgeTex, sampler_SmudgeTex, uvSide).r,
                                   SAMPLE_TEXTURE2D(_SmudgeTex, sampler_SmudgeTex, uvTop).r, saturate(wn.y * 1.4 - 0.2));
                float3 ambient = SampleSH(n);

                // premultiplied alpha: warna kaca (tertutup alpha) + pantulan (aditif)
                float alpha = saturate(_TintColor.a + fres * 0.35 + smudge * _SmudgeStrength * 0.25);
                float3 col = _TintColor.rgb * (ambient + light.color * 0.2) * alpha;
                col += refl * fres;
                col += spec * light.color;
                col += sheen * _SheenColor.rgb * (ambient + light.color * 0.3);
                col += smudge * _SmudgeStrength * (ambient * 0.5 + light.color * 0.1);
                alpha = saturate(alpha + spec * 0.3);
                col = MixFogColor(col, unity_FogColor.rgb * alpha, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
