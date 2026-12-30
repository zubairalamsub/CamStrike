// Studio-lit weapon shader. All colour comes from vertex colours, so one material draws every gun.
// color.rgb = paint, color.a = metalness, uv.x = glow (lights, sights).
Shader "CamStrike/Gun"
{
    Properties { _Flash ("Muzzle flash light", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Flash;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float glow : TEXCOORD2; fixed4 color : COLOR; };

            v2f vert (appdata i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.n = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(i.normal));
                o.v = -UnityObjectToViewPos(i.vertex);
                o.color = i.color;
                o.glow = i.uv.x;
                return o;
            }

            // A simple photo studio: dark floor, bright ceiling, one long softbox on each side.
            float3 studio (float3 r, float rough)
            {
                float s = lerp(0.10, 0.55, rough);
                float up = smoothstep(-0.7, 1.0, r.y);
                float3 c = lerp(float3(0.05, 0.05, 0.055), float3(0.50, 0.53, 0.58), up);
                float boxL = smoothstep(0.55 - s, 0.55 + s, r.y) * smoothstep(0.35 + s, 0.35 - s, abs(r.x + 0.35));
                float boxR = smoothstep(0.62 - s, 0.62 + s, r.x) * smoothstep(0.45 + s, 0.45 - s, abs(r.y - 0.10));
                return c + boxL * float3(1.25, 1.18, 1.05) + boxR * float3(0.45, 0.55, 0.70);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 v = normalize(i.v);
                float metal = i.color.a;
                float rough = lerp(0.85, 0.22, metal);
                float3 paint = i.color.rgb;

                float key = saturate(dot(n, normalize(float3(-0.45, 0.80, 0.45))) * 0.75 + 0.25);
                float fill = saturate(dot(n, normalize(float3(0.80, 0.05, 0.45))));
                float3 light = key * float3(1.05, 1.0, 0.92) + fill * float3(0.22, 0.27, 0.34) + 0.12;

                float fres = pow(1.0 - saturate(dot(n, v)), 4.0);
                float3 env = studio(reflect(-v, n), rough);
                float3 f0 = lerp(float3(0.045, 0.045, 0.045), saturate(paint * 1.6 + 0.10), metal);
                float3 spec = env * lerp(f0, float3(1, 1, 1) * lerp(0.35, 0.8, metal), fres);

                float3 col = paint * light * lerp(1.0, 0.55, metal) + spec * lerp(0.9, 0.75, metal);
                col += _Flash * float3(1.0, 0.55, 0.20) * saturate(-n.z * 0.6 + 0.45) * 0.45;
                col = lerp(col, paint * 1.25, i.glow);
                return fixed4(saturate(col), 1);
            }
            ENDCG
        }
    }
}
