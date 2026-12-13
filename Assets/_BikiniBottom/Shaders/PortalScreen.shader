// Layar portal pintu rumah pohon: menampilkan RenderTexture kamera portal dengan koordinat layar,
// sehingga isi ruangan terlihat "di balik" pintu sesuai sudut pandang pemain.
Shader "BikiniBottom/PortalScreen"
{
    Properties
    {
        _MainTex ("RenderTexture Portal", 2D) = "black" {}
        _Fallback ("Warna saat portal mati", Color) = (0.035, 0.022, 0.012, 1)
        _Active ("Aktif", Float) = 0
        _FlipY ("Balik Y", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Offset -1, -1   // menang dari kulit batang di belakang tepi pintu

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Fallback;
                float _Active, _FlipY;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                uv.y = _FlipY > 0.5 ? 1.0 - uv.y : uv.y;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                return _Active > 0.5 ? half4(c.rgb, 1) : _Fallback;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
