// Rumput 3D bergoyang (shader HLSL URP buatan sendiri, GPU instancing).
// - Angin: fase dari posisi dunia tiap rumpun + gelombang hembusan (gust) yang berjalan melintasi lantai,
//   simpangan bertambah ke ujung helai (tinggi^2), jadi tiap rumpun bergerak berbeda, tidak serempak.
// - Pemain menyibak rumput di sekitarnya (_GrassPusher diisi GrassField.cs).
// - Warna gradasi pangkal gelap -> ujung terang, variasi warna per rumpun, translusensi cahaya matahari.
Shader "BikiniBottom/GrassWind"
{
    Properties
    {
        _RootColor ("Warna Pangkal", Color) = (0.02, 0.18, 0.03, 1)
        _TipColor ("Warna Ujung", Color) = (0.32, 0.78, 0.14, 1)
        _ColorVariation ("Variasi Warna per Rumpun", Range(0, 1)) = 0.35
        _WindDir ("Arah Angin (xz)", Vector) = (1, 0, 0.35, 0)
        _WindStrength ("Kekuatan Angin", Range(0, 1.5)) = 0.45
        _WindSpeed ("Kecepatan Angin", Range(0, 6)) = 1.8
        _WindScale ("Skala Gelombang (per meter)", Range(0.01, 2)) = 0.45
        _GustStrength ("Kekuatan Hembusan", Range(0, 1.5)) = 0.5
        _GustSpeed ("Kecepatan Hembusan (m/s)", Range(0, 10)) = 3
        _PushRadius ("Radius Sibakan Pemain", Range(0, 3)) = 0.9
        _PushStrength ("Kekuatan Sibakan", Range(0, 2)) = 0.8
        _Translucency ("Translusensi", Range(0, 1)) = 0.45
        _MeshHeight ("Tinggi Mesh (object space)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _RootColor, _TipColor, _WindDir;
            float _ColorVariation, _WindStrength, _WindSpeed, _WindScale, _GustStrength, _GustSpeed;
            float _PushRadius, _PushStrength, _Translucency, _MeshHeight;
        CBUFFER_END
        float4 _GrassPusher;   // xyz = posisi kaki pemain, w = 1 jika aktif

        float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

        // posisi dunia setelah angin; h = tinggi relatif 0..1, root = pangkal rumpun (world)
        float3 Wind(float3 posOS, out float h, out float3 root)
        {
            float3 posWS = TransformObjectToWorld(posOS);
            root = TransformObjectToWorld(float3(0, 0, 0));
            float scaleY = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
            h = saturate(posOS.y / _MeshHeight);
            float bend = h * h * scaleY;
            float2 dir = normalize(_WindDir.xz + 1e-4);
            float t = _Time.y;
            float phase = dot(root.xz, dir) * _WindScale + Hash21(root.xz) * 6.2831;
            float sway = sin(t * _WindSpeed + phase) * 0.6 + sin(t * _WindSpeed * 2.37 + phase * 1.7 + posOS.x * 3.0) * 0.25;
            float gust = sin(dot(root.xz, dir) * 0.35 - t * _GustSpeed * 0.35);
            gust = smoothstep(0.2, 1.0, gust) * _GustStrength;
            float2 off = dir * (sway * _WindStrength + gust) ;
            off += float2(-dir.y, dir.x) * sin(t * _WindSpeed * 1.31 + phase * 0.7) * _WindStrength * 0.35;
            // sibakan pemain
            float2 toBlade = root.xz - _GrassPusher.xz;
            float dist = length(toBlade);
            float push = _GrassPusher.w * saturate(1.0 - dist / max(_PushRadius, 1e-3)) * _PushStrength;
            off += (toBlade / max(dist, 1e-3)) * push * 1.5;
            posWS.xz += off * bend;
            posWS.y -= length(off) * bend * 0.35;   // helai merunduk, panjang terjaga
            return posWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 hv : TEXCOORD2;      // x = tinggi, y = variasi rumpun
                float fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                float h; float3 root;
                float3 ws = Wind(i.positionOS.xyz, h, root);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.hv = float2(h, Hash21(root.xz * 0.37 + 11.0));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float h = i.hv.x, var = i.hv.y;
                float3 tip = _TipColor.rgb * lerp(1.0 - _ColorVariation * 0.5, 1.0 + _ColorVariation * 0.3, var);
                tip = lerp(tip, tip * float3(1.15, 1.05, 0.6), saturate(var - 0.7) * 2.0 * _ColorVariation);   // beberapa rumpun kekuningan
                float3 albedo = lerp(_RootColor.rgb, tip, smoothstep(0.0, 0.85, h));
                float ao = lerp(0.35, 1.0, smoothstep(0.0, 0.6, h));   // pangkal rumpun lebih gelap

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light ml = GetMainLight(shadowCoord);
                float atten = ml.shadowAttenuation * ml.distanceAttenuation;
                float ndl = dot(n, ml.direction);
                float diff = saturate(ndl * 0.5 + 0.5);               // wrap lighting untuk helai tipis
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float trans = pow(saturate(dot(v, -ml.direction)), 4.0) * _Translucency * h;
                float3 col = albedo * (SampleSH(n) * ao + ml.color * atten * (diff * ao + trans));

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0; li < count; li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS);
                    col += albedo * l.color * l.distanceAttenuation * saturate(dot(n, l.direction) * 0.5 + 0.5) * ao;
                }
                #endif
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); float h; float3 r; o.positionCS = TransformWorldToHClip(Wind(i.positionOS.xyz, h, r)); return o; }
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float h; float3 r;
                o.positionCS = TransformWorldToHClip(Wind(i.positionOS.xyz, h, r));
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                return half4(NormalizeNormalPerPixel(n), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
