Shader "Yanyi/TrioFlash"
{
    Properties { [PerRendererData] _MainTex ("人物", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                return fixed4(lerp(c.rgb,fixed3(1,.94,.80),.63),c.a);
            }
            ENDCG
        }
    }
}
