using UnityEngine;

// Level 8: while the stone ship is down to HealBelowHP or less, a green beam shoots from one eye of the
// ancient stone head on the jungle island and mends the ship by HealAmount every HealInterval seconds.
// Added at runtime by BotShip to the stone ship — no Build All needed. Materials are clones of the
// ship's hull material (URP Lit) with emission, so nothing new has to be included in the build.
// While healing, the stone head (JungleIsland/StoneHead, a separate model) turns to face the ship and keeps
// tracking it; the beam (and the heal timer) starts once the face is within AimTolerance of the ship.
// After healing the head turns back to its rest heading (facing −Z, the player spawn).
public class StatueHealBeam : MonoBehaviour
{
    public const float HealBelowHP  = 5f;
    public const float HealInterval = 2f;
    public const float HealAmount   = 1f;
    public const float HeadTurnSpeed = 60f;  // degrees per second
    public const float AimTolerance  = 6f;   // the beam fires once the face is this close to the ship

    // Right eye socket of the stone head (island model, see 3d/level8/build_jungle.py: eyes at x ±1.2,
    // y 16.2, face plane z ≈ −7.2 after the import yaw fix); slightly in front of the socket.
    static readonly Vector3 EyeOffset = new Vector3(-1.2f, 16.2f, -7.45f);
    static readonly Color BeamColor = new Color(0.20f, 1.00f, 0.35f);
    const int   BeamPoints = 16;
    const float BeamWidth  = 0.55f;

    BotShip ship;
    Vector3 eyePos;
    Transform head, eye;
    Quaternion headRest;
    float headYaw;      // current turn from the rest heading
    LineRenderer beam;
    Transform eyeGlow;
    bool active;
    bool beamOn;
    float nextHeal;
    float pulse;   // 1 right after a heal, fades to 0

    void Start()
    {
        ship = GetComponent<BotShip>();
        var island = GameObject.Find("JungleIsland");
        eyePos = (island != null ? island.transform.position : Vector3.zero) + EyeOffset;
        head = island != null ? island.transform.Find("StoneHead") : null;
        if (head != null)
        {
            headRest = head.localRotation;
            eye = head.Find("Eye");
        }
        Build();
        SetBeam(false);
    }

    void Build()
    {
        var hull = transform.Find("Hull");
        var hullMr = hull != null ? hull.GetComponent<MeshRenderer>() : null;
        Material template = hullMr != null ? hullMr.sharedMaterial : null;
        var mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = "StatueBeam";
        mat.SetColor("_BaseColor", BeamColor * 0.6f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.10f, 0.95f, 0.25f));   // stays green (brighter clips to white)

        var go = new GameObject("StatueHealBeam");   // not parented: the line is in world space
        beam = go.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = BeamPoints;
        beam.sharedMaterial = mat;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.receiveShadows = false;
        beam.numCapVertices = 4;
        beam.alignment = LineAlignment.View;

        var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        glow.name = "StatueEyeGlow";
        Destroy(glow.GetComponent<Collider>());
        glow.GetComponent<MeshRenderer>().sharedMaterial = mat;
        glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        eyeGlow = glow.transform;
        eyeGlow.position = eyePos;
    }

    void SetBeam(bool on)
    {
        beamOn = on;
        if (beam != null) beam.gameObject.SetActive(on);
        if (eyeGlow != null) eyeGlow.gameObject.SetActive(on);
    }

    void Update()
    {
        bool over = GameManager.Instance != null && GameManager.Instance.IsGameOver;
        bool want = ship != null && !over && !ship.IsDefeated
                    && ship.CurrentHP > 0f && ship.CurrentHP <= HealBelowHP;
        if (want != active)
        {
            active = want;
            if (!want) SetBeam(false);
        }

        TurnHead();
        if (eye != null) eyePos = eye.position;

        // The beam only fires once the head looks at the ship (no head model: fire at once)
        bool aimed = head == null || Mathf.Abs(HeadAimError) <= AimTolerance;
        if (active && !beamOn && aimed)
        {
            SetBeam(true);
            nextHeal = Time.time + HealInterval;
            pulse = 1f;
            SoundManager.PlayAt("thunder", eyePos, 0.35f, 0.05f, 1.8f);
        }
        if (!beamOn) return;

        if (Time.time >= nextHeal)
        {
            nextHeal += HealInterval;
            ship.Heal(HealAmount);
            pulse = 1f;
            SoundManager.PlayAt("coins", transform.position, 0.5f, 0.05f, 0.7f);
        }
        pulse = Mathf.Max(0f, pulse - Time.deltaTime * 2.5f);
        UpdateBeam();
    }

    // World yaw the face points along: the head model looks along the pivot's −Z
    public float HeadYaw
    {
        get
        {
            if (head == null) return 180f;
            Vector3 f = head.rotation * Vector3.back;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }
    }

    // Signed angle from the face direction to the ship (0 = looking straight at it)
    public float HeadAimError
    {
        get
        {
            if (head == null) return 0f;
            Vector3 to = transform.position - head.position;
            return Mathf.DeltaAngle(HeadYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        }
    }

    public bool BeamOn  => beamOn;
    public bool Healing => active;
    public Vector3 EyePosition => eyePos;

    // While healing, the head turns (any angle, shortest way) to face the ship; afterwards back to rest
    void TurnHead()
    {
        if (head == null) return;
        float goal = 0f;
        if (active) goal = headYaw + HeadAimError;
        headYaw = Mathf.MoveTowardsAngle(headYaw, goal, HeadTurnSpeed * Time.deltaTime);
        head.localRotation = Quaternion.Euler(0f, headYaw, 0f) * headRest;
    }

    void UpdateBeam()
    {
        Vector3 target = transform.position + Vector3.up * 2.5f;
        Vector3 dir = target - eyePos;
        Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
        if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
        side.Normalize();
        Vector3 up = Vector3.Cross(side, dir.normalized);

        float t = Time.time;
        for (int i = 0; i < BeamPoints; i++)
        {
            float k = i / (float)(BeamPoints - 1);
            float env = Mathf.Sin(k * Mathf.PI);                 // ends stay pinned to eye and ship
            float w1 = Mathf.Sin(k * 9f - t * 14f) * 0.35f;      // energy ripple running down the beam
            float w2 = Mathf.Sin(k * 5f + t * 9f) * 0.25f;
            beam.SetPosition(i, eyePos + dir * k + (side * w1 + up * w2) * env);
        }
        float flicker = 0.85f + 0.15f * Mathf.Sin(t * 37f);
        float w = BeamWidth * flicker * (1f + 1.2f * pulse);
        beam.startWidth = w * 0.7f;
        beam.endWidth   = w * 1.3f;

        float s = 0.9f + 0.15f * Mathf.Sin(t * 12f) + 0.6f * pulse;
        eyeGlow.position   = eyePos;
        eyeGlow.localScale = new Vector3(s, s, s);
    }

    void OnDestroy()
    {
        if (beam != null) Destroy(beam.gameObject);
        if (eyeGlow != null) Destroy(eyeGlow.gameObject);
    }
}
