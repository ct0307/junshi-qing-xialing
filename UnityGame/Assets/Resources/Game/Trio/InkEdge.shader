Shader "Yanyi/InkEdge"
{
    Properties { [PerRendererData] _MainTex ("图集", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            Varying vert(Vertex v)
            {
                Varying o;
                o.position=UnityObjectToClipPos(v.position);o.uv=v.uv;o.color=v.color;
                return o;
            }
            fixed4 frag(Varying i) : SV_Target
            {
                // 以格内亮度保留笔锋；边缘渐隐防止图集串色和黑框。
                float2 p=frac(i.uv * float2(2,3));
                float2 m=min(p,1-p);
                float fade=smoothstep(.008,.09,min(m.x,m.y));
                float3 c=max(0,tex2D(_MainTex,i.uv).rgb-.026)*i.color.rgb;
                float light=max(c.r,max(c.g,c.b));
                float a=i.color.a*fade;
                return float4(c*a*1.25, smoothstep(.01,.68,light)*a*.90);
            }
            ENDCG
        }
    }
}
