// 只用于帅帐看板。消除原画飘带空隙的纯白背景，不改动共用的角色纹理。
Shader "Yanyi/HubRibbon"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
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
                if (i.uv.y > .44)
                    texel.a *= 1 - smoothstep(.88, .975, min(texel.r, min(texel.g, texel.b)));
                return texel * i.color;
            }
            ENDCG
        }
    }
}
