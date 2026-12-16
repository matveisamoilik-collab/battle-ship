using UnityEngine;

// Level 8: the stone ship's bow cannon shoots a StoneNet every MinInterval–MaxInterval seconds.
// Added at runtime by BotShip to the stone ship (no Build All). The cannon is fixed, so a net is only
// fired when the player is inside the bow arc and in range — when the timer runs out otherwise, the
// shot waits until the bot has turned onto the player. Aim: the player's position after the flight time,
// extrapolated from its measured velocity (LeadFactor), so a ship holding its course is caught; only a
// quick change (brake, reverse, hard turn) right after the shot gets it out from under the net.
public class StoneNetLauncher : MonoBehaviour
{
    public const float MinInterval = 10f;
    public const float MaxInterval = 15f;
    public const float MinRange    = 8f;
    public const float MaxRange    = 45f;
    public const float BowArc      = 40f;    // degrees either side of the bow
    public const float LeadFactor  = 1f;
    public const float NetSpeed    = 40f;    // horizontal units per second → flight time
    public const float MinFlight   = 0.75f;
    public const float MaxFlight   = 1.3f;

    // bow cannon muzzle in the ship's local space (StoneShipVisual: barrel tip at z ≈ 4.8, y ≈ 2.6,
    // after AttachModel's fit to 12 units + lift to the waterline)
    static readonly Vector3 MuzzleLocal = new Vector3(0f, 3.0f, 4.6f);
    const float AimHeight = 2.2f;   // the net is aimed to land at deck height

    BotShip ship;
    PlayerShip player;
    Material template;
    Vector3 lastPlayerPos;
    Vector3 playerVel;
    bool haveLast;

    public float NextFireTime { get; private set; }
    public int   Fired        { get; private set; }
    public StoneNet LastNet   { get; private set; }
    public float LastFireTime { get; private set; } = -1f;
    public Vector3 PlayerVelocity => playerVel;

    void Start()
    {
        ship = GetComponent<BotShip>();
        var pg = GameObject.FindWithTag("Player");
        player = pg != null ? pg.GetComponent<PlayerShip>() : null;
        var hull = transform.Find("Hull");
        var mr = hull != null ? hull.GetComponent<MeshRenderer>() : null;
        template = mr != null ? mr.sharedMaterial : null;
        ScheduleNext();
    }

    void ScheduleNext() => NextFireTime = Time.time + Random.Range(MinInterval, MaxInterval);

    void Update()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        TrackPlayer();

        var gm = GameManager.Instance;
        if (gm != null && (gm.IsGameOver || gm.PlayerInvulnerable)) return;
        if (ship == null || ship.IsDefeated || !ship.enabled || ship.IsJammed) return;
        if (Time.time < NextFireTime) return;
        if (!InBowArc()) return;   // wait for the bot to turn onto the player
        Fire();
    }

    // smoothed player velocity (XZ)
    void TrackPlayer()
    {
        Vector3 p = player.transform.position;
        if (haveLast)
        {
            Vector3 v = (p - lastPlayerPos) / Time.deltaTime;
            v.y = 0f;
            playerVel = Vector3.Lerp(playerVel, v, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }
        lastPlayerPos = p;
        haveLast = true;
    }

    public bool InBowArc()
    {
        Vector3 to = player.transform.position - transform.position; to.y = 0f;
        float d = to.magnitude;
        if (d < MinRange || d > MaxRange) return false;
        return Vector3.Angle(transform.forward, to) <= BowArc;
    }

    public Vector3 MuzzlePosition => transform.TransformPoint(MuzzleLocal);

    // Fires now regardless of the timer (the timer restarts). Public for the smoke test.
    public StoneNet Fire()
    {
        Vector3 from = MuzzlePosition;
        Vector3 p = player.transform.position;
        float dist = new Vector2(p.x - from.x, p.z - from.z).magnitude;
        float flight = Mathf.Clamp(dist / NetSpeed, MinFlight, MaxFlight);
        // lead: iterate once with the flight time to the predicted point
        Vector3 aim = p + playerVel * flight * LeadFactor;
        dist = new Vector2(aim.x - from.x, aim.z - from.z).magnitude;
        flight = Mathf.Clamp(dist / NetSpeed, MinFlight, MaxFlight);
        aim = p + playerVel * flight * LeadFactor;
        aim.y = AimHeight;

        LastNet = StoneNet.Launch(from, aim, flight, player, template);
        Fired++;
        LastFireTime = Time.time;
        ScheduleNext();

        SoundManager.PlayAt("big_explosion", from, 0.45f, 0.05f, 1.5f);
        SoundManager.PlayAt("anchor_throw", from, 0.9f, 0.05f, 1.1f);
        if (GameManager.Instance != null) GameManager.Instance.ShakeCamera(0.15f, 0.25f);
        return LastNet;
    }
}
