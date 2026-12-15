Shader "Libras/ContornoTurno"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Width ("Espessura na largura de referência (1080)", Range(0,8)) = 3
        [PerRendererData] _Recorte ("Limites do sprite", Vector) = (0,0,1,1)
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
                float4 _Recorte;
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
                float2 dentro = step(_Recorte.xy, uv) * step(uv, _Recorte.zw);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a * dentro.x * dentro.y;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float largura = _Width * min(1.0, _ScreenParams.x / 1080.0);
                float2 x = ddx(uv) * largura;
                float2 y = ddy(uv) * largura;
                half cobertura = AlphaAt(uv);
                // A dilatação ocupa só a camada de trás. Não escurece a arte da frente.
                [unroll] for (int i = 0; i < 16; i++)
                {
                    float angulo = i * (TWO_PI / 16.0);
                    float2 delta = x * cos(angulo) + y * sin(angulo);
                    cobertura = max(cobertura, AlphaAt(uv + delta));
                }
                return half4(0, 0, 0, cobertura * input.color.a);
            }
            ENDHLSL
        }
    }
}