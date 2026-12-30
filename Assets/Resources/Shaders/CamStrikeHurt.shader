// The camera picture when you are hit: colours pulled apart (_Split) and drained to a cold grey (_Drain).
// Only used while one of them is active; otherwise the picture is drawn with the plain UI shader.
Shader "CamStrike/Hurt"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Split ("Split", Float) = 0
        _Drain ("Drain", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Split;
            fixed _Drain;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata i) { v2f o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 s = float2(_Split, _Split * 0.35);
                fixed3 c = fixed3(tex2D(_MainTex, i.uv + s).r, tex2D(_MainTex, i.uv).g, tex2D(_MainTex, i.uv - s).b);
                fixed grey = dot(c, fixed3(0.30, 0.59, 0.11));
                c = lerp(c, grey * fixed3(0.92, 0.97, 1.02) * 0.88, _Drain);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
