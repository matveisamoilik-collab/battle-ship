using System.Collections.Generic;
using UnityEngine;

// Builds the Kraken ship at runtime: a dark royal warship with gold trim, a throne on the stern where a
// small crowned Kraken King sits, a gold trident on the bow and eight waving tentacles (KrakenTentacles).
// Colours follow the Level 7 Kraken King. Everything is generated in code — no model or texture assets.
// Ship-local axes: +Z = bow, hull spans z ≈ -6 … 6.4. The hull and throne stay below y ≈ 5.9, so the
// chase camera can still see over them.
public static class KrakenShipVisual
{
    static readonly Color HullColor   = new Color(0.13f, 0.08f, 0.19f);
    static readonly Color DeckColor   = new Color(0.22f, 0.15f, 0.20f);
    static readonly Color RockColor   = new Color(0.30f, 0.33f, 0.36f);
    static readonly Color GoldColor   = new Color(0.95f, 0.72f, 0.15f);
    static readonly Color SkinColor   = new Color(0.55f, 0.11f, 0.25f);
    static readonly Color BellyColor  = new Color(0.88f, 0.50f, 0.48f);
    static readonly Color CarpetColor = new Color(0.60f, 0.06f, 0.14f);
    static readonly Color GemColor    = new Color(0.10f, 0.80f, 0.75f);
    static readonly Color EyeColor    = new Color(1.00f, 0.82f, 0.10f);
    static readonly Color PupilColor  = new Color(0.03f, 0.03f, 0.03f);

    // Right half of the deck outline, stern → bow: (z, half-beam)
    static readonly Vector2[] Outline =
    {
        new Vector2(-6.0f, 1.90f),
        new Vector2(-3.0f, 2.25f),
        new Vector2( 2.4f, 2.15f),
        new Vector2( 4.6f, 1.45f),
        new Vector2( 5.8f, 0.60f),
        new Vector2( 6.4f, 0.00f),
    };
    const float KeelY      = -0.4f;
    const float KeelNarrow = 0.7f;
    const float KeelTipZ   = 6.0f;   // must stay ahead of the last-but-one outline point, or the bow folds
    const float CastleTop  = 2.75f;   // raised stern deck that carries the throne

    static float DeckY(float z) => 1.7f + 0.5f * Mathf.Pow(Mathf.InverseLerp(-1f, 6.4f, z), 2f); // the bow sweeps up

    public static GameObject Build(Transform shipRoot, Material template)
    {
        var rootGO = new GameObject("KrakenShipVisual");
        Transform root = rootGO.transform;
        root.SetParent(shipRoot, false);

        Material hullM   = ModernShipVisual.Mat(template, HullColor,   0.35f, 0.55f);
        Material deckM   = ModernShipVisual.Mat(template, DeckColor,   0.0f,  0.2f);
        Material rockM   = ModernShipVisual.Mat(template, RockColor,   0.1f,  0.25f);
        Material goldM   = Glow(template, GoldColor, 0.6f, 0.6f, 0.25f);
        Material skinM   = ModernShipVisual.Mat(template, SkinColor,   0.0f,  0.5f);
        Material bellyM  = ModernShipVisual.Mat(template, BellyColor,  0.0f,  0.4f);
        Material carpetM = ModernShipVisual.Mat(template, CarpetColor, 0.0f,  0.1f);
        Material gemM    = Glow(template, GemColor, 0.0f, 0.9f, 1.2f);
        Material eyeM    = Glow(template, EyeColor, 0.0f, 0.8f, 0.8f);
        Material pupilM  = ModernShipVisual.Mat(template, PupilColor,  0.0f,  0.9f);

        // One mesh per material keeps the draw calls low on mobile
        var hull   = new ModernShipVisual.MeshBuilder();
        var deck   = new ModernShipVisual.MeshBuilder();
        var gold   = new ModernShipVisual.MeshBuilder();
        var rock   = new ModernShipVisual.MeshBuilder();
        var carpet = new ModernShipVisual.MeshBuilder();

        BuildHull(hull, deck, gold);
        BuildDeck(root, hull, gold, carpet, gemM);
        BuildThrone(root, rock, gold, skinM, bellyM, gemM, eyeM, pupilM);

        ModernShipVisual.MeshObject(root, "HullMesh", hull.ToMesh(),   hullM);
        ModernShipVisual.MeshObject(root, "Deck",     deck.ToMesh(),   deckM);
        ModernShipVisual.MeshObject(root, "Gold",     gold.ToMesh(),   goldM);
        ModernShipVisual.MeshObject(root, "Throne",   rock.ToMesh(),   rockM);
        ModernShipVisual.MeshObject(root, "Carpet",   carpet.ToMesh(), carpetM);

        var arms = new GameObject("Tentacles", typeof(MeshFilter), typeof(MeshRenderer));
        arms.transform.SetParent(root, false);
        arms.AddComponent<KrakenTentacles>().Init(skinM, bellyM);
        return rootGO;
    }

    // Emissive material. The _EMISSION shader variant is always in the build (saved L6_* / L7_* materials use it).
    static Material Glow(Material template, Color c, float metallic, float smoothness, float strength)
    {
        var m = ModernShipVisual.Mat(template, c, metallic, smoothness);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetColor("_EmissionColor", c * strength);
        return m;
    }

    static void BuildHull(ModernShipVisual.MeshBuilder hull, ModernShipVisual.MeshBuilder deck, ModernShipVisual.MeshBuilder gold)
    {
        int n = Outline.Length;
        var dR = new Vector3[n];
        var kR = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float z = Outline[i].x, w = Outline[i].y;
            dR[i] = new Vector3(w, DeckY(z), z);
            kR[i] = new Vector3(w * KeelNarrow, KeelY, i == n - 1 ? KeelTipZ : z);
        }
        for (int i = 0; i < n - 1; i++)
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 d0 = Side(dR[i], s), d1 = Side(dR[i + 1], s), k0 = Side(kR[i], s), k1 = Side(kR[i + 1], s);
            hull.Quad(d0, d1, k1, k0, Vector3.right * s);
            // Gold deck rail and a thinner stripe lower on the hull
            Tube(gold, d0 + Vector3.up * 0.1f, d1 + Vector3.up * 0.1f, 0.12f, 0.12f, 6);
            Tube(gold, Vector3.Lerp(k0, d0, 0.62f), Vector3.Lerp(k1, d1, 0.62f), 0.07f, 0.07f, 5);
        }
        hull.Quad(dR[0], Side(dR[0], -1), Side(kR[0], -1), kR[0], Vector3.back);
        hull.Fan(ModernShipVisual.Ring(kR), Vector3.down);
        // Deck in strips (not a fan), so it follows DeckY and the carpet stays on top of it
        for (int i = 0; i < n - 1; i++)
            deck.Quad(dR[i], dR[i + 1], Side(dR[i + 1], -1), Side(dR[i], -1), Vector3.up);

        // Gold frame across the stern
        Tube(gold, Side(dR[0], -1) + Vector3.up * 0.1f, dR[0] + Vector3.up * 0.1f, 0.12f, 0.12f, 6);
        Tube(gold, Vector3.Lerp(Side(kR[0], -1), Side(dR[0], -1), 0.62f), Vector3.Lerp(kR[0], dR[0], 0.62f), 0.07f, 0.07f, 5);
    }

    static void BuildDeck(Transform root, ModernShipVisual.MeshBuilder hull, ModernShipVisual.MeshBuilder gold,
                          ModernShipVisual.MeshBuilder carpet, Material gemM)
    {
        // Raised stern deck with gold edges, steps and a red carpet that runs down to the gun
        const float cz = -4.2f, halfW = 1.75f, halfL = 1.65f;
        Box(hull, new Vector3(0f, (1.6f + CastleTop) * 0.5f, cz), new Vector3(halfW * 2f, CastleTop - 1.6f, halfL * 2f));
        Vector3 C(float x, float z) => new Vector3(x * halfW, CastleTop, cz + z * halfL);
        Tube(gold, C(-1, -1), C( 1, -1), 0.09f, 0.09f, 6);
        Tube(gold, C(-1,  1), C( 1,  1), 0.09f, 0.09f, 6);
        Tube(gold, C(-1, -1), C(-1,  1), 0.09f, 0.09f, 6);
        Tube(gold, C( 1, -1), C( 1,  1), 0.09f, 0.09f, 6);
        Box(hull,   new Vector3(0f, 2.05f, -2.30f), new Vector3(1.5f, 0.70f, 0.5f));
        Box(hull,   new Vector3(0f, 1.90f, -1.85f), new Vector3(1.5f, 0.45f, 0.5f));
        Box(carpet, new Vector3(0f, 2.41f, -2.30f), new Vector3(1.0f, 0.04f, 0.5f));
        Box(carpet, new Vector3(0f, 2.14f, -1.85f), new Vector3(1.0f, 0.04f, 0.5f));
        Box(carpet, new Vector3(0f, 1.78f,  0.00f), new Vector3(1.0f, 0.10f, 3.3f));

        // Stern lanterns
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 foot = C(s * 0.94f, -0.94f);
            Tube(gold, foot, foot + Vector3.up * 1.2f, 0.07f, 0.06f, 5);
            Gem(root, foot + Vector3.up * 1.38f, 0.42f, gemM);
            Tube(gold, foot + Vector3.up * 1.55f, foot + Vector3.up * 1.85f, 0.2f, 0f, 6);
        }

        // Glowing portholes between the two gold stripes (Outline segment 1 → 2)
        const float portY = 1.28f;
        for (int i = 0; i < 4; i++)
        {
            float z = Mathf.Lerp(-2.4f, 1.8f, i / 3f);
            float w = Mathf.Lerp(Outline[1].y, Outline[2].y, Mathf.InverseLerp(Outline[1].x, Outline[2].x, z));
            float x = Mathf.Lerp(w * KeelNarrow, w, Mathf.InverseLerp(KeelY, DeckY(z), portY));
            for (int s = -1; s <= 1; s += 2)
                Gem(root, new Vector3(s * x, portY, z), 0.3f, gemM);
        }

        // Twin-barrel bow gun
        float d = DeckY(2.8f);
        Tube(hull, new Vector3(0f, d - 0.1f, 2.8f), new Vector3(0f, d + 0.55f, 2.8f), 0.95f, 0.7f, 10);
        Tube(gold, new Vector3(0f, d + 0.50f, 2.8f), new Vector3(0f, d + 0.62f, 2.8f), 0.74f, 0.66f, 10);
        for (int s = -1; s <= 1; s += 2)
        {
            Tube(gold, new Vector3(s * 0.28f, d + 0.35f, 3.2f), new Vector3(s * 0.28f, d + 0.60f, 4.9f), 0.15f, 0.12f, 8);
            Tube(gold, new Vector3(s * 0.28f, d + 0.58f, 4.75f), new Vector3(s * 0.28f, d + 0.62f, 5.0f), 0.18f, 0.18f, 8);
        }

        // Trident on the bow
        Vector3 tip = new Vector3(0f, 2.55f, 6.75f);
        Vector3 dir = new Vector3(0f, 0.25f, 1f).normalized;
        Tube(gold, new Vector3(0f, 2.1f, 5.2f), tip, 0.11f, 0.11f, 6);
        Tube(gold, tip + Vector3.left * 0.5f, tip + Vector3.right * 0.5f, 0.09f, 0.09f, 6);
        for (int k = -1; k <= 1; k++)
            Tube(gold, tip + Vector3.right * (k * 0.45f), tip + Vector3.right * (k * 0.5f) + dir * (k == 0 ? 1.2f : 0.9f), 0.12f, 0f, 6);
    }

    static void BuildThrone(Transform root, ModernShipVisual.MeshBuilder rock, ModernShipVisual.MeshBuilder gold,
                            Material skinM, Material bellyM, Material gemM, Material eyeM, Material pupilM)
    {
        Vector3 o = new Vector3(0f, CastleTop, -4.35f);

        // Seat, armrests and a backrest low enough for the crown to show above it
        Box(rock, o + new Vector3(0f, 0.30f, 0f),    new Vector3(1.9f, 0.60f, 1.5f));
        Box(gold, o + new Vector3(0f, 0.56f, 0.76f), new Vector3(1.9f, 0.10f, 0.08f));
        for (int s = -1; s <= 1; s += 2)
        {
            Box(rock, o + new Vector3(s * 0.98f, 0.70f, 0f), new Vector3(0.28f, 0.60f, 1.5f));
            Box(gold, o + new Vector3(s * 0.98f, 1.03f, 0f), new Vector3(0.34f, 0.07f, 1.56f));
            Gem(root, o + new Vector3(s * 0.98f, 1.18f, 0.62f), 0.26f, gemM);
            // Backrest corner spire + gold edge
            Tube(rock, o + new Vector3(s * 0.95f, 1.75f, -0.82f), o + new Vector3(s * 1.05f, 2.75f, -0.95f), 0.22f, 0f, 6);
            Tube(gold, o + new Vector3(s * 1.02f, 0.10f, -0.97f), o + new Vector3(s * 1.02f, 1.85f, -0.97f), 0.07f, 0.07f, 5);
        }
        Box(rock, o + new Vector3(0f, 1.00f, -0.82f), new Vector3(2.1f, 1.80f, 0.26f));
        Box(gold, o + new Vector3(0f, 1.93f, -0.82f), new Vector3(2.2f, 0.10f, 0.36f));
        // Crown emblem on the back of the throne, facing the chase camera
        Box(gold, o + new Vector3(0f, 0.80f, -0.98f), new Vector3(1.0f, 0.16f, 0.08f));
        for (int k = -2; k <= 2; k++)
            Tube(gold, o + new Vector3(k * 0.22f, 0.84f, -0.98f),
                 o + new Vector3(k * 0.27f, k % 2 == 0 ? 1.40f : 1.22f, -0.98f), 0.11f, 0f, 4);
        Gem(root, o + new Vector3(0f, 1.62f, -0.98f), 0.24f, gemM);

        // Kraken King: tall mantle, pale belly, glowing eyes, angry brows, arms over the seat
        Vector2[] mantle = // (height, radius)
        {
            new Vector2(0.00f, 0.60f), new Vector2(0.35f, 0.72f), new Vector2(0.80f, 0.76f), new Vector2(1.20f, 0.68f),
            new Vector2(1.55f, 0.52f), new Vector2(1.85f, 0.32f), new Vector2(2.05f, 0.14f), new Vector2(2.12f, 0.00f),
        };
        Vector3 king = o + new Vector3(0f, 0.58f, 0.02f);
        var body = new GameObject("King");
        body.transform.SetParent(root, false);
        body.transform.localPosition = king;
        body.AddComponent<MeshFilter>().sharedMesh       = Lathe(mantle, 16);
        body.AddComponent<MeshRenderer>().sharedMaterial = skinM;
        ModernShipVisual.Part(root, "KingBelly", PrimitiveType.Sphere, king + new Vector3(0f, 0.38f, 0.45f), new Vector3(0.95f, 0.65f, 0.65f), bellyM);

        var arms = new ModernShipVisual.MeshBuilder();
        for (int s = -1; s <= 1; s += 2)
        {
            ModernShipVisual.Part(root, "KingEye",   PrimitiveType.Sphere, king + new Vector3(s * 0.33f, 0.98f, 0.60f), Vector3.one * 0.38f, eyeM);
            ModernShipVisual.Part(root, "KingPupil", PrimitiveType.Sphere, king + new Vector3(s * 0.33f, 0.98f, 0.77f), new Vector3(0.09f, 0.26f, 0.09f), pupilM);
            Tube(arms, king + new Vector3(s * 0.10f, 1.16f, 0.70f), king + new Vector3(s * 0.58f, 1.30f, 0.56f), 0.08f, 0.05f, 6);
            Tube(arms, king + new Vector3(s * 0.25f, 0.12f, 0.50f), king + new Vector3(s * 0.32f, 0.04f, 0.95f), 0.17f, 0.14f, 7);
            Tube(arms, king + new Vector3(s * 0.32f, 0.07f, 0.92f), king + new Vector3(s * 0.40f, -0.55f, 1.10f), 0.14f, 0.03f, 7);
            Tube(arms, king + new Vector3(s * 0.50f, 0.35f, 0.15f), king + new Vector3(s * 1.00f, 0.58f, 0.25f), 0.16f, 0.13f, 7);
            Tube(arms, king + new Vector3(s * 0.98f, 0.58f, 0.23f), king + new Vector3(s * 1.28f, 0.00f, 0.55f), 0.13f, 0.03f, 7);
        }
        ModernShipVisual.MeshObject(root, "KingArms", arms.ToMesh(), skinM);

        // Crown: gold band, seven spikes, gems
        Vector3 crown = king + new Vector3(0f, 1.48f, 0f);
        Tube(gold, crown, crown + Vector3.up * 0.22f, 0.60f, 0.64f, 14);
        const int spikes = 7;
        for (int k = 0; k < spikes; k++)
        {
            float   a  = k * Mathf.PI * 2f / spikes;
            Vector3 r  = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 sp = crown + r * 0.56f + Vector3.up * 0.18f;
            Tube(gold, sp, sp + r * 0.12f + Vector3.up * 0.62f, 0.15f, 0f, 5);
            Gem(root, crown + r * 0.63f + Vector3.up * 0.11f, 0.14f, gemM);
        }
    }

    // ---- geometry helpers --------------------------------------------------------------------

    static Vector3 Side(Vector3 p, int s) => new Vector3(p.x * s, p.y, p.z);

    static void Gem(Transform root, Vector3 pos, float size, Material mat) =>
        ModernShipVisual.Part(root, "Gem", PrimitiveType.Sphere, pos, Vector3.one * size, mat);

    static void Box(ModernShipVisual.MeshBuilder mb, Vector3 centre, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        for (int axis = 0; axis < 3; axis++)
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
            int iu = (axis + 1) % 3, iv = (axis + 2) % 3;
            n[axis] = s * h[axis];
            u[iu]   = h[iu];
            v[iv]   = h[iv];
            mb.Quad(centre + n - u - v, centre + n + u - v, centre + n + u + v, centre + n - u + v, n);
        }
    }

    // Closed cylinder / cone between two points (rb = 0 makes a tip)
    static void Tube(ModernShipVisual.MeshBuilder mb, Vector3 a, Vector3 b, float ra, float rb, int seg)
    {
        Vector3 axis = (b - a).normalized;
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 v = Vector3.Cross(axis, u);
        Vector3 Dir(float k)
        {
            float ang = k * Mathf.PI * 2f / seg;
            return u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
        }
        for (int i = 0; i < seg; i++)
        {
            Vector3 d0 = Dir(i), d1 = Dir((i + 1) % seg), mid = Dir(i + 0.5f);
            mb.Tri(a, a + d0 * ra, a + d1 * ra, -axis);
            if (rb > 0f)
            {
                mb.Quad(a + d0 * ra, a + d1 * ra, b + d1 * rb, b + d0 * rb, mid);
                mb.Tri(b, b + d0 * rb, b + d1 * rb, axis);
            }
            else mb.Tri(a + d0 * ra, a + d1 * ra, b, mid);
        }
    }

    // Smooth surface of revolution around Y
    static Mesh Lathe(Vector2[] profile, int seg)
    {
        var verts = new List<Vector3>();
        var tris  = new List<int>();
        foreach (var p in profile)
            for (int j = 0; j < seg; j++)
            {
                float a = j * Mathf.PI * 2f / seg;
                verts.Add(new Vector3(Mathf.Sin(a) * p.y, p.x, Mathf.Cos(a) * p.y));
            }
        for (int i = 0; i < profile.Length - 1; i++)
        for (int j = 0; j < seg; j++)
        {
            int v0 = i * seg + j, v1 = i * seg + (j + 1) % seg, v2 = v0 + seg, v3 = v1 + seg;
            // cross(v1 - v0, v2 - v0) points outward
            tris.Add(v0); tris.Add(v1); tris.Add(v2);
            tris.Add(v1); tris.Add(v3); tris.Add(v2);
        }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ---- shop card picture -------------------------------------------------------------------

    public static Color CardBackground => HullColor;
    public const float CardAspect = 3f;
    static Texture2D s_card;

    // Crowned kraken with tentacles on the dark hull colour, drawn once and cached
    public static Texture2D CardTexture
    {
        get
        {
            if (s_card != null) return s_card;
            const int H = 160, W = (int)(H * CardAspect);
            var px = new Color[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = HullColor;

            // Paints every pixel whose signed distance is below 0 (1-pixel soft edge).
            // Units: 1 = picture height, x = 0 at the centre, y = 0 at the bottom.
            void Paint(System.Func<Vector2, float> dist, Color c)
            {
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float d = dist(new Vector2((x + 0.5f - W * 0.5f) / H, (y + 0.5f) / H));
                    px[y * W + x] = Color.Lerp(px[y * W + x], c, Mathf.Clamp01(0.5f - d * H));
                }
            }
            float Ellipse(Vector2 p, float cx, float cy, float rx, float ry) =>
                (new Vector2((p.x - cx) / rx, (p.y - cy) / ry).magnitude - 1f) * Mathf.Min(rx, ry);

            // Tentacles: tapering waves on both sides
            for (int k = 0; k < 3; k++)
            {
                float baseY = 0.14f + 0.13f * k, len = 1.30f - 0.16f * k, phase = k * 1.9f;
                float Arm(Vector2 p, float width)
                {
                    float ax = Mathf.Abs(p.x);
                    if (ax > len) return 1f;
                    float t  = ax / len;
                    float cy = baseY + 0.30f * t * t + 0.07f * Mathf.Sin(t * 9f + phase) * t;
                    return (Mathf.Abs(p.y - cy) - width * (1f - t)) * 0.85f;
                }
                Paint(p => Arm(p, 0.075f), SkinColor);
                Paint(p => Arm(p + Vector2.up * 0.02f, 0.025f), BellyColor);
            }

            Paint(p => Ellipse(p, 0f, 0.40f, 0.30f, 0.38f), SkinColor);
            Paint(p => Ellipse(p, 0f, 0.20f, 0.17f, 0.11f), BellyColor);
            foreach (float s in new[] { -1f, 1f })
            {
                Paint(p => Ellipse(p, s * 0.13f, 0.44f, 0.085f, 0.085f), EyeColor);
                Paint(p => Ellipse(p, s * 0.12f, 0.44f, 0.020f, 0.065f), PupilColor);
                // Angry brow
                Paint(p => Mathf.Max(Mathf.Abs(p.x - s * 0.13f) - 0.11f,
                                     Mathf.Abs(p.y - 0.535f - (p.x * s - 0.13f) * 0.35f) - 0.018f), HullColor);
            }

            // Crown: band with a zig-zag top, then gems
            Paint(p =>
            {
                float notch = Mathf.Abs(Mathf.Repeat(p.x / 0.15f + 0.5f, 1f) - 0.5f) * 2f;   // 0 at a spike, 1 between spikes
                return Mathf.Max(Mathf.Abs(p.x) - 0.225f,
                                 Mathf.Max(0.64f - p.y, (p.y - Mathf.Lerp(0.95f, 0.75f, notch)) * 0.4f));
            }, GoldColor);
            for (int k = -1; k <= 1; k++)
            {
                float cx = k * 0.15f;
                Paint(p => Ellipse(p, cx, 0.69f, 0.026f, 0.026f), GemColor);
            }

            s_card = new Texture2D(W, H, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            s_card.SetPixels(px);
            s_card.Apply(false, true);
            return s_card;
        }
    }
}
