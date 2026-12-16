using System.Collections.Generic;
using UnityEngine;

// Level 8: a rope net with stones tied round its rim, shot by the stone ship's bow cannon
// (StoneNetLauncher). It flies ballistically to the point where the player is expected to be, opening
// on the way. No warning marker. On landing it catches the player if the ship is under it: the net is
// draped over the ship and the ship is slowed (PlayerShip.ApplySlow) for SlowDuration seconds, then the
// net slides off and sinks. A miss splashes down and sinks. Everything is built in code (no assets).
public class StoneNet : MonoBehaviour
{
    public const float Radius       = 4f;     // open net radius
    public const float SlowFactor   = 0.4f;   // player speed while caught
    public const float SlowDuration = 3f;
    public const float Gravity      = 20f;
    public const float HullHalfLength = 6f;   // net centre must land within this along the player's hull…
    public const float CatchReach     = 3.8f; // …and within this of the hull axis (plus Radius lengthwise)

    static StoneNet s_onPlayer;   // the net currently draped over the player (a new catch replaces it)

    enum Phase { Flying, Caught, Sinking }
    Phase phase;
    Vector3 start, velocity;
    float t, flightTime;
    PlayerShip target;
    float caughtUntil, sinkTime;
    Transform visual;
    Material template;
    const float DrapeRimY = 0.25f;   // rim height when draped (just above the water)

    public bool Finished { get; private set; }
    public bool Hit      { get; private set; }
    public Vector3 LandingPoint => start + velocity * flightTime + 0.5f * Vector3.down * Gravity * flightTime * flightTime;

    public static StoneNet Launch(Vector3 from, Vector3 to, float flightTime, PlayerShip target, Material template)
    {
        var go = new GameObject("StoneNet");
        var net = go.AddComponent<StoneNet>();
        net.start = from;
        net.flightTime = Mathf.Max(0.2f, flightTime);
        net.velocity = (to - from) / net.flightTime + 0.5f * Vector3.up * Gravity * net.flightTime;
        net.target = target;
        net.template = template;
        net.visual = BuildVisual(go.transform, template, RopeFor(null),
                                 (u, v) => new Vector3(u * Radius, -0.9f * (u * u + v * v), v * Radius),
                                 2f * Radius, 2f * Radius, 0.09f);
        go.transform.position = from;
        go.transform.localScale = Vector3.one * 0.25f;
        return net;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        switch (phase)
        {
            case Phase.Flying:  Fly();   break;
            case Phase.Caught:  Hold();  break;
            case Phase.Sinking: Sink();  break;
        }
    }

    void Fly()
    {
        t += Time.deltaTime;
        float u = Mathf.Min(t, flightTime);
        transform.position = start + velocity * u + 0.5f * Vector3.down * Gravity * u * u;
        // opens during the first half of the flight, spins and wobbles
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (flightTime * 0.5f)));
        transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, open);
        transform.rotation = Quaternion.Euler(Mathf.Sin(t * 7f) * 8f, t * 160f, Mathf.Cos(t * 6f) * 8f);
        if (t >= flightTime) Land();
    }

    void Land()
    {
        bool over = GameManager.Instance != null && GameManager.Instance.IsGameOver;
        if (!over && target != null && Catches(target.transform, transform.position))
        {
            Hit = true;
            phase = Phase.Caught;
            if (s_onPlayer != null && s_onPlayer != this) s_onPlayer.Release();
            s_onPlayer = this;
            target.ApplySlow(SlowFactor, SlowDuration);
            caughtUntil = Time.time + SlowDuration;
            // drape it over the ship: rebuilt in the ship's shape (top on its highest point, rim hanging
            // down to the water) so the ropes keep their thickness and the stones their shape
            Bounds b = LocalBounds(target.transform);
            transform.SetParent(target.transform, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            Destroy(visual.gameObject);
            // footprint capped around the hull: animated meshes (Kraken tentacles) report oversized bounds
            float ax = Mathf.Min(b.extents.x, 4.5f) + 1.0f, az = Mathf.Min(b.extents.z, 7.5f) + 0.6f, top = b.max.y + 0.2f;
            Vector3 c = new Vector3(Mathf.Clamp(b.center.x, -1f, 1f), 0f, Mathf.Clamp(b.center.z, -1.5f, 1.5f));
            visual = BuildVisual(transform, template, RopeFor(target),
                                 (u, v) => new Vector3(c.x + u * ax, top - (top - DrapeRimY) * Mathf.Pow(u * u + v * v, 1.25f), c.z + v * az),
                                 2f * ax, 2f * az, 0.11f);
            SoundManager.PlayAt("anchor_hook", target.transform.position, 0.9f, 0.05f, 0.8f);
            SoundManager.PlayAt("hit_island", target.transform.position, 0.6f, 0.05f, 1.3f);
            if (GameManager.Instance != null) GameManager.Instance.ShakeCamera(0.25f, 0.6f);
        }
        else
        {
            SoundManager.PlayAt("splash", transform.position, 0.8f, 0.05f, 1.1f);
            BeginSink();
        }
    }

    // Is the net centre over the ship? Hull = segment along the ship's forward, ±HullHalfLength
    public static bool Catches(Transform ship, Vector3 netCentre)
    {
        Vector3 d = netCentre - ship.position; d.y = 0f;
        Vector3 fwd = ship.forward; fwd.y = 0f; fwd.Normalize();
        float along = Vector3.Dot(d, fwd);
        float side  = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, fwd)));
        return Mathf.Abs(along) <= HullHalfLength + Radius * 0.6f && side <= CatchReach;
    }

    // Bounds of the ship's visible meshes in its own local space (nets, particles and lines ignored)
    static Bounds LocalBounds(Transform ship)
    {
        bool any = false;
        var b = new Bounds();
        foreach (var mf in ship.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponentInParent<StoneNet>() != null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 l = ship.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(l, Vector3.zero); any = true; }
                else b.Encapsulate(l);
            }
        }
        if (!any) b = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(5f, 2.5f, 12f));
        // ignore anything below the waterline, cap tall masts
        b.SetMinMax(new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.max.x, Mathf.Min(b.max.y, 7f), b.max.z));
        return b;
    }

    void Hold()
    {
        // ropes shiver as the ship strains against them
        float k = 1f + 0.02f * Mathf.Sin(Time.time * 11f);
        transform.localScale = new Vector3(k, 1f, 1f / k);
        if (Time.time >= caughtUntil || target == null) Release();
    }

    void Release()
    {
        if (s_onPlayer == this) s_onPlayer = null;
        transform.SetParent(null, true);
        BeginSink();
    }

    void BeginSink()
    {
        phase = Phase.Sinking;
        sinkTime = 0f;
    }

    void Sink()
    {
        sinkTime += Time.deltaTime;
        transform.position += Vector3.down * (1.5f + sinkTime * 3f) * Time.deltaTime;
        if (sinkTime >= 1.6f)
        {
            Finished = true;
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        Finished = true;
        if (s_onPlayer == this) s_onPlayer = null;
    }

    // ---------------------------------------------------------------------------------------------
    // Visual: rope grid clipped to the unit disc, mapped through shape(u, v) → local position (flight:
    // a shallow dish of Radius; draped: a tent over the ship), rim rope and 8 stones on the rim.
    // Rope thickness and stone size are in local units, so they never stretch with the shape.

    static Material s_ropeLight, s_ropeDark, s_stone;

    // Pale hemp shows up on the sea and on blue / dark / wooden / metal ships; light ships get dark rope
    static Material RopeFor(PlayerShip ship)
    {
        if (ship == null) return s_ropeLight;
        string id = PlayerPrefs.GetString("SelectedShip", "blue");
        return id == "yellow" || id == "yellowred" || id == "white" ? s_ropeDark : s_ropeLight;
    }

    static void EnsureMaterials(Material template)
    {
        if (s_ropeLight != null) return;
        s_ropeLight = ModernShipVisual.Mat(template, new Color(0.86f, 0.76f, 0.52f), 0f, 0.1f);
        s_ropeDark  = ModernShipVisual.Mat(template, new Color(0.30f, 0.20f, 0.10f), 0f, 0.1f);
        s_stone     = ModernShipVisual.Mat(template, new Color(0.42f, 0.40f, 0.37f), 0f, 0.15f);
    }

    static Transform BuildVisual(Transform parent, Material template, Material rope,
                                 System.Func<float, float, Vector3> shape, float sizeX, float sizeZ, float thick)
    {
        EnsureMaterials(template);
        if (rope == null) rope = s_ropeLight;
        var root = new GameObject("NetVisual").transform;
        root.SetParent(parent, false);

        var mb = new ModernShipVisual.MeshBuilder();
        const float spacing = 0.75f, step = 0.4f;   // world units between ropes / per rope segment
        int nx = Mathf.Max(4, Mathf.RoundToInt(sizeX / spacing));
        int nz = Mathf.Max(4, Mathf.RoundToInt(sizeZ / spacing));
        for (int axis = 0; axis < 2; axis++)
        {
            int lines = axis == 0 ? nx : nz;
            float along = axis == 0 ? sizeZ : sizeX;
            for (int l = 0; l < lines; l++)
            {
                float c = -1f + (2f * l + 1f) / lines;            // line position across, unit disc
                float half = Mathf.Sqrt(Mathf.Max(0f, 1f - c * c));
                int n = Mathf.Max(2, Mathf.CeilToInt(half * along / step));
                for (int i = 0; i < n; i++)
                {
                    float a = -half + 2f * half * i / n, b = -half + 2f * half * (i + 1) / n;
                    Vector3 pa = axis == 0 ? shape(c, a) : shape(a, c);
                    Vector3 pb = axis == 0 ? shape(c, b) : shape(b, c);
                    Rope(mb, pa, pb, thick);
                }
            }
        }
        const int rimSeg = 40;
        for (int i = 0; i < rimSeg; i++)
        {
            float a0 = i * Mathf.PI * 2f / rimSeg, a1 = (i + 1) * Mathf.PI * 2f / rimSeg;
            Rope(mb, shape(Mathf.Sin(a0), Mathf.Cos(a0)), shape(Mathf.Sin(a1), Mathf.Cos(a1)), thick * 1.7f);
        }
        var mesh = mb.ToMesh();
        mesh.name = "StoneNet";
        var ropes = new GameObject("Ropes");
        ropes.transform.SetParent(root, false);
        ropes.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = ropes.AddComponent<MeshRenderer>();
        mr.sharedMaterial = rope;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f + 0.2f;
            Vector3 p = shape(Mathf.Sin(a), Mathf.Cos(a)) + Vector3.down * 0.15f;
            var st = ModernShipVisual.Part(root, "Stone" + i, PrimitiveType.Sphere, p,
                                           new Vector3(0.6f, 0.5f, 0.55f) * (0.9f + 0.25f * Mathf.Sin(i * 2.7f)), s_stone,
                                           new Vector3(i * 37f, i * 71f, i * 23f));
            st.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return root;
    }

    // thin square rope between a and b
    static void Rope(ModernShipVisual.MeshBuilder mb, Vector3 a, Vector3 b, float w)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 s = Vector3.Cross(dir, Vector3.up);
        if (s.sqrMagnitude < 1e-4f) s = Vector3.right;
        s = s.normalized * w * 0.5f;
        Vector3 u = Vector3.Cross(s, dir).normalized * w * 0.5f;
        Vector3[] o = { s + u, -s + u, -s - u, s - u };
        for (int i = 0; i < 4; i++)
        {
            Vector3 o0 = o[i], o1 = o[(i + 1) % 4];
            mb.Quad(a + o0, b + o0, b + o1, a + o1, (o0 + o1));
        }
    }
}
