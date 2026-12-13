Shader "Libras/ContornoTurno"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Width ("Espessura em pixels de tela", Range(0,8)) = 3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };
            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Width;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            half AlphaAt(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half4 body = CommonUnlitFragment(input, input.color);
                // Sample inward from the silhouette, including on tight sprite meshes.
                float2 x = ddx(uv) * _Width;
                float2 y = ddy(uv) * _Width;
                float2 a = (x + y) * 0.707107;
                float2 b = (x - y) * 0.707107;
                half inside = min(AlphaAt(uv+x), AlphaAt(uv-x));
                inside = min(inside, min(AlphaAt(uv+y), AlphaAt(uv-y)));
                inside = min(inside, min(AlphaAt(uv+a), AlphaAt(uv-a)));
                inside = min(inside, min(AlphaAt(uv+b), AlphaAt(uv-b)));
                body.rgb *= smoothstep(0.15h, 0.85h, inside);
                return body;
            }
            ENDHLSL
        }
    }
}