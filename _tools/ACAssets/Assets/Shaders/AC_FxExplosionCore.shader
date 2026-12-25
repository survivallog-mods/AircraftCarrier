Shader "AC/FxExplosionCore"
{
    Properties
    {
        _MainTex ("Flipbook (RGBA)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FireBoost ("Fire HDR Boost", Float) = 2.8
        _FireThresh ("Fire Threshold", Float) = 0.36
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Lighting Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float2 uv : TEXCOORD0; fixed4 color : COLOR; float4 vertex : SV_POSITION; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _FireBoost;
            float _FireThresh;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float hot = max(c.r, c.g * 0.92);
                float fire = saturate((hot - _FireThresh) * 3.2);
                c.rgb *= lerp(1.0, _FireBoost, fire);
                c *= i.color;
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
