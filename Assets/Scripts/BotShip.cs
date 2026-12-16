using UnityEngine;

public class BotShip : MonoBehaviour
{
    public enum AIState { AIM, REPOSITION }

    [Header("Movement")]
    public float moveSpeed = 13f;
    public float rotationSpeed = 60f;

    [Header("Combat")]
    public GameObject torpedoPrefab;
    public Transform torpedoSpawnPoint;

    [Header("HP")]
    public float maxHP = 7f;
    public HealthBar healthBar;

    [Header("Level 3 Visual")]
    public GameObject piratShipModel;

    [Header("Level 6 Visual")]
    public GameObject boatModel;

    [Header("Level 8 Visual")]
    public GameObject stoneShipModel;   // StoneShipVisual.prefab (rock ship with lianas, bow +Z, L8 materials)

    [Header("Variant")]
    [HideInInspector] public bool spawnAsPurple; // set by GameManager right after Instantiate (Level 5 split)
    [HideInInspector] public bool spawnAsBoat;   // set by GameManager right after Instantiate (Level 6 pillar)
    public bool IsPurple => spawnAsPurple;
    public bool IsBoat   => spawnAsBoat;
    public const float BoatYawFix = 180f;        // DreadholdBoat.fbx imports bow -Z; turn it to face +Z

    private const float FiringArc = 10f; // fire only when player is within this bow cone

    private float minPlayerDist;   // set in Start() based on ship size
    private float shipHullRadius;  // half hull length, used for collision checks
    public  float HullRadius => shipHullRadius > 0f ? shipHullRadius : 6f;
    private bool  solidHull;       // L8 stone ship: the player can't shove it — it blocks like an island

    private float currentHP;
    private float torpedoDamage;
    private float currentFireDelay;
    private AIState state = AIState.AIM;
    private Transform player;
    private float nextFireTime;
    private float postFireDist;
    private Quaternion postFireTarget;
    private IslandData[] islands;
    private bool defeated;
    private float jammedUntil;     // Kraken ship ink: no firing before this time
    private GameObject inkStains;  // ink on the hull while jammed (built on the first hit)

    void Start()
    {
        int level    = GameManager.Instance != null ? GameManager.Instance.PlayingLevel : 1;
        bool isPurple = spawnAsPurple;
        bool isBoat   = !isPurple && spawnAsBoat;
        bool special  = isPurple || isBoat;
        bool isBlack  = !special && level == 4;
        bool isPirat  = !special && level == 3;
        bool isRed    = !special && (level == 1 || level == 2 || level == 5);
        bool isStone  = !special && level == 8;

        ShipStats stats = isPurple ? ShipData.Purple
                        : isBoat   ? ShipData.Boat
                        : isBlack  ? ShipData.Black
                        : isPirat  ? ShipData.Pirate
                        : isRed    ? ShipData.Red
                        : isStone  ? ShipData.Stone
                                   : ShipData.Blue;
        moveSpeed        = stats.speed;
        maxHP            = stats.hp;
        torpedoDamage    = stats.torpedoDamage;
        currentFireDelay = stats.fireDelay;
        currentHP        = maxHP;
        if (special) healthBar = null; // purple ships / L6 boats don't drive the HUD bot HP bar
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);

        // Collision radii depend on hull size (black / boat 2/3 size, purple 1/2 size)
        bool twoThirds = isBlack || isBoat;
        shipHullRadius = isPurple ? 3f  : (twoThirds ? 4f  : 6f);   // half hull length
        minPlayerDist  = isPurple ? 13f : (twoThirds ? 14f : 18f);  // self + player half-lengths + buffer
        if (isStone)
        {
            shipHullRadius = 6f * ShipData.Stone.size;   // 1.15× hull
            minPlayerDist  = 18f + shipHullRadius - 6f;
            solidHull      = true;
        }

        GameObject playerGO = GameObject.FindWithTag("Player");
        if (playerGO != null) player = playerGO.transform;

        nextFireTime = Time.time + currentFireDelay;
        islands = FindObjectsByType<IslandData>(FindObjectsSortMode.None);

        if (isBoat)       ApplyBoatVisual();
        else if (isStone) { ApplyStoneShipVisual(); gameObject.AddComponent<StatueHealBeam>(); gameObject.AddComponent<StoneNetLauncher>(); }
        else              ApplyBotShipVisual(isBlack, isPirat, isRed, isPurple);
    }

    // Level 8: a ship of rough stone overgrown with moss and lianas, 1.15× the normal size
    void ApplyStoneShipVisual()
    {
        float s = ShipData.Stone.size;
        transform.localScale = new Vector3(s, s, s);
        if (stoneShipModel == null)
        {
            ApplyColorShipVisual(new Color(0.45f, 0.43f, 0.40f));
            return;
        }
        // The prefab root is already turned bow +Z (Build All applies the import yaw fix inside it)
        AttachModel(stoneShipModel, Vector3.zero, "StoneShipVisual", centerXZ: true);
    }

    void ApplyBoatVisual()
    {
        // Same 2/3 footprint as the black ship (hull 8 units), Blender gunboat model on top
        float s = ShipData.Boat.size;
        transform.localScale = new Vector3(s, s, s);
        if (boatModel == null)
        {
            ApplyColorShipVisual(new Color(0.35f, 0.12f, 0.10f));
            return;
        }
        // Keep the FBX root's import rotation (axis fix for the single-mesh Blender model), then turn it
        // 180° about Y: the imported boat's bow points -Z, but BotShip moves along +Z (transform.forward)
        var rot = Quaternion.Euler(0f, BoatYawFix, 0f) * boatModel.transform.localRotation;
        AttachModel(boatModel, rot.eulerAngles, "BoatVisual", centerXZ: true);
    }

    void ApplyBotShipVisual(bool isBlack, bool isPirat, bool isRed, bool isPurple)
    {
        if (isPurple)
            ApplyPurpleShipVisual();
        else if (isBlack)
            ApplyBlackShipVisual();
        else if (isPirat)
            ApplyPiratShipVisual();
        else if (isRed)
            ApplyColorShipVisual(new Color(0.70f, 0.10f, 0.10f));
        else
            ApplyColorShipVisual(new Color(0.30f, 0.40f, 0.70f));
    }

    void ApplyColorShipVisual(Color color)
    {
        var hull  = transform.Find("Hull");
        var cabin = transform.Find("Cabin");
        if (hull  != null) { var mr = hull.GetComponent<MeshRenderer>();  if (mr != null) mr.material.SetColor("_BaseColor", color); }
        if (cabin != null) { var mr = cabin.GetComponent<MeshRenderer>(); if (mr != null) mr.material.SetColor("_BaseColor", color); }
    }

    void ApplyBlackShipVisual()
    {
        // Scale the entire ship down by 1/1.5 so it is 1.5× smaller than the blue ship
        float s = 2f / 3f;
        transform.localScale = new Vector3(s, s, s);

        Color blackColor = new Color(0.1f, 0.1f, 0.1f);
        var hull  = transform.Find("Hull");
        var cabin = transform.Find("Cabin");
        if (hull  != null) { var mr = hull.GetComponent<MeshRenderer>();  if (mr != null) mr.material.SetColor("_BaseColor", blackColor); }
        if (cabin != null) { var mr = cabin.GetComponent<MeshRenderer>(); if (mr != null) mr.material.SetColor("_BaseColor", blackColor); }
    }

    void ApplyPurpleShipVisual()
    {
        // Half-size ship (size = 0.5 in ShipData) painted purple
        float s = ShipData.Purple.size;
        transform.localScale = new Vector3(s, s, s);
        ApplyColorShipVisual(new Color(0.50f, 0.15f, 0.70f));
    }

    void ApplyPiratShipVisual()
    {
        if (piratShipModel == null) return;
        // Blender Z-up → Unity Y-up, bow toward +Z
        AttachModel(piratShipModel, new Vector3(-90f, 270f, 0f), "PiratShipVisual");
    }

    // Hides the box hull/cabin (the Hull BoxCollider stays for torpedo hits) and attaches a model
    // as a child, scaled so its longest XZ axis matches the box hull length (12 local units) and
    // resting on the hull's base. Measured in this ship's local space, so the ship's own rotation
    // and scale don't distort the fit.
    void AttachModel(GameObject prefab, Vector3 localEuler, string modelName, bool centerXZ = false)
    {
        var hull  = transform.Find("Hull");
        var cabin = transform.Find("Cabin");
        if (hull  != null) { var mr = hull.GetComponent<MeshRenderer>();  if (mr) mr.enabled = false; }
        if (cabin != null) { var mr = cabin.GetComponent<MeshRenderer>(); if (mr) mr.enabled = false; }

        var model = Instantiate(prefab, transform);
        model.name = modelName;
        model.transform.localPosition    = Vector3.zero;
        model.transform.localEulerAngles = localEuler;
        model.transform.localScale       = Vector3.one;

        Bounds lb = new Bounds();
        bool hasMesh = false;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var b = mf.sharedMesh.bounds;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var wc = mf.transform.TransformPoint(
                    b.center + Vector3.Scale(b.extents, new Vector3(sx, sy, sz)));
                var lc = transform.InverseTransformPoint(wc);
                if (!hasMesh) { lb = new Bounds(lc, Vector3.zero); hasMesh = true; }
                else lb.Encapsulate(lc);
            }
        }

        float longest = Mathf.Max(lb.size.x, lb.size.z);
        float s = (hasMesh && longest > 0.0001f) ? 12f / longest : 1f;
        model.transform.localScale    = new Vector3(s, s, s);
        model.transform.localPosition = centerXZ
            ? new Vector3(-lb.center.x * s, -lb.min.y * s, -lb.center.z * s)
            : new Vector3(0f, -lb.min.y * s, 0f);

        foreach (var col in model.GetComponentsInChildren<Collider>())
            Destroy(col);
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
        if (inkStains != null && inkStains.activeSelf && !IsJammed) inkStains.SetActive(false);
        if (player == null) return;

        ExecuteState();
        ClampToBounds();
    }

    void ExecuteState()
    {
        switch (state)
        {
            case AIState.AIM:
                // Turn bow onto the player and close in — but never inside MinPlayerDist.
                RotateToward(player.position);
                MoveForwardClamped();
                if (Time.time >= nextFireTime && !IsJammed && PlayerInFiringArc())
                {
                    FireTorpedo();
                    BeginReposition();
                }
                break;

            case AIState.REPOSITION:
                // Post-fire: hold the peel-off heading and drive 2 hull lengths forward.
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, postFireTarget, rotationSpeed * Time.deltaTime);
                postFireDist -= MoveForwardClamped();
                if (postFireDist <= 0f) state = AIState.AIM;
                break;
        }
    }

    bool PlayerInFiringArc()
    {
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.01f) return false;
        return Vector3.Angle(transform.forward, toPlayer) <= FiringArc;
    }

    void BeginReposition()
    {
        // "Turn a bit": peel off roughly perpendicular to the player (random side, small jitter)
        // so the bot circles the player rather than charging straight in.
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward;
        float side = Random.value > 0.5f ? 1f : -1f;
        Vector3 tangent = new Vector3(-toPlayer.z, 0f, toPlayer.x) * side;
        Vector3 peelDir = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * tangent;
        postFireTarget = Quaternion.LookRotation(peelDir);
        postFireDist = 24f; // 2 blue hull lengths
        state = AIState.REPOSITION;
    }

    // Steps forward, but never lets the bot cross inside MinPlayerDist of the player —
    // a step that would penetrate is projected onto the 18-unit ring (the bot slides / circles).
    // Returns the distance actually travelled this frame.
    float MoveForwardClamped()
    {
        Vector3 start = transform.position;
        Vector3 desired = start + transform.forward * moveSpeed * Time.deltaTime;
        desired.y = 0f;

        Vector3 p = new Vector3(player.position.x, 0f, player.position.z);
        if (solidHull)
        {
            // Stone ship: never teleported out to the ring when the player rams in. Inside the ring a step
            // that would bring it closer is turned into a slide around the player at the current distance
            // (never closer, never pushed out), so the bot keeps circling instead of freezing in REPOSITION.
            float dNew   = Vector3.Distance(desired, p);
            float dStart = Vector3.Distance(new Vector3(start.x, 0f, start.z), p);
            if (dNew < minPlayerDist && dNew <= dStart)
            {
                Vector3 dir = desired - p;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) return 0f;
                desired = p + dir.normalized * dStart;
            }
        }
        else if (Vector3.Distance(desired, p) < minPlayerDist)
        {
            Vector3 dir = desired - p;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = start - p;
            desired = p + dir.normalized * minPlayerDist;
        }

        transform.position = desired;
        return Vector3.Distance(start, transform.position);
    }

    void RotateToward(Vector3 targetPos)
    {
        Vector3 dir = (targetPos - transform.position);
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, targetRot,
            rotationSpeed * Time.deltaTime);
    }

    void ClampToBounds()
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, -95f, 95f);
        pos.z = Mathf.Clamp(pos.z, -95f, 95f);
        pos.y = 0f;
        transform.position = pos;
        transform.position = PushOutOfIslands(transform.position);
        // The stone ship never yields to the player: PlayerShip resolves the contact on its side
        // (stops the player at the hull and charges the crash), exactly like running into an island.
        if (!solidHull)
            transform.position = PushOutOfShip(transform.position, player);
    }

    Vector3 PushOutOfShip(Vector3 pos, Transform other)
    {
        if (other == null) return pos;
        float combinedRadius = shipHullRadius + 6f; // self hull half-length + player hull half-length
        float dx = pos.x - other.position.x;
        float dz = pos.z - other.position.z;
        float distSq = dx * dx + dz * dz;
        if (distSq < combinedRadius * combinedRadius && distSq > 0.0001f)
        {
            float dist = Mathf.Sqrt(distSq);
            pos.x += dx / dist * (combinedRadius - dist);
            pos.z += dz / dist * (combinedRadius - dist);
        }
        return pos;
    }

    Vector3 PushOutOfIslands(Vector3 pos)
    {
        foreach (var island in islands)
        {
            if (island == null) continue;
            float dx = pos.x - island.transform.position.x;
            float dz = pos.z - island.transform.position.z;
            float distSq = dx * dx + dz * dz;
            float minDist = island.radius + shipHullRadius;
            if (distSq < minDist * minDist && distSq > 0.0001f)
            {
                float dist = Mathf.Sqrt(distSq);
                pos.x += dx / dist * (minDist - dist);
                pos.z += dz / dist * (minDist - dist);
            }
        }
        return pos;
    }

    void FireTorpedo()
    {
        if (torpedoPrefab == null || torpedoSpawnPoint == null) return;

        // Aim at the player — only reachable when the player is within the bow arc.
        Vector3 aimDir = player.position - torpedoSpawnPoint.position;
        aimDir.y = 0f;
        if (aimDir.sqrMagnitude < 0.01f) return;
        Quaternion aimRot = Quaternion.LookRotation(aimDir.normalized);

        GameObject t = Instantiate(torpedoPrefab, torpedoSpawnPoint.position, aimRot);
        Torpedo torpedo = t.GetComponent<Torpedo>();
        if (torpedo != null) { torpedo.isPlayerTorpedo = false; torpedo.damage = torpedoDamage; }
        SoundManager.PlayAt("torpedo_fire", transform.position, 0.6f, 0.05f, 0.9f);

        nextFireTime = Time.time + Random.Range(currentFireDelay * 0.8f, currentFireDelay * 1.2f);
    }

    public bool IsJammed => Time.time < jammedUntil;

    // Hit by the Kraken ship's ink: can't fire for `seconds` (a new hit restarts the timer, it doesn't stack)
    public void JamGuns(float seconds)
    {
        if (defeated) return;
        jammedUntil = Time.time + seconds;
        if (inkStains == null)
        {
            var hull = transform.Find("Hull")?.GetComponent<MeshRenderer>();
            inkStains = InkShot.BuildShipStains(transform, hull != null ? hull.sharedMaterial : null);
        }
        inkStains.SetActive(true);
    }

    public float CurrentHP  => currentHP;
    public bool  IsDefeated => defeated;

    // L8: the stone head's eye beam mends the stone ship (never above max HP)
    public void Heal(float amount)
    {
        if (defeated || currentHP <= 0f) return;
        currentHP = Mathf.Min(maxHP, currentHP + amount);
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);
    }

    public void TakeDamage(float amount)
    {
        currentHP -= amount;
        currentHP = Mathf.Max(0f, currentHP);
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);
        if (currentHP <= 0f && !defeated && GameManager.Instance != null)
        {
            defeated = true;
            SoundManager.PlayAt("big_explosion", transform.position, 1f);
            SoundManager.PlayAt("ship_sink", transform.position, 0.8f);
            GameManager.Instance.BotDefeated(this);
        }
    }
}
