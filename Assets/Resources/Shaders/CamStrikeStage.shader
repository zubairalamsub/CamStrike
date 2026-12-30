// PC only: a pretend living room with a practice dummy in it, drawn by ray marching. The trailer recorder uses it as the camera picture.
Shader "Hidden/CamStrike/Stage"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma only_renderers d3d11
            #pragma target 5.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _CamPos, _CamRight, _CamUp, _CamFwd; // _CamFwd.w = focal length in picture heights
            float4 _Dummy;  // x, z, walk phase, how fast it walks (0..1)
            float _Seed;

            float box(float3 p, float3 b, float r) { float3 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, max(q.y, q.z)), 0) - r; }
            float cap(float3 p, float3 a, float3 b, float r1, float r2)
            {
                float3 pa = p - a, ba = b - a; float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h) - lerp(r1, r2, h);
            }
            float cyl(float3 p, float h, float r) { float2 d = abs(float2(length(p.xz), p.y)) - float2(r, h); return min(max(d.x, d.y), 0) + length(max(d, 0)); }
            float smin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1 - h); }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            #define TAKE(d, m) { float dd = d; if (dd < r.x) r = float2(dd, m); }

            // The dummy stands on the floor and faces the camera (-z), holding a phone in both hands.
            float2 dummy(float3 p)
            {
                float2 r = float2(99, 0);
                float ph = _Dummy.z, go = _Dummy.w;
                float bob = abs(sin(ph)) * 0.025 * go;
                p.y -= bob;
                float lean = 0.05 * go * sin(ph * 0.5);
                p.x -= p.y * lean;
                [unroll] for (int s = -1; s <= 1; s += 2)
                {
                    float st = sin(ph + (s > 0 ? 0 : 3.14159)), lift = max(0, cos(ph + (s > 0 ? 0 : 3.14159))) * 0.09 * go;
                    float3 hip = float3(0.095 * s, 0.93, 0), foot = float3(0.13 * s + st * 0.13 * go, 0.09 + lift - bob, 0.02 * s);
                    float3 knee = (hip + foot) * 0.5 + float3(0.02 * s, 0.02, -0.07 - lift * 0.8);
                    float leg = smin(cap(p, hip, knee, 0.098, 0.07), cap(p, knee, foot, 0.07, 0.05), 0.03);
                    TAKE(leg, 11)
                    TAKE(cap(p, foot + float3(0, -0.04, 0.04), foot + float3(0.02 * s, -0.05, -0.14), 0.05, 0.043), 12)
                    float3 sh = float3(0.205 * s, 1.44, 0.01), el = float3(0.27 * s, 1.19, -0.13), ha = float3(0.085 * s, 1.30, -0.36);
                    float arm = smin(cap(p, sh, el, 0.066, 0.052), cap(p, el, lerp(el, ha, 0.85), 0.052, 0.04), 0.03);
                    TAKE(arm, 10)
                    TAKE(length(p - ha) - 0.043, 13)
                }
                float torso = smin(cap(p, float3(0, 1.02, 0), float3(0, 1.30, 0), 0.135, 0.16), cap(p, float3(-0.14, 1.41, 0), float3(0.14, 1.41, 0), 0.095, 0.095), 0.12);
                torso = max(torso, abs(p.z) - 0.135);
                torso = smin(torso, cap(p, float3(0, 1.5, 0.045), float3(0, 1.54, 0.03), 0.085, 0.07), 0.05); // hood
                TAKE(torso - 0.004, 10)
                TAKE(cap(p, float3(0, 0.95, 0), float3(0, 0.99, 0), 0.135, 0.13), 11)
                float head = smin(length((p - float3(0, 1.69, 0)) / float3(0.088, 0.115, 0.1)) * 0.09 - 0.09, cap(p, float3(0, 1.5, 0), float3(0, 1.62, -0.01), 0.05, 0.05), 0.04);
                TAKE(head, 13)
                float capHat = max(length((p - float3(0, 1.715, 0.004)) / float3(0.1, 0.105, 0.112)) * 0.1 - 0.1, 1.735 - p.y);
                capHat = min(capHat, box(p - float3(0, 1.738, -0.125), float3(0.07, 0.007, 0.06), 0.007));
                TAKE(capHat, 14)
                TAKE(box(p - float3(0, 1.32, -0.385), float3(0.078, 0.038, 0.005), 0.005), 15)
                return r;
            }

            float2 map(float3 p)
            {
                float2 r = float2(p.y, 1);                              // floor
                TAKE(2.6 - p.y, 2)                                      // ceiling
                float back = 5.4 - p.z;
                float3 w = p - float3(1.75, 1.55, 5.4);                 // window in the back wall
                back = max(back, -box(w, float3(0.8, 0.72, 0.3), 0.01));
                TAKE(back, 3)
                TAKE(p.x + 3.4, 4)
                TAKE(3.4 - p.x, 4)
                TAKE(p.z + 1.6, 4)
                if (p.z > 5.0)
                {
                    float fr = max(box(w, float3(0.86, 0.78, 0.05), 0.01), -box(w, float3(0.76, 0.68, 0.2), 0.0));
                    fr = min(fr, min(box(w, float3(0.02, 0.7, 0.03), 0.0), box(w - float3(0, 0.15, 0), float3(0.76, 0.02, 0.03), 0.0)));
                    TAKE(fr, 5)
                    TAKE(box(p - float3(-1.6, 1.72, 5.38), float3(0.52, 0.36, 0.02), 0.005), 6)     // pictures
                    TAKE(box(p - float3(-0.55, 1.72, 5.38), float3(0.26, 0.36, 0.02), 0.005), 7)
                }
                TAKE(max(box(p - float3(0, 0.045, 5.38), float3(3.4, 0.05, 0.02), 0.004), 0), 5)     // skirting board
                // sofa on the left
                float3 q = p - float3(-1.55, 0, 4.78);
                if (box(q - float3(0, 0.4, 0), float3(1.2, 0.5, 0.6), 0.1) < r.x)
                {
                    float so = box(q - float3(0, 0.26, 0), float3(1.08, 0.16, 0.44), 0.05);
                    so = min(so, box(q - float3(0, 0.55, 0.34), float3(1.08, 0.33, 0.13), 0.09));
                    so = min(so, box(float3(abs(q.x) - 1.02, q.y - 0.38, q.z), float3(0.13, 0.27, 0.45), 0.08));
                    so = min(so, box(float3(abs(q.x) - 0.45, q.y - 0.47, q.z + 0.07), float3(0.435, 0.09, 0.36), 0.06));
                    TAKE(so, 8)
                    float3 c = q - float3(-0.62, 0.68, 0.1); c.yz = mul(float2x2(0.94, -0.34, 0.34, 0.94), c.yz); c.xy = mul(float2x2(0.97, 0.24, -0.24, 0.97), c.xy);
                    TAKE(box(c, float3(0.2, 0.2, 0.07), 0.065), 9)
                }
                // shelf on the right wall
                q = p - float3(3.1, 0, 3.3);
                if (box(q - float3(0, 1, 0), float3(0.35, 1.05, 0.8), 0) < r.x)
                {
                    float sh = box(q - float3(0.05, 1.0, 0), float3(0.22, 1.0, 0.7), 0.01);
                    float yy = q.y - 0.05 - clamp(round((q.y - 0.25) / 0.4), 0, 4) * 0.4 - 0.2;
                    sh = max(sh, -box(float3(q.x + 0.1, yy, q.z), float3(0.3, 0.18, 0.66), 0.0));
                    TAKE(sh, 16)
                    float cell = clamp(round(q.z / 0.055), -11, 9); float row = clamp(round((q.y - 0.25) / 0.4), 0, 4);
                    float hh = 0.11 + 0.055 * hash(float2(cell, row));
                    TAKE(box(float3(q.x - 0.06, yy + 0.18 - hh, q.z - cell * 0.055), float3(0.1, hh, 0.021), 0.003) * 0.8, 17)
                }
                // floor lamp and plant
                q = p - float3(-3.0, 0, 4.9);
                TAKE(min(cyl(q - float3(0, 0.02, 0), 0.02, 0.15), cyl(q - float3(0, 0.75, 0), 0.75, 0.014)), 14)
                TAKE(max(cyl(q - float3(0, 1.62, 0), 0.17, 0.2 - (q.y - 1.62) * 0.25) * 0.9, 0), 18)
                q = p - float3(0.55, 0, 4.95);
                TAKE(cyl(q - float3(0, 0.17, 0), 0.17, 0.13 + q.y * 0.12) * 0.9, 19)
                if (length(q - float3(0, 0.75, 0)) - 0.62 < r.x)
                {
                    float an = atan2(q.z, q.x), k = floor(an / 0.6283 + 0.5), a2 = an - k * 0.6283, rr = length(q.xz);
                    float up = 0.35 + 0.55 * hash(float2(k, 3)), xx = rr * cos(a2), zz = rr * sin(a2);
                    float arc = 0.32 + up * sin(saturate(xx / 0.45) * 2.2);
                    float leaf = length(float2(q.y - arc, 0)) * 0.55 - 0.012;
                    leaf = max(leaf, abs(zz) - 0.055 * sin(saturate(xx / 0.45) * 3.14));
                    leaf = max(leaf, xx - 0.45);
                    TAKE(leaf * 0.6, 20)
                }
                // rug
                TAKE(box(p - float3(0, 0.006, 2.9), float3(1.7, 0.012, 1.1), 0.01), 21)
                // dummy
                float3 d = p - float3(_Dummy.x, 0, _Dummy.y);
                float b = box(d - float3(0, 0.92, -0.1), float3(0.5, 0.95, 0.45), 0.1);
                if (b < r.x) { float2 u = dummy(d); if (u.x < r.x) r = u; }
                return r;
            }

            float3 normal(float3 p)
            {
                float3 n = 0;
                [loop] for (int i = 0; i < 4; i++)
                {
                    float3 e = 0.5773 * (2.0 * float3((((i + 3) >> 1) & 1), ((i >> 1) & 1), (i & 1)) - 1.0);
                    n += e * map(p + 0.0008 * e).x;
                }
                return normalize(n);
            }

            static float jitter;

            float shadow(float3 o, float3 d, float far, float k)
            {
                float t = 0.02 + 0.015 * jitter, s = 1, before = 1e9;
                [loop] for (int i = 0; i < 56; i++)
                {
                    float h = map(o + d * t).x;
                    float y = h * h / (2 * before), e = sqrt(max(0, h * h - y * y)); // closest point between two steps: no stripes
                    s = min(s, k * e / max(1e-3, t - y));
                    before = h;
                    t += clamp(h * (0.7 + 0.2 * jitter), 0.012, 0.25);
                    if (s < 0.01 || t > far) break;
                }
                s = saturate(s); return s * s * (3 - 2 * s);
            }

            float3 albedo(float m, float3 p, out float gloss)
            {
                gloss = 0.05;
                if (m < 1.5) // boards
                {
                    float2 b = float2(p.x / 0.16, p.z / 1.4); float id = floor(b.x); b.y += hash(float2(id, 1)); float n = hash(float2(id, floor(b.y)));
                    float g = noise(float2(p.x * 60, p.z * 3 + n * 20)) * 0.5 + noise(float2(p.x * 160, p.z * 8)) * 0.3;
                    float3 c = lerp(float3(0.36, 0.22, 0.125), float3(0.52, 0.34, 0.20), n * 0.6 + g * 0.45);
                    c *= smoothstep(0.0, 0.03, min(frac(b.x), 1 - frac(b.x))) * 0.5 + 0.5;
                    gloss = 0.35; return c;
                }
                if (m < 2.5) return 0.82;
                if (m < 3.5) return float3(0.58, 0.62, 0.60);
                if (m < 4.5) return float3(0.76, 0.73, 0.67);
                if (m < 5.5) return 0.85;
                if (m < 6.5) { float2 u = (p.xy - float2(-1.6, 1.72)); float h = 0.05 * sin(u.x * 9) + 0.04 * sin(u.x * 21 + 1);
                    if (max(abs(u.x) - 0.48, abs(u.y) - 0.32) > 0) return 0.06;
                    return u.y > h + 0.05 ? lerp(float3(0.93, 0.72, 0.48), float3(0.42, 0.58, 0.72), saturate(u.y * 3)) : u.y > h - 0.12 ? float3(0.24, 0.36, 0.40) : float3(0.12, 0.20, 0.22); }
                if (m < 7.5) { float2 u = p.xy - float2(-0.55, 1.72); if (max(abs(u.x) - 0.22, abs(u.y) - 0.32) > 0) return 0.06;
                    return length(u - float2(0.03, 0.08)) < 0.11 ? float3(0.85, 0.36, 0.22) : float3(0.88, 0.84, 0.76); }
                if (m < 8.5) return float3(0.20, 0.27, 0.36) * (0.92 + 0.16 * noise(p.xy * 90));
                if (m < 9.5) return float3(0.85, 0.55, 0.16);
                if (m < 10.5) return float3(0.62, 0.13, 0.10) * (0.94 + 0.1 * noise(p.xy * 110));
                if (m < 11.5) return float3(0.10, 0.12, 0.17) * (0.9 + 0.2 * noise(p.xy * 120));
                if (m < 12.5) return 0.85;
                if (m < 13.5) { gloss = 0.25; return float3(0.72, 0.66, 0.58); }
                if (m < 14.5) return 0.05;
                if (m < 15.5) { gloss = 0.7; return 0.03; }
                if (m < 16.5) return float3(0.80, 0.78, 0.74);
                if (m < 17.5) { float n = hash(float2(round((p.z - 3.3) / 0.055), round((p.y - 0.25) / 0.4)));
                    return n < 0.25 ? float3(0.55, 0.20, 0.15) : n < 0.5 ? float3(0.16, 0.30, 0.38) : n < 0.7 ? float3(0.75, 0.68, 0.52) : n < 0.85 ? float3(0.22, 0.34, 0.24) : float3(0.12, 0.12, 0.14); }
                if (m < 18.5) return float3(1.0, 0.86, 0.62);
                if (m < 19.5) return float3(0.75, 0.72, 0.68);
                if (m < 20.5) return float3(0.12, 0.30, 0.13);
                { float2 u = abs(p.xz - float2(0, 2.9)); float e = max(u.x - 1.55, u.y - 0.95); float3 c = float3(0.70, 0.66, 0.58);
                  if (e > 0.02 && e < 0.06) c = float3(0.25, 0.30, 0.36); return c * (0.88 + 0.2 * noise(p.xz * 140)); }
            }

            float3 trace(float2 uv)
            {
                jitter = hash(uv * 517.3 + _Seed);
                float2 s = (uv - 0.5) * float2(16.0 / 9.0, 1);
                float3 o = _CamPos.xyz, d = normalize(_CamRight.xyz * s.x + _CamUp.xyz * s.y + _CamFwd.xyz * _CamFwd.w);
                float t = 0.05; float2 h = 0;
                [loop] for (int i = 0; i < 110; i++)
                {
                    h = map(o + d * t);
                    if (h.x < 0.0008 * t || t > 9) break;
                    t += h.x * 0.92;
                }
                float3 p = o + d * t;
                if (p.z > 5.47) // garden light outside the window
                    return lerp(float3(0.75, 0.86, 0.72), float3(1.25, 1.4, 1.6), saturate((p.y - 1.0 + 0.25 * noise(p.xy * 5)) * 1.6)) * 1.15;
                float gloss; float3 n = normal(p), c = albedo(h.y, p, gloss);
                // daylight through the window, a soft fill from the camera side, a warm lamp
                float3 win = float3(1.75, 1.6, 5.25) - p; float wd = length(win); win /= wd;
                float3 fillP = float3(-1.0, 2.0, 0.1) - p; float fd = length(fillP); fillP /= fd;
                float3 lamp = float3(-3.0, 1.9, 4.75) - p; float ld = length(lamp); lamp /= ld;
                float ao = 0, sc = 1;
                [loop] for (int j = 1; j <= 5; j++) { float q = 0.035 * j * j; ao += (q - map(p + n * q).x) * sc; sc *= 0.62; }
                ao = saturate(1 - ao * 1.5);
                float3 q0 = p + n * 0.01;
                float3 L = float3(0.40, 0.44, 0.50) * ao * (0.75 + 0.25 * n.y);
                L += float3(1.5, 1.75, 2.1) * 2.0 * saturate(dot(n, win) * 0.8 + 0.2) * saturate(win.z * 1.3) / (1 + wd * wd * 0.55) * shadow(q0, win, wd - 0.15, 9);
                L += float3(1.55, 1.42, 1.22) * 3.6 * saturate(dot(n, fillP)) / (1 + fd * fd * 0.6) * shadow(q0, fillP, fd - 0.1, 14);
                L += float3(1.6, 1.0, 0.5) * 0.45 * saturate(dot(n, lamp) * 0.7 + 0.3) / (0.4 + ld * ld) * ao;
                float3 col = c * L;
                float3 rd = reflect(d, n);
                float fres = pow(1 - saturate(dot(-d, n)), 4);
                col += gloss * (0.08 + fres) * float3(1.1, 1.2, 1.35) * smoothstep(0.55, 0.95, dot(rd, win)) * ao * 1.6;
                if (h.y > 17.5 && h.y < 18.5) col = float3(1.5, 1.12, 0.68);
                return col;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 px = 1.0 / float2(1280, 720);
                float3 c = 0;
                float2 at = float2(-0.375, 0.125);
                [loop] for (int k = 0; k < 4; k++) { c += trace(i.uv + px * at) * 0.25; at = float2(at.y, -at.x); } // a loop, or it takes minutes to compile
                c *= 1.12;
                c = saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14)); // film curve
                float2 v = i.uv - 0.5; c *= 1 - dot(v, v) * 0.45;
                #ifdef UNITY_COLORSPACE_GAMMA
                c = pow(c, 1 / 2.2);
                #endif
                c += (hash(i.uv * 913 + _Seed) - 0.5) * 0.022; // phone camera noise
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
