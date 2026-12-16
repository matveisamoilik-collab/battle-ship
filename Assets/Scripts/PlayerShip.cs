using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShip : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 20f;
    public float rotationSpeed = 90f;

    [Header("Combat")]
    public GameObject torpedoPrefab;
    public Transform torpedoSpawnPoint;
    public float fireInterval = 2f;
    public GameObject piratShipModel;

    [Header("HP")]
    public float maxHP = 7f;
    public HealthBar healthBar;

    [Header("Mobile Controls")]
    public VirtualJoystick virtualJoystick;
    public FireZone fireZone;

    private float currentHP;
    private float torpedoDamage;
    private float lastFireTime;

    // Kraken ship ink shot (InkShot): E key or the HUD ink button, only for that ship
    private bool      hasInk;
    private float     lastInkTime = -999f;
    private InkButton inkButton;
    private Torpedo   lastTorpedo, lastInk;   // fired from the same point, so they must not hit each other
    public  float     InkCooldownLeft => Mathf.Max(0f, lastInkTime + InkShot.Cooldown - Time.time);

    private IslandData[] islands;
    private BotShip[] enemies;
    private float nextEnemyRefresh;
    private float lastShakeTime = -999f;

    // Island collision damage (Level 5+)
    private const int   IslandCrashDamageFromLevel = 5;
    private const float IslandCrashDamage          = 1f;
    private const float IslandTouchMargin          = 0.5f; // hysteresis so resting against the coast isn't re-counted
    private bool        wasTouchingIsland;
    private const int   ShipCrashDamageLevel = 8;     // only the L8 stone ship hurts on contact
    private const float ShipCrashDamage      = 1f;
    private bool        wasTouchingShip;

    // Level 5 anchor pull — while active, player input is ignored and the ship is dragged to pullTarget
    private bool    isPulled;
    private Vector3 pullTarget;
    private float   pullSpeed;
    public  bool    PullCrashed { get; private set; }

    public void BeginPull(Vector3 target, float speed)
    {
        isPulled    = true;
        pullTarget  = target;
        pullSpeed   = speed;
        PullCrashed = false;
    }

    public void EndPull()
    {
        isPulled    = false;
        PullCrashed = false;
    }

    // Level 7 hooks (BossEncounterController): circular arena clamp, whirlpool drift, knockback
    private bool    hasArena;
    private Vector3 arenaCentre;
    private float   arenaRadius;
    private float   arenaCurrentRadius;   // eases down to arenaRadius when the clamp starts with the ship outside
    private const float ArenaReturnSpeed = 14f;
    private Vector3 externalDrift;
    private Vector3 knockVelocity;
    private float   knockTimeLeft;
    private float   knockDuration;

    public float CurrentHP => currentHP;
    public float MaxHP     => maxHP;

    // Level 8 stone-ship net: movement (and, less, turning) slowed for a while; a new net restarts it
    private float slowUntil;
    private float slowFactor = 1f;
    public bool  IsSlowed        => Time.time < slowUntil;
    public float SpeedMultiplier => IsSlowed ? slowFactor : 1f;
    public float SlowTimeLeft    => Mathf.Max(0f, slowUntil - Time.time);

    public void ApplySlow(float factor, float duration)
    {
        slowFactor = Mathf.Clamp01(factor);
        slowUntil  = Time.time + duration;
    }

    // Keeps the ship centre within radius of centre (XZ), applied after every movement step
    public void SetArenaConstraint(Vector3 centre, float radius)
    {
        Vector3 c = new Vector3(centre.x, 0f, centre.z);
        if (!hasArena)
        {
            // Ship dragged outside (e.g. by the whirlpool): shrink the wall gently instead of snapping
            Vector3 p = transform.position; p.y = 0f;
            arenaCurrentRadius = Mathf.Max(radius, Vector3.Distance(p, c));
        }
        hasArena    = true;
        arenaCentre = c;
        arenaRadius = radius;
    }

    public void ClearArenaConstraint() => hasArena = false;

    // World-space velocity added to the ship every frame (e.g. a whirlpool pull); Vector3.zero clears it
    public void SetExternalDrift(Vector3 velocity)
    {
        velocity.y    = 0f;
        externalDrift = velocity;
    }

    // Pushes the ship `distance` units along dir over `duration` seconds, easing out
    public void ApplyKnockback(Vector3 dir, float distance, float duration = 0.3f)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f || duration <= 0f) return;
        knockDuration = duration;
        knockTimeLeft = duration;
        knockVelocity = dir.normalized * (2f * distance / duration); // linear decay → area = distance
    }

    void Start()
    {
        currentHP = maxHP;
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);
        islands = FindObjectsByType<IslandData>(FindObjectsSortMode.None);
        RefreshEnemyList();
        ApplySelectedShip();
    }

    // Re-scan islands (Level 7: the throne's IslandData appears mid-level)
    public void RefreshIslands()
    {
        islands = FindObjectsByType<IslandData>(FindObjectsSortMode.None);
    }

    void RefreshEnemyList()
    {
        enemies = FindObjectsByType<BotShip>(FindObjectsSortMode.None);
        nextEnemyRefresh = Time.time + 1f;
    }

    void ApplySelectedShip()
    {
        string selected = PlayerPrefs.GetString("SelectedShip", "blue");
        bool yellow     = selected == "yellow";
        bool yellowRed  = selected == "yellowred";
        bool pirat      = selected == "pirat";
        bool white      = selected == "white";
        bool shark      = selected == "shark";
        bool kraken     = selected == KrakenUnlock.ShipId;

        ShipStats stats = kraken    ? ShipData.Kraken
                        : shark     ? ShipData.Shark
                        : pirat     ? ShipData.Pirate
                        : white     ? ShipData.White
                        : yellowRed ? ShipData.YellowRed
                        : yellow    ? ShipData.Yellow
                                    : ShipData.Blue;

        moveSpeed     = stats.speed;
        maxHP         = stats.hp;
        currentHP     = maxHP;
        fireInterval  = stats.fireDelay;
        torpedoDamage = stats.torpedoDamage;

        if (kraken)
        {
            ApplyKrakenShip();
        }
        else if (shark)
        {
            ApplySharkShipVisual();
        }
        else if (pirat)
        {
            ApplyPiratShipVisual();
        }
        else
        {
            Color hullColor  = white     ? Color.white
                             : yellow    ? new Color(1.0f, 0.85f, 0.0f)
                             : yellowRed ? new Color(1.0f, 0.85f, 0.0f)
                                         : new Color(0.30f, 0.40f, 0.70f);
            Color cabinColor = white     ? Color.white
                             : yellowRed ? new Color(0.85f, 0.10f, 0.10f)
                             : yellow    ? new Color(1.0f, 0.85f, 0.0f)
                                         : new Color(0.30f, 0.40f, 0.70f);
            var hull  = transform.Find("Hull")?.GetComponent<MeshRenderer>();
            var cabin = transform.Find("Cabin")?.GetComponent<MeshRenderer>();
            if (hull  != null) hull.material.SetColor("_BaseColor", hullColor);
            if (cabin != null) cabin.material.SetColor("_BaseColor", cabinColor);
        }
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);
    }

    // Modern grey warship with a shark picture, generated in code (ModernShipVisual). The box hull/cabin
    // renderers are hidden but the Hull BoxCollider stays active for torpedo hits.
    void ApplySharkShipVisual()
    {
        ModernShipVisual.Build(transform, HideBoxVisual());
    }

    // Royal Kraken King ship, also generated in code (KrakenShipVisual), plus its ink shot and HUD button
    void ApplyKrakenShip()
    {
        KrakenShipVisual.Build(transform, HideBoxVisual());
        hasInk = true;
        if (fireZone == null) return;
        inkButton = InkButton.Build(this, fireZone.transform.parent);
        fireZone.inkButton = inkButton;
    }

    // Hides the box hull/cabin and returns the hull's material as the template for a code-built ship
    Material HideBoxVisual()
    {
        var hull  = transform.Find("Hull")?.GetComponent<MeshRenderer>();
        var cabin = transform.Find("Cabin")?.GetComponent<MeshRenderer>();
        Material template = hull != null ? hull.sharedMaterial : null;
        if (hull  != null) hull.enabled  = false;
        if (cabin != null) cabin.enabled = false;
        return template;
    }

    void ApplyPiratShipVisual()
    {
        if (piratShipModel == null) return;

        var hull  = transform.Find("Hull");
        var cabin = transform.Find("Cabin");
        if (hull  != null) { var mr = hull.GetComponent<MeshRenderer>();  if (mr) mr.enabled = false; }
        if (cabin != null) { var mr = cabin.GetComponent<MeshRenderer>(); if (mr) mr.enabled = false; }

        var model = Instantiate(piratShipModel, transform);
        model.name = "PiratShipVisual";
        model.transform.localPosition    = Vector3.zero;
        model.transform.localEulerAngles = new Vector3(-90f, 270f, 0f);
        model.transform.localScale       = Vector3.one;

        Bounds wb = new Bounds();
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
                if (!hasMesh) { wb = new Bounds(wc, Vector3.zero); hasMesh = true; }
                else wb.Encapsulate(wc);
            }
        }

        float longest = Mathf.Max(wb.size.x, wb.size.z);
        float s = (hasMesh && longest > 0.0001f) ? 12f / longest : 1f;
        model.transform.localScale    = new Vector3(s, s, s);
        model.transform.localPosition = new Vector3(0f, -wb.min.y * s, 0f);

        foreach (var col in model.GetComponentsInChildren<Collider>())
            Destroy(col);
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        HandleMovement();
        HandleFiring();
    }

    void HandleMovement()
    {
        var kb = Keyboard.current;

        float forward = 0f, turn = 0f;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)   forward += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) forward -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turn   += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  turn   -= 1f;
        }
        if (virtualJoystick != null)
        {
            forward = Mathf.Clamp(forward + virtualJoystick.Direction.y, -1f, 1f);
            turn    = Mathf.Clamp(turn    + virtualJoystick.Direction.x, -1f, 1f);
        }

        if (isPulled)
        {
            Vector3 toTarget = pullTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
                transform.position += toTarget.normalized * pullSpeed * Time.deltaTime;
        }
        else
        {
            float slow = SpeedMultiplier;
            transform.Rotate(Vector3.up, turn * rotationSpeed * (0.5f + 0.5f * slow) * Time.deltaTime);
            transform.position += transform.forward * forward * moveSpeed * slow * Time.deltaTime;
        }

        // Level 7: whirlpool drift + knockback
        transform.position += externalDrift * Time.deltaTime;
        if (knockTimeLeft > 0f)
        {
            float k = knockTimeLeft / knockDuration;
            transform.position += knockVelocity * k * Time.deltaTime;
            knockTimeLeft -= Time.deltaTime;
        }

        // Keep ship inside arena bounds and flat on water
        Vector3 pos = transform.position;
        if (hasArena)
        {
            arenaCurrentRadius = Mathf.MoveTowards(arenaCurrentRadius, arenaRadius, ArenaReturnSpeed * Time.deltaTime);
            Vector3 off = new Vector3(pos.x - arenaCentre.x, 0f, pos.z - arenaCentre.z);
            if (off.sqrMagnitude > arenaCurrentRadius * arenaCurrentRadius)
            {
                off = off.normalized * arenaCurrentRadius;
                pos.x = arenaCentre.x + off.x;
                pos.z = arenaCentre.z + off.z;
            }
        }
        pos.x = Mathf.Clamp(pos.x, -95f, 95f);
        pos.z = Mathf.Clamp(pos.z, -95f, 95f);
        pos.y = 0f;
        transform.position = pos;
        transform.position = PushOutOfIslands(transform.position);
        if (Time.time > nextEnemyRefresh) RefreshEnemyList();
        bool touchingShip = false;
        BotShip hitBot = null;
        foreach (var bot in enemies)
            if (bot != null)
            {
                bool t = false;
                transform.position = PushOutOfShip(transform.position, bot, ref t);
                if (t) { touchingShip = true; hitBot = bot; }
            }

        // Level 8 only: ramming the stone ship costs the PLAYER 1 HP (the stone ship takes nothing),
        // once per new contact, not every frame while the hulls stay pressed together.
        if (touchingShip && !wasTouchingShip && GameManager.Instance != null
            && GameManager.Instance.PlayingLevel == ShipCrashDamageLevel && !GameManager.Instance.IsGameOver)
        {
            Vector3 toMe = transform.position - hitBot.transform.position;
            toMe.y = 0f;
            Vector3 contact = hitBot.transform.position + toMe.normalized * hitBot.HullRadius;
            var hull = transform.Find("Hull")?.GetComponent<MeshRenderer>();
            ShipCrashEffect.Play(contact, toMe,
                torpedoPrefab != null ? torpedoPrefab.GetComponent<Torpedo>()?.explosionPrefab : null,
                hull != null ? hull.sharedMaterial : null);
            TakeDamage(ShipCrashDamage);
        }
        wasTouchingShip = touchingShip;
    }

    void TryShake()
    {
        if (Time.time - lastShakeTime < 0.4f) return;
        lastShakeTime = Time.time;
        GameManager.Instance?.ShakeCamera(0.35f, 1.5f);
    }

    Vector3 PushOutOfShip(Vector3 pos, BotShip bot, ref bool touching)
    {
        if (bot == null) return pos;
        Transform other = bot.transform;
        // 6 (own hull half-length) + the bot's real half-length — the L8 stone ship is 1.15× bigger,
        // so a fixed 12 let the bot hold the gap at 12.9 and the contact was never detected.
        float combinedRadius = 6f + bot.HullRadius;
        float dx = pos.x - other.position.x;
        float dz = pos.z - other.position.z;
        float distSq = dx * dx + dz * dz;
        float touchDist = combinedRadius + IslandTouchMargin;
        if (distSq < touchDist * touchDist) touching = true;
        if (distSq < combinedRadius * combinedRadius && distSq > 0.0001f)
        {
            float dist = Mathf.Sqrt(distSq);
            pos.x += dx / dist * (combinedRadius - dist);
            pos.z += dz / dist * (combinedRadius - dist);
            TryShake();
        }
        return pos;
    }

    Vector3 PushOutOfIslands(Vector3 pos)
    {
        const float shipRadius = 6f; // hull half-length — prevents front/back penetration
        bool touching = false;
        foreach (var island in islands)
        {
            if (island == null || !island.isActiveAndEnabled) continue;   // L7 throne: disabled until risen
            float dx = pos.x - island.transform.position.x;
            float dz = pos.z - island.transform.position.z;
            float distSq = dx * dx + dz * dz;
            float minDist = island.radius + shipRadius;
            float touchDist = minDist + IslandTouchMargin;
            if (distSq < touchDist * touchDist) touching = true;
            if (distSq < minDist * minDist && distSq > 0.0001f)
            {
                float dist = Mathf.Sqrt(distSq);
                pos.x += dx / dist * (minDist - dist);
                pos.z += dz / dist * (minDist - dist);
                TryShake();
                if (isPulled) PullCrashed = true;
            }
        }

        // From Level 5 on, every new island collision (manual or anchor pull) costs HP.
        // Damage fires only on the frame contact begins, not every frame while scraping along the coast.
        if (touching && !wasTouchingIsland)
            SoundManager.Play("island_crash", 0.7f);
        if (touching && !wasTouchingIsland && GameManager.Instance != null
            && GameManager.Instance.PlayingLevel >= IslandCrashDamageFromLevel)
            TakeDamage(IslandCrashDamage);
        wasTouchingIsland = touching;

        return pos;
    }

    void HandleFiring()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) TryFireInk();

        bool mouseOnInk  = mouse != null && inkButton != null && inkButton.Contains(mouse.position.ReadValue());
        bool firePressed = (kb != null && kb.spaceKey.isPressed)
                        || (mouse != null && mouse.leftButton.isPressed && !mouseOnInk)
                        || (fireZone != null && fireZone.IsPressed);

        if (firePressed && Time.time >= lastFireTime + fireInterval)
        {
            FireTorpedo();
            lastFireTime = Time.time;
        }
    }

    void FireTorpedo()
    {
        if (torpedoPrefab == null || torpedoSpawnPoint == null) return;
        GameObject t = Instantiate(torpedoPrefab,
                                   torpedoSpawnPoint.position,
                                   torpedoSpawnPoint.rotation);
        Torpedo torpedo = t.GetComponent<Torpedo>();
        if (torpedo != null) { torpedo.isPlayerTorpedo = true; torpedo.damage = torpedoDamage; }
        lastTorpedo = torpedo;
        IgnoreEachOther(lastTorpedo, lastInk);
        SoundManager.Play("torpedo_fire", 0.8f);
    }

    // Kraken ship only. Returns false while recharging, after game over or with any other ship.
    public bool TryFireInk()
    {
        if (!hasInk || InkCooldownLeft > 0f || torpedoPrefab == null || torpedoSpawnPoint == null) return false;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return false;

        GameObject t = Instantiate(torpedoPrefab, torpedoSpawnPoint.position, torpedoSpawnPoint.rotation);
        Torpedo ink = t.GetComponent<Torpedo>();
        if (ink == null) { Destroy(t); return false; }
        var hull = transform.Find("Hull")?.GetComponent<MeshRenderer>();
        InkShot.Dress(ink, hull != null ? hull.sharedMaterial : null);
        lastInkTime = Time.time;
        lastInk     = ink;
        IgnoreEachOther(lastTorpedo, lastInk);
        SoundManager.Play("splash", 0.8f, 0.05f, 1.6f);
        return true;
    }

    static void IgnoreEachOther(Torpedo a, Torpedo b)
    {
        if (a == null || b == null) return;
        var ca = a.GetComponent<Collider>();
        var cb = b.GetComponent<Collider>();
        if (ca != null && cb != null) Physics.IgnoreCollision(ca, cb);
    }

    public void TakeDamage(float amount)
    {
        // Level 6 finale / Level 7 victory: the level is won, nothing can hurt the player
        if (GameManager.Instance != null && GameManager.Instance.PlayerInvulnerable) return;
        currentHP -= amount;
        currentHP = Mathf.Max(0f, currentHP);
        if (healthBar != null) healthBar.SetHealth(currentHP, maxHP);
        if (currentHP <= 0f && GameManager.Instance != null)
        {
            if (!GameManager.Instance.IsGameOver)
            {
                SoundManager.Play("big_explosion", 1f);
                SoundManager.Play("ship_sink", 0.8f);
            }
            GameManager.Instance.PlayerDefeated();
        }
    }
}
