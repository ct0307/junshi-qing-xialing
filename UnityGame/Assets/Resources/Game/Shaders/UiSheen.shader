// 斜向金光周期扫光 Shader（标准 Built-in uGUI，双端兼容 D3D11 / OpenGLES / Vulkan）。
Shader "Yanyi/UiSheen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _SheenColor ("Color", Color) = (1, 0.92, 0.68, 0.55)
        _SheenSpeed ("Speed", Float) = 0.55
        _SheenWidth ("Width", Float) = 0.14
        _SheenPeriod ("Period", Float) = 3.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _SheenColor;
            float _SheenSpeed;
            float _SheenWidth;
            float _SheenPeriod;

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            Varying vert (Vertex v)
            {
                Varying o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (Varying i) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, i.uv);
                float period = max(_SheenPeriod, 0.5);
                float phase = frac(_Time.y / period) * period * _SheenSpeed - 0.18;
                float diag = i.uv.x * 0.78 + i.uv.y * 0.45;
                float band = smoothstep(max(_SheenWidth, 0.01), 0.0, abs(diag - phase));
                texel.rgb += _SheenColor.rgb * (band * _SheenColor.a * texel.a);
                return texel * i.color;
            }
            ENDCG
        }
    }
}
