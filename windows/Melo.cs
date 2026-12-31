using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using static M;

/// Packed 3D mesh + 31-joint skeleton for My Melody (loaded once from embedded melo.bin).
static class MeloAsset
{
    public struct Joint { public int parent; public V3 locPos, worldPos; }
    public struct MeshData { public byte[] verts; public int vertCount; public ushort[] indices; }

    public static readonly Joint[] Joints;
    public static readonly MeshData[] Meshes;

    // Joint indices matching melo.bin hierarchy
    public const int JRoot = 1, JHips = 2, JLUpLeg = 3, JLLeg = 4, JLFoot = 5, JRUpLeg = 7, JRLeg = 8, JRFoot = 9;
    public const int JTail1 = 11, JTail2 = 12, JSpine = 13, JLShoulder = 14, JLArm = 15, JLForeArm = 16, JLHand = 17;
    public const int JNeck = 18, JHead = 19, JEarRoot = 20, JLEar1 = 21, JLEar2 = 22, JLEar3 = 23, JREar1 = 24, JREar2 = 25, JREar3 = 26;
    public const int JRShoulder = 27, JRArm = 28, JRForeArm = 29, JRHand = 30;

    static MeloAsset()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("melo.bin") ?? throw new FileNotFoundException("melo.bin"))
        using (var r = new BinaryReader(s))
        {
            r.ReadBytes(4); // "MELO"
            int nj = r.ReadInt32(), nm = r.ReadInt32();
            Joints = new Joint[nj];
            for (int i = 0; i < nj; i++)
                Joints[i] = new Joint { parent = r.ReadInt32(), locPos = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), worldPos = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
            Meshes = new MeshData[nm];
            for (int i = 0; i < nm; i++)
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32();
                var vbytes = r.ReadBytes(nv * 52);
                var ibytes = r.ReadBytes(ni * 2);
                var idx = new ushort[ni];
                Buffer.BlockCopy(ibytes, 0, idx, 0, ibytes.Length);
                Meshes[i] = new MeshData { verts = vbytes, vertCount = nv, indices = idx };
            }
        }
    }
}

[StructLayout(LayoutKind.Sequential)] struct BoneRows { public V4 r0, r1, r2; }

sealed class MeloFrame
{
    public BoneRows[] bones = new BoneRows[32];
    public int headTex, faceTex, blinkSlot;
    public float heading, squash, lift, rollX, rollY, modelScale, outlineW, shadowAlpha, shadowScale, shadowX, shadowY;
    public V4 outline, colFur, colHood, colAcc;
    public RigFrame rig = new RigFrame();
}

/// Drives My Melody's 31-joint skeleton & 5 facial expression sheets across all 17 Cat Cursor moves and 4 toys.
static class MeloAnim
{
    // Base hood colours matching head_00..05.png (pink, coral, red, mint, blue, lavender)
    public static readonly string[] HoodHex = { "FCA8C5", "FD9285", "FC6B75", "93F1FE", "5F99F3", "AF91E7" };
    public static string[] HoodLabels => new[] { Lang.L("hood.0"), Lang.L("hood.1"), Lang.L("hood.2"), Lang.L("hood.3"), Lang.L("hood.4"), Lang.L("hood.5") };

    struct Mat3
    {
        public float m00, m01, m02, m10, m11, m12, m20, m21, m22;
        public static Mat3 Id => new Mat3 { m00 = 1, m11 = 1, m22 = 1 };
        public static Mat3 Scale(float sx, float sy, float sz) => new Mat3 { m00 = sx, m11 = sy, m22 = sz };
        public static Mat3 Euler(V3 e)
        {
            float cx = cos(e.x), sx = sin(e.x), cy = cos(e.y), sy = sin(e.y), cz = cos(e.z), sz = sin(e.z);
            // Rz * Ry * Rx
            return new Mat3 {
                m00 = cz * cy, m01 = cz * sy * sx - sz * cx, m02 = cz * sy * cx + sz * sx,
                m10 = sz * cy, m11 = sz * sy * sx + cz * cx, m12 = sz * sy * cx - cz * sx,
                m20 = -sy,     m21 = cy * sx,                m22 = cy * cx
            };
        }
        public static Mat3 Mul(Mat3 a, Mat3 b) => new Mat3 {
            m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20, m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21, m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22,
            m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20, m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21, m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22,
            m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20, m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21, m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22
        };
        public V3 Apply(V3 v) => new V3(m00 * v.x + m01 * v.y + m02 * v.z, m10 * v.x + m11 * v.y + m12 * v.z, m20 * v.x + m21 * v.y + m22 * v.z);
    }

    public static MeloFrame Build(Animator a, Style s, float heading, float shadow = 1, bool iconPose = false)
    {
        int nj = MeloAsset.Joints.Length;
        var rot = new V3[nj];
        var scl = new V3[nj];
        for (int i = 0; i < nj; i++) scl[i] = new V3(1, 1, 1);

        float t = a.t, T = a.time, w = a.phase * 2 * PI, b = sin(T * 2.4f);
        float earFlop = a.pose.earBack;
        float lift = a.pose.lift, squash = a.pose.squash, rollX = 0, rollY = 0;
        var rootOff = new V3(0, 0, 0);

        // Relaxed base stance (arms lowered from T-pose, right ear folded in classic Sanrio My Melody silhouette!)
        rot[MeloAsset.JLArm] = new V3(0, 0, -0.92f + b * 0.03f);
        rot[MeloAsset.JRArm] = new V3(0, 0, 0.92f - b * 0.03f);
        rot[MeloAsset.JLForeArm] = new V3(-0.08f, 0, -0.06f);
        rot[MeloAsset.JRForeArm] = new V3(-0.08f, 0, 0.06f);
        // Gentle upward head tilt so her eyes shine clearly from under the pink hood at the 25-degree camera angle
        float headYaw = a.pose.headYaw;
        float headPitch = -0.22f - (a.pose.headPitch - 0.24f) * 0.7f;
        float headRoll = -a.pose.headRoll;
        rot[MeloAsset.JHead] = new V3(headPitch, headYaw, headRoll);
        rot[MeloAsset.JSpine] = new V3(b * 0.02f, 0, 0);
        rot[MeloAsset.JTail1] = new V3(0.05f, sin(T * 2.0f) * 0.16f, 0);

        // Signature asymmetrical ears + springy ear bounce
        float earBob = sin(T * 2.4f - 0.8f) * 0.05f + earFlop * 0.35f;
        rot[MeloAsset.JLEar1] = new V3(0.05f + earBob * 0.5f, 0, -0.08f);
        rot[MeloAsset.JLEar2] = new V3(0.08f + earBob * 0.6f, 0, -0.06f);
        rot[MeloAsset.JLEar3] = new V3(0.06f + earBob * 0.4f, 0, -0.04f);
        rot[MeloAsset.JREar1] = new V3(0.14f + earBob * 0.4f, 0, 0.44f);
        rot[MeloAsset.JREar2] = new V3(0.32f + earBob * 0.5f, 0, 0.64f);
        rot[MeloAsset.JREar3] = new V3(0.24f + earBob * 0.4f, 0, 0.54f);

        int faceTex = 0; // 0=gentle smile, 1=happy open mouth, 2=>< dizzy, 3=sad, 4=surprised o
        int blink = a.pose.eyeOpen > 0.65f ? 0 : a.pose.eyeOpen > 0.25f ? 1 : 2;
        if (iconPose) { blink = 0; rot[MeloAsset.JHead] = new V3(-0.24f, 0.08f, -0.06f); }

        Act act = iconPose ? Act.idle : a.act;
        switch (act)
        {
            case Act.walk:
            {
                float sw = sin(w), cw = cos(w);
                rot[MeloAsset.JLUpLeg] = new V3(-sw * 0.65f, 0, 0); rot[MeloAsset.JLLeg] = new V3(max(0, sw) * 0.55f, 0, 0);
                rot[MeloAsset.JRUpLeg] = new V3(sw * 0.65f, 0, 0);  rot[MeloAsset.JRLeg] = new V3(max(0, -sw) * 0.55f, 0, 0);
                rot[MeloAsset.JLArm] = new V3(sw * 0.55f, 0, -0.82f); rot[MeloAsset.JRArm] = new V3(-sw * 0.55f, 0, 0.82f);
                rot[MeloAsset.JSpine] = new V3(0.10f, -sw * 0.10f, cw * 0.06f);
                rot[MeloAsset.JHips] = new V3(0, sw * 0.08f, -cw * 0.05f);
                lift += abs(sw) * 5.0f;
                rot[MeloAsset.JLEar1].x += 0.14f + abs(cw) * 0.12f; rot[MeloAsset.JREar1].x += 0.12f + abs(cw) * 0.12f;
                break;
            }
            case Act.run:
            {
                float sw = sin(w), cw = cos(w);
                faceTex = 1;
                rot[MeloAsset.JLUpLeg] = new V3(-sw * 1.05f, 0, 0); rot[MeloAsset.JLLeg] = new V3(max(0, sw) * 0.9f, 0, 0);
                rot[MeloAsset.JRUpLeg] = new V3(sw * 1.05f, 0, 0);  rot[MeloAsset.JRLeg] = new V3(max(0, -sw) * 0.9f, 0, 0);
                rot[MeloAsset.JLArm] = new V3(sw * 0.9f + 0.15f, 0, -0.45f); rot[MeloAsset.JRArm] = new V3(-sw * 0.9f + 0.15f, 0, 0.45f);
                rot[MeloAsset.JSpine] = new V3(0.24f, -sw * 0.14f, cw * 0.07f);
                rot[MeloAsset.JHead] = new V3(-0.34f, headYaw, -cw * 0.06f);
                lift = max(0, sw) * 9.0f + abs(cw) * 4.0f;
                rot[MeloAsset.JLEar1].x += 0.36f + cw * 0.12f; rot[MeloAsset.JLEar2].x += 0.28f;
                rot[MeloAsset.JREar1].x += 0.32f + cw * 0.12f; rot[MeloAsset.JREar2].x += 0.24f;
                break;
            }
            case Act.sit:
            {
                rot[MeloAsset.JLUpLeg] = new V3(-1.38f, 0.20f, 0); rot[MeloAsset.JRUpLeg] = new V3(-1.38f, -0.20f, 0);
                rot[MeloAsset.JLArm] = new V3(-0.22f, 0, -0.78f); rot[MeloAsset.JRArm] = new V3(-0.22f, 0, 0.78f);
                rot[MeloAsset.JHead] = new V3(-0.18f + b * 0.03f, headYaw, 0.07f);
                rootOff.y = -1.75f;
                break;
            }
            case Act.loading:
            {
                faceTex = 4;
                float tilt = sin(T * 2.6f);
                rot[MeloAsset.JLUpLeg] = new V3(-1.38f, 0.20f, 0); rot[MeloAsset.JRUpLeg] = new V3(-1.38f, -0.20f, 0);
                rot[MeloAsset.JLArm] = new V3(-0.35f, 0, -0.72f); rot[MeloAsset.JRArm] = new V3(-0.35f, 0, 0.72f);
                rot[MeloAsset.JHead] = new V3(-0.22f, headYaw, tilt * 0.24f);
                rot[MeloAsset.JLEar1].z -= tilt * 0.12f; rot[MeloAsset.JREar1].z -= tilt * 0.10f;
                rootOff.y = -1.75f;
                break;
            }
            case Act.sleep:
            {
                float k = smooth(t / 0.6f), sb = sin(T * 1.6f);
                if (t > 0.7f) blink = 2;
                rot[MeloAsset.JLUpLeg] = new V3(-1.38f * k, 0.22f * k, 0); rot[MeloAsset.JRUpLeg] = new V3(-1.38f * k, -0.22f * k, 0);
                rot[MeloAsset.JLArm] = new V3(-0.3f * k, 0, -0.82f); rot[MeloAsset.JRArm] = new V3(-0.3f * k, 0, 0.82f);
                rot[MeloAsset.JSpine] = new V3(0.24f * k + sb * 0.03f, 0, 0.08f * k);
                rot[MeloAsset.JHead] = new V3(-0.04f + 0.18f * k + sb * 0.04f, headYaw * (1 - 0.5f * k), 0.18f * k);
                rot[MeloAsset.JLEar1].x += 0.25f * k; rot[MeloAsset.JREar1].x += 0.25f * k;
                rootOff.y = -1.85f * k;
                break;
            }
            case Act.wake:
            {
                float k = sin(clamp01(t / 0.85f) * PI);
                faceTex = t < 0.55f ? 4 : 0; blink = t < 0.35f ? 2 : 0;
                rot[MeloAsset.JLArm] = new V3(-0.2f * k, 0, -0.92f + 1.95f * k);
                rot[MeloAsset.JRArm] = new V3(-0.2f * k, 0, 0.92f - 1.95f * k);
                rot[MeloAsset.JSpine] = new V3(-0.18f * k, 0, 0);
                rot[MeloAsset.JHead] = new V3(-0.34f * k - 0.16f, 0, 0);
                lift += 4 * k;
                break;
            }
            case Act.stretch:
            {
                float k = sin(clamp01(t / 1.2f) * PI);
                faceTex = 0; blink = t > 0.3f && t < 0.95f ? 2 : 0;
                rot[MeloAsset.JLArm] = new V3(-0.15f * k, 0, -0.92f + 2.0f * k);
                rot[MeloAsset.JRArm] = new V3(-0.15f * k, 0, 0.92f - 2.0f * k);
                rot[MeloAsset.JSpine] = new V3(-0.20f * k, 0, 0);
                rot[MeloAsset.JHead] = new V3(-0.35f * k - 0.15f, 0, sin(T * 5) * 0.08f * k);
                lift += 5 * k;
                break;
            }
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws:
            {
                faceTex = 1; blink = 0;
                bool both = act == Act.bothPaws, left = act == Act.leftPaw || both, right = act == Act.rightPaw || both;
                float upK = t < 0.08f ? t / 0.08f : 1 - clamp01((t - 0.08f) / 0.12f);
                float hitK = t >= 0.07f && t < 0.32f ? sin(clamp01((t - 0.07f) / 0.25f) * PI) : 0;
                if (left) { rot[MeloAsset.JLArm] = new V3(-1.35f * hitK - 0.4f * upK, 0, -0.92f + 1.55f * upK + 0.55f * hitK); rot[MeloAsset.JLForeArm] = new V3(-0.25f * hitK, 0, 0.2f * upK); }
                if (right) { rot[MeloAsset.JRArm] = new V3(-1.35f * hitK - 0.4f * upK, 0, 0.92f - 1.55f * upK - 0.55f * hitK); rot[MeloAsset.JRForeArm] = new V3(-0.25f * hitK, 0, -0.2f * upK); }
                rot[MeloAsset.JSpine] = new V3(0.22f * hitK - 0.12f * upK, left && !right ? -0.18f * hitK : (right && !left ? 0.18f * hitK : 0), 0);
                rot[MeloAsset.JHead] = new V3(-0.28f + 0.12f * hitK, 0, 0);
                if (both) lift += 10 * upK;
                break;
            }
            case Act.drag:
            {
                faceTex = 4; float sw = sin(w), tug = sin(w * 2) * 0.07f;
                rot[MeloAsset.JRoot] = new V3(0.22f + tug * 0.5f, 0, 0);
                rot[MeloAsset.JSpine] = new V3(0.62f + tug, -sw * 0.07f, 0);
                rot[MeloAsset.JHead] = new V3(-0.78f - tug * 0.6f, headYaw * 0.5f, sw * 0.04f);
                rot[MeloAsset.JLShoulder] = new V3(0, -0.25f, -0.05f);
                rot[MeloAsset.JRShoulder] = new V3(0,  0.25f,  0.05f);
                rot[MeloAsset.JLArm] = new V3(0, -1.18f - sw * 0.10f, -0.22f - tug * 0.4f);
                rot[MeloAsset.JRArm] = new V3(0,  1.18f + sw * 0.10f,  0.22f + tug * 0.4f);
                rot[MeloAsset.JLForeArm] = new V3(0, -0.18f, -0.05f);
                rot[MeloAsset.JRForeArm] = new V3(0,  0.18f,  0.05f);
                rot[MeloAsset.JLUpLeg] = new V3(0.12f - sw * 0.48f, 0, 0); rot[MeloAsset.JLLeg] = new V3(0.32f + max(0, sw) * 0.30f, 0, 0);
                rot[MeloAsset.JRUpLeg] = new V3(0.12f + sw * 0.48f, 0, 0); rot[MeloAsset.JRLeg] = new V3(0.32f + max(0, -sw) * 0.30f, 0, 0);
                rot[MeloAsset.JLEar1].x += 0.20f + tug; rot[MeloAsset.JREar1].x += 0.18f + tug;
                rootOff.y = -0.45f;
                break;
            }
            case Act.meow:
            {
                float k = smooth(t / 0.12f) * (1 - smooth((t - 0.8f) / 0.25f));
                faceTex = 1; blink = 0;
                rot[MeloAsset.JLArm] = new V3(-0.25f * k, 0, -0.92f + 1.45f * k);
                rot[MeloAsset.JRArm] = new V3(-0.25f * k, 0, 0.92f - 1.45f * k);
                rot[MeloAsset.JHead] = new V3(-0.24f - 0.18f * k, headYaw, sin(T * 10) * 0.08f * k);
                rot[MeloAsset.JLEar1].z -= 0.16f * k; rot[MeloAsset.JREar1].z -= 0.12f * k;
                lift += 7 * k;
                break;
            }
            case Act.purr:
            {
                faceTex = 1; blink = 2; // beaming happy closed eyes + open pink smile!
                float sway = sin(T * 10);
                rot[MeloAsset.JLArm] = new V3(-0.95f, 0.35f, -0.25f + sway * 0.15f);
                rot[MeloAsset.JRArm] = new V3(-0.95f, -0.35f, 0.25f + sway * 0.15f);
                rot[MeloAsset.JLUpLeg] = new V3(-max(0, sway) * 0.35f, 0, 0); rot[MeloAsset.JRUpLeg] = new V3(-max(0, -sway) * 0.35f, 0, 0);
                rot[MeloAsset.JHead] = new V3(-0.26f, 0, sway * 0.14f);
                lift += abs(sway) * 3.5f;
                break;
            }
            case Act.fall:
            {
                faceTex = 2; blink = 0;
                if (t < 0.8f)
                {
                    rot[MeloAsset.JLArm] = new V3(-0.3f, 0, 0.55f); rot[MeloAsset.JRArm] = new V3(-0.3f, 0, -0.55f);
                    rot[MeloAsset.JLUpLeg] = new V3(-sin(T * 18) * 0.6f, 0, 0); rot[MeloAsset.JRUpLeg] = new V3(sin(T * 18) * 0.6f, 0, 0);
                    lift = 8;
                }
                else if (t < 2.15f)
                {
                    float k = smooth((t - 0.8f) / 0.18f), kick = sin(T * 11) * 0.35f;
                    rollX = 1.52f * k; lift = 6 * k;
                    rot[MeloAsset.JLArm] = new V3(-0.2f, 0, 0.45f + kick * 0.4f); rot[MeloAsset.JRArm] = new V3(-0.2f, 0, -0.45f - kick * 0.4f);
                    rot[MeloAsset.JLUpLeg] = new V3(-0.45f + kick, 0.15f, 0); rot[MeloAsset.JRUpLeg] = new V3(-0.45f - kick, -0.15f, 0);
                    rot[MeloAsset.JHead] = new V3(0.05f, 0, sin(T * 7) * 0.15f);
                }
                else
                {
                    float k = 1 - smooth((t - 2.15f) / 0.45f);
                    rollX = 1.52f * k; lift = 6 * k;
                }
                break;
            }
            case Act.roll:
            {
                faceTex = 2; blink = 0;
                rollY = a.rollAngle;
                rot[MeloAsset.JLArm] = new V3(-0.85f, 0.55f, -0.5f); rot[MeloAsset.JRArm] = new V3(-0.85f, -0.55f, 0.5f);
                rot[MeloAsset.JLUpLeg] = new V3(-1.35f, 0, 0); rot[MeloAsset.JRUpLeg] = new V3(-1.35f, 0, 0);
                rot[MeloAsset.JSpine] = new V3(0.35f, 0, 0); rot[MeloAsset.JHead] = new V3(0.25f, 0, 0);
                rot[MeloAsset.JLEar1] = new V3(0.85f, 0, -0.1f); rot[MeloAsset.JREar1] = new V3(0.85f, 0, 0.25f);
                break;
            }
            case Act.play:
            {
                bool happy = a.toy.Happy(t);
                faceTex = happy ? 1 : 0; if (happy) blink = 0;
                var sp = a.toy.At(t).p;
                float ty = sp.y, tz = sp.z;
                rot[MeloAsset.JHead] = new V3(-0.18f - (tz - 24) * 0.01f, clamp(ty * 0.03f, -0.55f, 0.55f), -ty * 0.008f);
                if (a.toy == Plaything.fish && t % 6.4f > 2.1f && t % 6.4f < 5.4f)
                {
                    float kick = sin(T * 15) * 0.45f;
                    rollX = 1.48f; lift = 5;
                    rot[MeloAsset.JLArm] = new V3(-1.1f, 0.45f, -0.25f); rot[MeloAsset.JRArm] = new V3(-1.1f, -0.45f, 0.25f);
                    rot[MeloAsset.JLUpLeg] = new V3(-0.6f + kick, 0.1f, 0); rot[MeloAsset.JRUpLeg] = new V3(-0.6f - kick, -0.1f, 0);
                }
                else if (a.toy == Plaything.feather)
                {
                    float c = t / 0.7f, q = frac(c); bool left = ty > 0;
                    float reach = q < 0.5f ? sin(q / 0.5f * PI) : 0;
                    if (left) rot[MeloAsset.JLArm] = new V3(-1.2f * reach, 0, -0.92f + 1.85f * reach);
                    else rot[MeloAsset.JRArm] = new V3(-1.2f * reach, 0, 0.92f - 1.85f * reach);
                    if ((int)c % 4 == 3 && q < 0.6f) lift += 12 * sin(q / 0.6f * PI);
                }
                else
                {
                    float bat = sin(T * 8.5f);
                    rot[MeloAsset.JLArm] = new V3(-0.95f * max(0, bat), 0, -0.75f + 0.5f * max(0, bat));
                    rot[MeloAsset.JRArm] = new V3(-0.95f * max(0, -bat), 0, 0.75f - 0.5f * max(0, -bat));
                    rot[MeloAsset.JSpine] = new V3(0.18f, -bat * 0.14f, 0);
                }
                break;
            }
        }

        // Studio shape sliders apply directly to the 3D skeleton!
        float chub = clamp(s.chub, 0.8f, 1.35f), headS = clamp(s.head, 0.8f, 1.25f), earS = clamp(s.ears, 0.5f, 1.5f);
        scl[MeloAsset.JHips] = new V3(chub, 1, chub);
        scl[MeloAsset.JSpine] = new V3(chub, 1, chub);
        scl[MeloAsset.JHead] = new V3(headS / chub, headS, headS / chub);
        scl[MeloAsset.JLEar1] = new V3(1, earS, 1);
        scl[MeloAsset.JREar1] = new V3(1, earS, 1);

        // Forward kinematics in Y-up model space
        var wr = new Mat3[nj]; var wt = new V3[nj];
        int pat = ((int)s.pattern % 6 + 6) % 6;
        bool customFur = !string.Equals(s.fur, "FFFFFF", StringComparison.OrdinalIgnoreCase);
        bool customHood = !string.Equals(s.fur2, HoodHex[pat], StringComparison.OrdinalIgnoreCase);
        bool customAcc = !string.Equals(s.inner, "FFFFFF", StringComparison.OrdinalIgnoreCase);
        bool useShaderHead = customHood || (customAcc && pat >= 3);
        var vf = Style.Vec(s.fur); var vh = Style.Vec(s.fur2); var va = Style.Vec(s.inner);
        var outF = new MeloFrame
        {
            headTex = useShaderHead ? 0 : pat, faceTex = faceTex, blinkSlot = blink,
            heading = heading, squash = squash, lift = lift, rollX = rollX, rollY = rollY,
            modelScale = 5.2f, outlineW = 3.2f * s.outlineWidth, outline = Style.Vec(s.outline),
            colFur = new V4(vf.x, vf.y, vf.z, customFur ? 1 : 0),
            colHood = new V4(vh.x, vh.y, vh.z, useShaderHead ? 1 : 0),
            colAcc = new V4(va.x, va.y, va.z, customAcc ? 1 : 0),
            shadowAlpha = 0.17f * shadow, shadowScale = max(0.45f, 1 - lift / 95f) * chub
        };

        for (int i = 0; i < nj; i++)
        {
            var j = MeloAsset.Joints[i];
            var loc = Mat3.Mul(Mat3.Euler(rot[i]), Mat3.Scale(scl[i].x, scl[i].y, scl[i].z));
            if (j.parent < 0) { wr[i] = loc; wt[i] = j.locPos + rootOff; }
            else { wr[i] = Mat3.Mul(wr[j.parent], loc); wt[i] = wt[j.parent] + wr[j.parent].Apply(j.locPos); }
            var sh = wt[i] - wr[i].Apply(j.worldPos);
            outF.bones[i] = new BoneRows
            {
                r0 = new V4(wr[i].m00, wr[i].m01, wr[i].m02, sh.x),
                r1 = new V4(wr[i].m10, wr[i].m11, wr[i].m12, sh.y),
                r2 = new V4(wr[i].m20, wr[i].m21, wr[i].m22, sh.z)
            };
        }

        // Project key points & full 31-bone skeleton into RigFrame for Effects (speech bubble, hearts, stars, Zzz, toys, Show bones)
        float ch = cos(heading), shH = sin(heading), cx = cos(rollX), sx = sin(rollX), cy = cos(rollY), sy = sin(rollY);
        V2 Flat(V3 mp)
        {
            var q = new V3(mp.z, mp.x, mp.y) * outF.modelScale;
            q.z -= 34f;
            var qa = new V3(q.x * cy + q.z * sy, q.y, -q.x * sy + q.z * cy);
            q = new V3(qa.x, qa.y * cx - qa.z * sx, qa.y * sx + qa.z * cx);
            q.z += 34f;
            q.x *= 1 - squash * 0.5f; q.y *= 1 - squash * 0.5f; q.z = q.z * (1 + squash) + lift;
            var ww = new V3(q.x * ch - q.y * shH, q.x * shH + q.y * ch, q.z);
            return new V2(ww.x + Rig.OriginX, ww.y * 0.42f + ww.z * 0.9075f + Rig.OriginY);
        }
        var jHead = wt[MeloAsset.JHead];
        outF.rig.head = Flat(jHead + new V3(0, 1.5f, 0));
        outF.rig.earTop = new V2(outF.rig.head.x, max(Flat(wt[MeloAsset.JLEar3] + new V3(0, 3.0f, 0)).y, Flat(wt[MeloAsset.JREar3] + new V3(0, 2.0f, 0)).y));
        outF.rig.paw = Flat(new V3(0, 1.5f, 4.5f));
        outF.shadowX = Rig.OriginX + (rollX != 0 ? 4 : 1);
        outF.shadowY = Rig.OriginY - 1;

        V2[] Chain(params int[] ids) { var arr = new V2[ids.Length]; for (int i = 0; i < ids.Length; i++) arr[i] = Flat(wt[ids[i]]); return arr; }
        outF.rig.bones.Add(Chain(MeloAsset.JSpine, MeloAsset.JLShoulder, MeloAsset.JLArm, MeloAsset.JLForeArm, MeloAsset.JLHand));
        outF.rig.bones.Add(Chain(MeloAsset.JSpine, MeloAsset.JRShoulder, MeloAsset.JRArm, MeloAsset.JRForeArm, MeloAsset.JRHand));
        outF.rig.bones.Add(Chain(MeloAsset.JHips, MeloAsset.JLUpLeg, MeloAsset.JLLeg, MeloAsset.JLFoot));
        outF.rig.bones.Add(Chain(MeloAsset.JHips, MeloAsset.JRUpLeg, MeloAsset.JRLeg, MeloAsset.JRFoot));
        outF.rig.bones.Add(Chain(MeloAsset.JHips, MeloAsset.JTail1, MeloAsset.JTail2));
        outF.rig.bones.Add(Chain(MeloAsset.JHips, MeloAsset.JSpine, MeloAsset.JNeck, MeloAsset.JHead, MeloAsset.JEarRoot));
        outF.rig.bones.Add(Chain(MeloAsset.JEarRoot, MeloAsset.JLEar1, MeloAsset.JLEar2, MeloAsset.JLEar3));
        outF.rig.bones.Add(Chain(MeloAsset.JEarRoot, MeloAsset.JREar1, MeloAsset.JREar2, MeloAsset.JREar3));
        return outF;
    }
}

/// Direct3D 11 skinned 3D mesh renderer for My Melody. Shares Renderer's D3D11 device & context with zero extra packages.
sealed unsafe class MeloGpu
{
    [StructLayout(LayoutKind.Sequential)] struct BufDesc { public int size, usage, bind, cpu, misc, stride; }
    [StructLayout(LayoutKind.Sequential)] struct SubData { public IntPtr mem; public int pitch, slice; }
    [StructLayout(LayoutKind.Sequential)] struct TexDesc { public int w, h, mips, array, format, sc, sq, usage, bind, cpu, misc; }
    [StructLayout(LayoutKind.Sequential)] struct InputElem { public IntPtr name; public uint semIdx, fmt, slot, off, cls, step; }
    [StructLayout(LayoutKind.Sequential)] struct RastDesc { public int fill, cull, ccw, bias; public float biasClamp, slope; public int depthClip, scissor, msaa, aaLine; }
    [StructLayout(LayoutKind.Sequential)] struct StencilOp { public int fail, dfail, pass, func; }
    [StructLayout(LayoutKind.Sequential)] struct DepthDesc { public int enable, mask, func, stencil; public byte rmask, wmask; public StencilOp front, back; }
    [StructLayout(LayoutKind.Sequential)] struct RtBlend { public int enable, src, dst, op, srcA, dstA, opA; public byte mask; }
    [StructLayout(LayoutKind.Sequential)] struct BlendDesc { public int a2c, indep; public RtBlend r0, r1, r2, r3, r4, r5, r6, r7; }
    [StructLayout(LayoutKind.Sequential)] struct SampDesc { public int filter, u, v, w; public float mipBias; public uint aniso; public int cmp; public float b0, b1, b2, b3, minLod, maxLod; }
    [StructLayout(LayoutKind.Sequential)] struct Viewport { public float x, y, w, h, min, max; }
    [StructLayout(LayoutKind.Sequential)] struct MeshCB { public V4 view, view2, xform, roll, colFur, colHood, colAcc; }
    [StructLayout(LayoutKind.Sequential)] struct PostCB { public V4 view, size, outline, shadow; }

    sealed class LayerBuf { public int w, h; public IntPtr colTex, colRtv, colSrv, depTex, depDsv; public long used; }

    IntPtr vsMesh, psMesh, vsPost, psPost, il, cbMesh, cbBones, cbPost, rs, dsOpaque, bsPremul, smpWrap, smpClamp;
    readonly IntPtr[] vb = new IntPtr[3], ib = new IntPtr[3];
    readonly int[] idxCount = new int[3];
    IntPtr texBody; readonly IntPtr[] texHead = new IntPtr[6], texFace = new IntPtr[5];
    readonly List<LayerBuf> layers = new List<LayerBuf>(); long clock;

    static void* Fn(IntPtr o, int i) => (*(void***)o)[i];
    static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " failed (0x" + hr.ToString("X8") + ")"); }
    static void Rel(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }

    public MeloGpu(IntPtr dev)
    {
        IntPtr bVm = Renderer.CompileRes("melo.hlsl", "vs_mesh", "vs_4_0");
        IntPtr bPm = Renderer.CompileRes("melo.hlsl", "ps_mesh", "ps_4_0");
        IntPtr bVp = Renderer.CompileRes("melo.hlsl", "vs_post", "vs_4_0");
        IntPtr bPp = Renderer.CompileRes("melo.hlsl", "ps_post", "ps_4_0");
        try
        {
            IntPtr s;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 12))(dev, Renderer.BlobPtr(bVm), Renderer.BlobSize(bVm), IntPtr.Zero, &s), "Melo VS"); vsMesh = s;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 15))(dev, Renderer.BlobPtr(bPm), Renderer.BlobSize(bPm), IntPtr.Zero, &s), "Melo PS"); psMesh = s;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 12))(dev, Renderer.BlobPtr(bVp), Renderer.BlobSize(bVp), IntPtr.Zero, &s), "Melo Post VS"); vsPost = s;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 15))(dev, Renderer.BlobPtr(bPp), Renderer.BlobSize(bPp), IntPtr.Zero, &s), "Melo Post PS"); psPost = s;

            // Input layout matching 52-byte packed vertex in melo.bin
            var names = new[] { "POSITION", "NORMAL", "TEXCOORD", "BLENDINDICES", "BLENDWEIGHT" };
            var ptrs = new IntPtr[names.Length];
            try
            {
                for (int i = 0; i < names.Length; i++) ptrs[i] = Marshal.StringToHGlobalAnsi(names[i]);
                InputElem* elems = stackalloc InputElem[5];
                elems[0] = new InputElem { name = ptrs[0], fmt = 6,  off = 0  }; // R32G32B32_FLOAT
                elems[1] = new InputElem { name = ptrs[1], fmt = 6,  off = 12 }; // R32G32B32_FLOAT
                elems[2] = new InputElem { name = ptrs[2], fmt = 16, off = 24 }; // R32G32_FLOAT
                elems[3] = new InputElem { name = ptrs[3], fmt = 30, off = 32 }; // R8G8B8A8_UINT
                elems[4] = new InputElem { name = ptrs[4], fmt = 2,  off = 36 }; // R32G32B32A32_FLOAT
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, InputElem*, uint, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 11))(dev, elems, 5, Renderer.BlobPtr(bVm), Renderer.BlobSize(bVm), &s), "Melo InputLayout");
                il = s;
            }
            finally { for (int i = 0; i < ptrs.Length; i++) if (ptrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(ptrs[i]); }
        }
        finally { Rel(ref bVm); Rel(ref bPm); Rel(ref bVp); Rel(ref bPp); }

        cbMesh = MakeBuf(dev, sizeof(MeshCB), 4, IntPtr.Zero);
        cbBones = MakeBuf(dev, sizeof(BoneRows) * 32, 4, IntPtr.Zero);
        cbPost = MakeBuf(dev, sizeof(PostCB), 4, IntPtr.Zero);

        for (int i = 0; i < 3; i++)
        {
            var m = MeloAsset.Meshes[i]; idxCount[i] = m.indices.Length;
            fixed (byte* vp = m.verts) vb[i] = MakeBuf(dev, m.verts.Length, 1, (IntPtr)vp);
            fixed (ushort* ip = m.indices) ib[i] = MakeBuf(dev, m.indices.Length * 2, 2, (IntPtr)ip);
        }

        IntPtr o;
        var rd = new RastDesc { fill = 3, cull = 1, depthClip = 1 };
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, RastDesc*, IntPtr*, int>)Fn(dev, 22))(dev, &rd, &o), "Melo RS"); rs = o;
        var sop = new StencilOp { fail = 1, dfail = 1, pass = 1, func = 8 };
        var dd = new DepthDesc { enable = 1, mask = 1, func = 4, rmask = 0xFF, wmask = 0xFF, front = sop, back = sop };
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, DepthDesc*, IntPtr*, int>)Fn(dev, 21))(dev, &dd, &o), "Melo DS"); dsOpaque = o;
        var rtDef = new RtBlend { src = 2, dst = 1, op = 1, srcA = 2, dstA = 1, opA = 1, mask = 0xF };
        var bd = new BlendDesc { r0 = new RtBlend { enable = 1, src = 2, dst = 6, op = 1, srcA = 2, dstA = 6, opA = 1, mask = 0xF }, r1 = rtDef, r2 = rtDef, r3 = rtDef, r4 = rtDef, r5 = rtDef, r6 = rtDef, r7 = rtDef };
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, BlendDesc*, IntPtr*, int>)Fn(dev, 20))(dev, &bd, &o), "Melo Blend"); bsPremul = o;
        var sd = new SampDesc { filter = 0x15, u = 1, v = 3, w = 3, aniso = 1, cmp = 1, maxLod = float.MaxValue };
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, SampDesc*, IntPtr*, int>)Fn(dev, 23))(dev, &sd, &o), "Melo Sampler Wrap"); smpWrap = o;
        sd.u = 3;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, SampDesc*, IntPtr*, int>)Fn(dev, 23))(dev, &sd, &o), "Melo Sampler Clamp"); smpClamp = o;

        texBody = LoadTex(dev, "melo.body_00.png");
        for (int i = 0; i < 6; i++) texHead[i] = LoadTex(dev, "melo.head_0" + i + ".png");
        for (int i = 0; i < 5; i++) texFace[i] = LoadTex(dev, "melo.face_0" + i + ".png");
    }

    static IntPtr MakeBuf(IntPtr dev, int size, int bind, IntPtr init)
    {
        var d = new BufDesc { size = (size + 15) / 16 * 16, bind = bind };
        var sub = new SubData { mem = init };
        IntPtr p;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, BufDesc*, SubData*, IntPtr*, int>)Fn(dev, 3))(dev, &d, init == IntPtr.Zero ? null : &sub, &p), "Melo Buffer");
        return p;
    }

    static IntPtr LoadTex(IntPtr dev, string resName)
    {
        using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName) ?? throw new FileNotFoundException(resName))
        using (var bmp = new Bitmap(st))
        {
            var lk = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            IntPtr tex = IntPtr.Zero, srv = IntPtr.Zero;
            try
            {
                var td = new TexDesc { w = bmp.Width, h = bmp.Height, mips = 1, array = 1, format = 87, sc = 1, bind = 8 }; // B8G8R8A8_UNORM SRV
                var sub = new SubData { mem = lk.Scan0, pitch = lk.Stride };
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, TexDesc*, SubData*, IntPtr*, int>)Fn(dev, 5))(dev, &td, &sub, &tex), "Melo Tex " + resName);
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 7))(dev, tex, IntPtr.Zero, &srv), "Melo SRV " + resName);
                return srv;
            }
            finally { bmp.UnlockBits(lk); Rel(ref tex); }
        }
    }

    LayerBuf For(IntPtr dev, int w, int h)
    {
        var l = layers.Find(x => x.w == w && x.h == h);
        if (l == null)
        {
            if (layers.Count >= 6) { layers.Sort((a, b) => a.used.CompareTo(b.used)); FreeLayer(layers[0]); layers.RemoveAt(0); }
            l = new LayerBuf { w = w, h = h }; IntPtr p;
            var mkTex = (delegate* unmanaged[Stdcall]<IntPtr, TexDesc*, IntPtr, IntPtr*, int>)Fn(dev, 5);
            var td = new TexDesc { w = w, h = h, mips = 1, array = 1, format = 87, sc = 1, bind = 0x28 }; // RTV | SRV
            Ok(mkTex(dev, &td, IntPtr.Zero, &p), "Melo Layer Tex"); l.colTex = p;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 9))(dev, l.colTex, IntPtr.Zero, &p), "Melo Layer RTV"); l.colRtv = p;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 7))(dev, l.colTex, IntPtr.Zero, &p), "Melo Layer SRV"); l.colSrv = p;
            var dd = new TexDesc { w = w, h = h, mips = 1, array = 1, format = 40, sc = 1, bind = 0x40 }; // D32_FLOAT DSV
            Ok(mkTex(dev, &dd, IntPtr.Zero, &p), "Melo Depth Tex"); l.depTex = p;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 10))(dev, l.depTex, IntPtr.Zero, &p), "Melo DSV"); l.depDsv = p;
            layers.Add(l);
        }
        l.used = ++clock; return l;
    }
    static void FreeLayer(LayerBuf l) { Rel(ref l.colSrv); Rel(ref l.colRtv); Rel(ref l.colTex); Rel(ref l.depDsv); Rel(ref l.depTex); }

    public void Draw(IntPtr dev, IntPtr ctx, IntPtr outRtv, int outW, int outH, MeloFrame f, float scale, float ox, float oy)
    {
        // 2x supersampled offscreen render target for buttery-smooth anti-aliased 3D edges
        int sw = outW * 2, sh = outH * 2;
        var lb = For(dev, sw, sh);

        var upd = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48);
        var setRt = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33);
        var setVp = (delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Fn(ctx, 44);
        var setVs = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 11);
        var setPs = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9);
        var setVsCb = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 7);
        var setPsCb = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 16);
        var setSrv = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 8);
        var setSmp = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 10);
        var setBlend = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, uint, void>)Fn(ctx, 35);
        var setDepth = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(ctx, 36);
        var setRast = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(ctx, 43);
        var setIl = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(ctx, 17);
        var setVb = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, uint*, uint*, void>)Fn(ctx, 18);
        var setIb = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, void>)Fn(ctx, 19);
        var setTopo = (delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(ctx, 24);
        var drawIdx = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, int, void>)Fn(ctx, 12);
        var draw = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Fn(ctx, 13);

        // Unbind SRV before using lb.colRtv as render target
        IntPtr nullSrv = IntPtr.Zero; setSrv(ctx, 0, 1, &nullSrv);

        // ---- Pass 1: 3D skinned meshes into 2x supersampled offscreen RT
        float* zero = stackalloc float[4]; zero[0] = zero[1] = zero[2] = zero[3] = 0;
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, void>)Fn(ctx, 50))(ctx, lb.colRtv, zero);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, float, byte, void>)Fn(ctx, 53))(ctx, lb.depDsv, 1, 1.0f, 0);

        IntPtr rtv = lb.colRtv; setRt(ctx, 1, &rtv, lb.depDsv);
        var vp1 = new Viewport { w = sw, h = sh, max = 1 }; setVp(ctx, 1, &vp1);
        setRast(ctx, rs); setTopo(ctx, 4); setIl(ctx, il);
        setVs(ctx, vsMesh, IntPtr.Zero, 0); setPs(ctx, psMesh, IntPtr.Zero, 0);
        IntPtr s0 = smpWrap; setSmp(ctx, 0, 1, &s0);
        setDepth(ctx, dsOpaque, 0);

        fixed (BoneRows* bp = f.bones) upd(ctx, cbBones, 0, IntPtr.Zero, bp, 0, 0);
        IntPtr* cbs = stackalloc IntPtr[2]; cbs[0] = cbMesh; cbs[1] = cbBones;
        setVsCb(ctx, 0, 2, cbs); setPsCb(ctx, 0, 1, cbs);

        var mcb = new MeshCB
        {
            view = new V4(scale * 2, sh, ox, oy),
            view2 = new V4(sw, 0, 0, f.modelScale),
            xform = new V4(cos(f.heading), sin(f.heading), f.squash, f.lift),
            roll = new V4(cos(f.rollX), sin(f.rollX), cos(f.rollY), sin(f.rollY)),
            colFur = f.colFur, colHood = f.colHood, colAcc = f.colAcc
        };

        var srvList = new[] { texBody, texHead[f.headTex], texFace[f.faceTex] };
        uint stride = 52, off0 = 0;
        for (int i = 0; i < 3; i++)
        {
            mcb.view2.y = i == 2 ? f.blinkSlot * 0.25f : 0;
            mcb.view2.z = i;
            upd(ctx, cbMesh, 0, IntPtr.Zero, &mcb, 0, 0);
            setBlend(ctx, i == 2 ? bsPremul : IntPtr.Zero, null, 0xFFFFFFFF);
            IntPtr srv = srvList[i]; setSrv(ctx, 0, 1, &srv);
            IntPtr vbi = vb[i]; setVb(ctx, 0, 1, &vbi, &stride, &off0);
            setIb(ctx, ib[i], 57, 0); // DXGI_FORMAT_R16_UINT
            drawIdx(ctx, (uint)idxCount[i], 0, 0);
        }

        // ---- Pass 2: Ground shadow + sticker outline + 4-tap supersampled composite into output target
        rtv = outRtv; setRt(ctx, 1, &rtv, IntPtr.Zero);
        var vp2 = new Viewport { w = outW, h = outH, max = 1 }; setVp(ctx, 1, &vp2);
        setBlend(ctx, IntPtr.Zero, null, 0xFFFFFFFF); setDepth(ctx, IntPtr.Zero, 0); setRast(ctx, IntPtr.Zero); setIl(ctx, IntPtr.Zero);
        setVs(ctx, vsPost, IntPtr.Zero, 0); setPs(ctx, psPost, IntPtr.Zero, 0);

        var pcb = new PostCB
        {
            view = new V4(scale, outH, ox, oy),
            size = new V4(outW, f.outlineW, f.shadowAlpha, f.shadowScale),
            outline = f.outline,
            shadow = new V4(f.shadowX, f.shadowY, 0, 0)
        };
        upd(ctx, cbPost, 0, IntPtr.Zero, &pcb, 0, 0);
        IntPtr pCb = cbPost, lSrv = lb.colSrv, s1 = smpClamp;
        setSmp(ctx, 0, 1, &s1);
        setPsCb(ctx, 0, 1, &pCb); setSrv(ctx, 0, 1, &lSrv);
        draw(ctx, 3, 0);

        // Clean up SRV binding so lb.colRtv stays hazard-free and SDF cat pipeline stays untouched
        setSrv(ctx, 0, 1, &nullSrv);
    }

    public void Dispose()
    {
        foreach (var l in layers) FreeLayer(l); layers.Clear();
        Rel(ref texBody);
        for (int i = 0; i < 6; i++) Rel(ref texHead[i]);
        for (int i = 0; i < 5; i++) Rel(ref texFace[i]);
        for (int i = 0; i < 3; i++) { Rel(ref vb[i]); Rel(ref ib[i]); }
        Rel(ref smpClamp); Rel(ref smpWrap); Rel(ref bsPremul); Rel(ref dsOpaque); Rel(ref rs);
        Rel(ref cbPost); Rel(ref cbBones); Rel(ref cbMesh);
        Rel(ref il); Rel(ref psPost); Rel(ref vsPost); Rel(ref psMesh); Rel(ref vsMesh);
    }
}
