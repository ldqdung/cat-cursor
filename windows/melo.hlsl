// Direct3D 11 skinned 3D mesh + sticker outline composite shader for My Melody.
struct Bone { float4 r0, r1, r2; };

cbuffer MeshCB : register(b0) {
    float4 view;     // scale, viewH, ox, oy
    float4 view2;    // viewW, uvOffY, meshId (0=body, 1=head, 2=face), modelScale
    float4 xform;    // cosH, sinH, squash, lift
    float4 roll;     // cosX, sinX, cosY, sinY
    float4 colFur;   // rgb = fur tint, w = 1 if custom fur active
    float4 colHood;  // rgb = hood tint, w = 1 if custom hood active
    float4 colAcc;   // rgb = flower tint, w = 1 if custom flower active
};
cbuffer BonesCB : register(b1) {
    Bone bones[32];
};

struct Vin {
    float3 pos : POSITION;
    float3 nrm : NORMAL;
    float2 uv  : TEXCOORD;
    uint4  bi  : BLENDINDICES;
    float4 bw  : BLENDWEIGHT;
};
struct Vout {
    float4 pos : SV_Position;
    float2 uv  : TEXCOORD0;
    float3 vn  : TEXCOORD1;
};

float3 skinPos(float3 p, uint idx) {
    Bone b = bones[idx];
    float4 q = float4(p, 1.0);
    return float3(dot(b.r0, q), dot(b.r1, q), dot(b.r2, q));
}
float3 skinNrm(float3 n, uint idx) {
    Bone b = bones[idx];
    return float3(dot(b.r0.xyz, n), dot(b.r1.xyz, n), dot(b.r2.xyz, n));
}

Vout vs_mesh(Vin v) {
    float3 sp = skinPos(v.pos, v.bi.x) * v.bw.x + skinPos(v.pos, v.bi.y) * v.bw.y + skinPos(v.pos, v.bi.z) * v.bw.z + skinPos(v.pos, v.bi.w) * v.bw.w;
    float3 sn = skinNrm(v.nrm, v.bi.x) * v.bw.x + skinNrm(v.nrm, v.bi.y) * v.bw.y + skinNrm(v.nrm, v.bi.z) * v.bw.z + skinNrm(v.nrm, v.bi.w) * v.bw.w;
    sn = normalize(sn + float3(0, 0, 1e-5));

    // Model Y-up (+X left, +Y up, +Z forward) -> Cat space (+x forward, +y left, +z up)
    float ms = view2.w;
    float3 q = float3(sp.z, sp.x, sp.y) * ms;
    float3 n = float3(sn.z, sn.x, sn.y);

    // Whole-body roll (roll / fall) around pivot z = 34
    const float pivot = 34.0;
    q.z -= pivot;
    float3 a = float3(q.x * roll.z + q.z * roll.w, q.y, -q.x * roll.w + q.z * roll.z);
    q = float3(a.x, a.y * roll.x - a.z * roll.y, a.y * roll.y + a.z * roll.x);
    q.z += pivot;
    float3 na = float3(n.x * roll.z + n.z * roll.w, n.y, -n.x * roll.w + n.z * roll.z);
    n = float3(na.x, na.y * roll.x - na.z * roll.y, na.y * roll.y + na.z * roll.x);

    // Squash & stretch + lift
    float sq = xform.z;
    q.x *= 1.0 - sq * 0.5;
    q.y *= 1.0 - sq * 0.5;
    q.z = q.z * (1.0 + sq) + xform.w;

    // Heading rotation
    float ch = xform.x, sh = xform.y;
    float3 w = float3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z);
    float3 nw = float3(n.x * ch - n.y * sh, n.x * sh + n.y * ch, n.z);

    // Cat Cursor 25-deg orthographic projection: canvas origin (120, 58)
    const float camS = 0.42, camC = 0.9075;
    float px = w.x + 120.0 - view.z;
    float py = w.y * camS + w.z * camC + 58.0 - view.w;
    float pz = -w.y * camC + w.z * camS;
    float3 vn = float3(nw.x, nw.y * camS + nw.z * camC, -nw.y * camC + nw.z * camS);

    Vout o;
    o.pos = float4(px * view.x / view2.x * 2.0 - 1.0, py * view.x / view.y * 2.0 - 1.0, clamp(0.5 - pz * 0.0025, 0.01, 0.99), 1.0);
    o.uv = v.uv;
    o.vn = vn;
    return o;
}

Texture2D tex : register(t0);
SamplerState smp : register(s0);

float4 ps_mesh(Vout i) : SV_Target {
    float2 uv = i.uv;
    int mid = int(view2.z + 0.5);
    if (mid == 2) {
        uv.y = clamp(uv.y + view2.y, view2.y + 0.002, view2.y + 0.246);
    }
    float4 t = tex.Sample(smp, uv);
    if (t.a < 0.04) discard;

    float2 wu = frac(uv);
    float lum = dot(t.rgb, float3(0.299, 0.587, 0.114));
    if (mid == 0 && colFur.w > 0.5) {
        float padM = (wu.x < 0.16 && wu.y > 0.48) ? smoothstep(0.05, 0.14, t.r - t.g) : 0.0;
        t.rgb = lerp(saturate(t.rgb * colFur.rgb), t.rgb, padM);
    } else if (mid == 1 && (colHood.w > 0.5 || colAcc.w > 0.5)) {
        bool inFlower = (wu.x < 0.245 && wu.y < 0.445);
        bool inButton = (length(wu - float2(0.914, 0.460)) < 0.068);
        float isPink = smoothstep(0.06, 0.16, t.r - t.g) * smoothstep(0.55, 0.72, lum);
        float centerDot = 1.0 - smoothstep(0.45, 0.65, lum);
        float isPetal = inFlower ? (1.0 - isPink) * (1.0 - centerDot) : 0.0;
        float isHood = (inFlower || inButton) ? isPink : 1.0;
        if (colHood.w > 0.5) {
            float ao = lerp(0.80, 1.03, smoothstep(0.56, 0.72, t.g));
            t.rgb = lerp(t.rgb, saturate(colHood.rgb * ao), isHood);
        }
        if (colAcc.w > 0.5) {
            float fShade = lerp(0.86, 1.0, smoothstep(0.72, 0.96, lum));
            t.rgb = lerp(t.rgb, saturate(colAcc.rgb * fShade), isPetal);
        }
    } else if (mid == 2 && colFur.w > 0.5) {
        float notNose = (wu.x > 0.868 && (uv.y - view2.y) < 0.072) ? 0.0 : 1.0;
        float isBright = smoothstep(0.62, 0.78, lum);
        float notBlue = 1.0 - smoothstep(0.01, 0.05, t.b - t.r);
        float notPink = 1.0 - smoothstep(0.04, 0.10, t.r - t.g) * smoothstep(-0.04, 0.02, t.b - t.g);
        float skinM = notNose * isBright * notBlue * notPink;
        t.rgb = lerp(t.rgb, saturate(t.rgb * colFur.rgb), skinM);
    }

    float3 vn = normalize(i.vn);
    float ndl = saturate(dot(vn, normalize(float3(-0.18, 0.55, 0.82))));
    float lit = lerp(0.84, 1.03, smoothstep(0.0, 0.85, ndl));
    float rim = pow(1.0 - saturate(abs(vn.z)), 2.5) * 0.045;
    float3 col = saturate(t.rgb * lit + rim);
    return float4(col * t.a, t.a);
}

// ---- Pass 2: Fullscreen ground shadow + crisp sticker outline + 4-tap supersampled composite
cbuffer PostCB : register(b0) {
    float4 pView;     // scale, viewH, ox, oy
    float4 pSize;     // viewW, owUnits, shadowAlpha, shadowScale
    float4 pOutline;  // r, g, b, 1
    float4 pShadow;   // sx, sy, 0, 0 (canvas units)
};

float4 vs_post(uint i : SV_VertexID) : SV_Position {
    float2 p = float2(i & 2, (i << 1) & 2);
    return float4(p * 2.0 - 1.0, 0.0, 1.0);
}

float sampleAlpha(float2 uv) {
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return 0.0;
    return tex.Sample(smp, uv).a;
}

float4 ps_post(float4 pos : SV_Position) : SV_Target {
    float2 inv = float2(1.0 / pSize.x, 1.0 / pView.y);
    float2 uv = pos.xy * inv;

    // 4-tap rotated-grid supersample of the 2x mesh render target
    float4 m = (
        tex.Sample(smp, uv + float2(-0.125, -0.375) * inv) +
        tex.Sample(smp, uv + float2( 0.375, -0.125) * inv) +
        tex.Sample(smp, uv + float2(-0.375,  0.125) * inv) +
        tex.Sample(smp, uv + float2( 0.125,  0.375) * inv)
    ) * 0.25;

    // Sticker outline & soft dark halo from circular alpha dilation
    float owPx = pSize.y * pView.x;
    float rimA = m.a;
    if (owPx > 0.1 && m.a < 0.99) {
        [unroll] for (int k = 0; k < 16; k++) {
            float ang = k * 0.39269908;
            float2 dir = float2(cos(ang), sin(ang)) * inv;
            rimA = max(rimA, sampleAlpha(uv + dir * owPx));
            if ((k & 1) == 0) rimA = max(rimA, sampleAlpha(uv + dir * (owPx * 0.55)));
        }
    }
    float haloA = rimA;
    float haloPx = owPx + 2.4 * pView.x;
    if (rimA < 0.99) {
        [unroll] for (int k = 0; k < 8; k++) {
            float ang = k * 0.78539816;
            float2 dir = float2(cos(ang), sin(ang)) * inv;
            haloA = max(haloA, sampleAlpha(uv + dir * haloPx));
        }
    }

    // Soft elliptical ground shadow under feet
    float2 cp = float2(pos.x, pView.y - pos.y) / pView.x + float2(pView.z, pView.w);
    float2 d = (cp - pShadow.xy) / (float2(29.0, 12.0) * max(0.35, pSize.w));
    float sh = pSize.z * (0.95 * smoothstep(1.35, 0.25, length(d)) + 0.55 * smoothstep(0.95, 0.1, length(d * 1.15)));
    float halo = 0.11 * smoothstep(0.05, 0.9, haloA);

    float4 c = float4(0, 0, 0, max(sh, halo));
    float rim = smoothstep(0.18, 0.78, rimA);
    c = c * (1.0 - rim) + float4(pOutline.rgb, 1.0) * rim;
    c = c * (1.0 - m.a) + m;
    return c;
}
