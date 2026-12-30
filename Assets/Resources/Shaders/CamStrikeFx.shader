// Glow for muzzle flashes and tracers. Writes no alpha, so it stays additive over the camera picture.
Shader "CamStrike/Fx"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            v2f vert (appdata i) { v2f o; o.pos = UnityObjectToClipPos(i.vertex); o.color = i.color; return o; }
            fixed4 frag (v2f i) : SV_Target { return fixed4(i.color.rgb * i.color.a * _Tint.rgb * _Tint.a, 0); }
            ENDCG
        }
    }
}
