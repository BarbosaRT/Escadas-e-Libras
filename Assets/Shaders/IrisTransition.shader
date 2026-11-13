Shader "UI/IrisTransition"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Center ("Center (viewport)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius", Float) = 0
        _Aspect ("Aspect (w/h)", Float) = 1
        _Soft ("Edge softness", Float) = 0.01
        _Fill ("Fill (1 = verde dentro do raio, 0 = buraco)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 vp : TEXCOORD0; };

            fixed4 _Color;
            float4 _Center;
            float _Radius, _Aspect, _Soft, _Fill;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.vp = (o.pos.xy / o.pos.w) * 0.5 + 0.5;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = (i.vp - _Center.xy) * float2(_Aspect, 1.0);
                float d = length(p);
                float fora = smoothstep(_Radius - _Soft, _Radius, d); // 0 dentro, 1 fora
                fixed4 c = i.color;
                c.a *= lerp(fora, 1.0 - fora, _Fill);
                return c;
            }
            ENDCG
        }
    }
}