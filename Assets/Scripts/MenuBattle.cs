using System.Collections.Generic;
using UnityEngine;

// Live 3D sea battle behind the main menu (right side of the screen): the blue player ship and the
// red bot ship circle each other at dusk, their deck turrets track each other and lob shells.
// A shell either hits (fireball, smoke, debris, the ship heels over and smokes for a while) or
// misses (water column + ring). Endless, nobody sinks. Built entirely at runtime from primitives;
// re-lights the MainMenu scene (low sun, dusk sky, fog) and re-frames its camera.
// Spawned by MenuStyler.Apply(); uses unscaled time so it runs even if timeScale was left at 0.
public class MenuBattle : MonoBehaviour
{
    static readonly Color BlueHull = new Color(0.30f, 0.40f, 0.70f);   // = PlayerMaterial
    static readonly Color RedHull  = new Color(0.80f, 0.10f, 0.10f);   // = BotMaterial

    static readonly Vector3 Center = new Vector3(10f, 0f, 8f);
    const float Radius   = 9.5f;
    const float AngSpeed = 0.13f;     // rad/s, counter-clockwise seen from above
    const float Flight   = 1.25f;     // shell flight time, s
    const float Arc      = 3.2f;      // shell apex above the straight line, units
    const float HitChance = 0.6f;

    class Ship
    {
        public Transform root, turret, muzzle, deck;
        public float phase;        // orbit angle offset (0 or π)
        public float nextShot;
        public float heel, heelVel;// roll spring from hits
        public float burnUntil, nextSmoke;
    }

    class Fx
    {
        public Transform t;
        public float age, life;
        public Vector3 s0, s1, vel, spin;
        public float gravity;
        public Light light;
        public float lightPeak;
    }

    class Shell
    {
        public Transform t;
        public Vector3 from, to;
        public float age;
        public bool hit;
        public Ship target;
    }

    readonly List<Fx>    fx     = new List<Fx>();
    readonly List<Shell> shells = new List<Shell>();
    Ship blue, red;
    float time;

    Material baseMat;
    Material mDeck, mDark, mWhite, mShell, mFire, mFlash, mSmoke, mDebris, mSplash;

    void Start()
    {
        SetupScene();
        blue = BuildShip("MenuBlueShip", BlueHull, 0f);
        red  = BuildShip("MenuRedShip",  RedHull,  Mathf.PI);
        blue.nextShot = 1.0f;
        red.nextShot  = 2.2f;
        Place(blue, 0f, 0f);
        Place(red,  0f, 0f);
    }

    // ---------------------------------------------------------------- scene

    void SetupScene()
    {
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 5.2f, -28f);
            cam.transform.LookAt(new Vector3(-2f, 2.5f, 6f));
            cam.fieldOfView   = 50f;
            cam.farClipPlane  = 1500f;
            cam.clearFlags    = CameraClearFlags.Skybox;
        }

        Light sun = null;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(11f, -55f, 0f);
            sun.color     = new Color(1f, 0.70f, 0.45f);
            sun.intensity = 1.7f;
        }

        var water = GameObject.Find("Water");
        if (water != null)
        {
            water.transform.localScale = new Vector3(80f, 1f, 80f);
            var r = water.GetComponent<MeshRenderer>();
            if (r != null) baseMat = r.sharedMaterial;
        }
        if (baseMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null) baseMat = new Material(sh);
        }

        var skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            var sky = new Material(skyShader) { hideFlags = HideFlags.DontSave };
            sky.SetInt("_SunDisk", 2);
            sky.SetFloat("_SunSize", 0.06f);
            sky.SetFloat("_SunSizeConvergence", 4f);
            sky.SetFloat("_AtmosphereThickness", 1.6f);
            sky.SetColor("_SkyTint", new Color(0.42f, 0.42f, 0.50f));
            sky.SetColor("_GroundColor", new Color(0.05f, 0.08f, 0.10f));
            sky.SetFloat("_Exposure", 0.8f);
            RenderSettings.skybox = sky;
            if (sun != null) RenderSettings.sun = sun;
        }
        RenderSettings.ambientMode  = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.29f, 0.33f);
        RenderSettings.fog          = true;
        RenderSettings.fogMode      = FogMode.Linear;
        RenderSettings.fogColor     = new Color(0.36f, 0.30f, 0.30f);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance   = 260f;

        mDeck   = Mat(new Color(0.32f, 0.31f, 0.30f), 0.2f);
        mDark   = Mat(new Color(0.12f, 0.12f, 0.13f), 0.4f);
        mWhite  = Mat(new Color(0.85f, 0.84f, 0.80f), 0.3f);
        mShell  = Mat(new Color(1f, 0.85f, 0.5f), 0.5f, new Color(1f, 0.6f, 0.2f) * 4f);
        mFire   = Mat(new Color(1f, 0.45f, 0.1f), 0f, new Color(1f, 0.35f, 0.05f) * 6f);
        mFlash  = Mat(new Color(1f, 0.9f, 0.6f), 0f, new Color(1f, 0.85f, 0.5f) * 8f);
        mSmoke  = Mat(new Color(0.16f, 0.15f, 0.15f), 0f);
        mDebris = Mat(new Color(0.08f, 0.07f, 0.07f), 0.2f);
        mSplash = Mat(new Color(0.85f, 0.92f, 0.95f), 0.6f);
    }

    Material Mat(Color c, float smooth, Color? emission = null)
    {
        var m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Standard"));
        m.hideFlags = HideFlags.DontSave;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic"))   m.SetFloat("_Metallic", 0f);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    // ---------------------------------------------------------------- ships

    Ship BuildShip(string name, Color hullColor, float phase)
    {
        var mHull = Mat(hullColor, 0.35f);
        var s = new Ship { phase = phase, nextSmoke = 0f };
        s.root = new GameObject(name).transform;
        s.root.SetParent(transform, false);

        // hull (same 5 × 12 footprint as the in-game ships, a little slimmer) + pointed bow
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 0.35f, -0.5f), new Vector3(4.2f, 1.1f, 10f), Vector3.zero, mHull);
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 0.35f, 4.5f), new Vector3(2.97f, 1.1f, 2.97f), new Vector3(0f, 45f, 0f), mHull);
        s.deck = Part(PrimitiveType.Cube, s.root, new Vector3(0f, 0.93f, -0.5f), new Vector3(3.8f, 0.08f, 9.4f), Vector3.zero, mDeck);
        // cabin, bridge, mast, funnel
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 1.6f, -2f), new Vector3(2.2f, 1.3f, 3.2f), Vector3.zero, mHull);
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 2.55f, -1.5f), new Vector3(2.6f, 0.6f, 1.6f), Vector3.zero, mWhite);
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 2.62f, -0.68f), new Vector3(2.3f, 0.22f, 0.05f), Vector3.zero, mDark); // windows
        Part(PrimitiveType.Cylinder, s.root, new Vector3(0f, 4.1f, -1.6f), new Vector3(0.12f, 1.3f, 0.12f), Vector3.zero, mDark);
        Part(PrimitiveType.Cube, s.root, new Vector3(0f, 4.6f, -1.6f), new Vector3(1.4f, 0.08f, 0.08f), Vector3.zero, mDark);
        Part(PrimitiveType.Cylinder, s.root, new Vector3(0f, 2.7f, -4.1f), new Vector3(0.8f, 0.8f, 0.8f), new Vector3(-12f, 0f, 0f), mDark);
        // deck turret (yaws toward the enemy) with a barrel
        s.turret = new GameObject("Turret").transform;
        s.turret.SetParent(s.root, false);
        s.turret.localPosition = new Vector3(0f, 1.05f, 2.4f);
        Part(PrimitiveType.Sphere, s.turret, new Vector3(0f, 0.15f, 0f), new Vector3(1.4f, 0.7f, 1.4f), Vector3.zero, mHull);
        Part(PrimitiveType.Cylinder, s.turret, new Vector3(0f, 0.3f, 1.0f), new Vector3(0.22f, 0.8f, 0.22f), new Vector3(80f, 0f, 0f), mDark);
        s.muzzle = new GameObject("Muzzle").transform;
        s.muzzle.SetParent(s.turret, false);
        s.muzzle.localPosition = new Vector3(0f, 0.45f, 1.85f);
        return s;
    }

    static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition    = pos;
        go.transform.localScale       = scale;
        go.transform.localEulerAngles = euler;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go.transform;
    }

    static float RadiusAt(float t) => Radius + Mathf.Sin(t * 0.37f) * 1.6f;

    static Vector3 OrbitPos(Ship s, float t)
    {
        float a = s.phase + t * AngSpeed;
        return Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RadiusAt(t);
    }

    void Place(Ship s, float t, float dt)
    {
        var p = OrbitPos(s, t);
        var ahead = OrbitPos(s, t + 0.2f);
        var dir = ahead - p; dir.y = 0f;
        float bob = Mathf.Sin(t * 1.3f + s.phase * 3f) * 0.12f;
        p.y = bob - 0.1f;

        // heel spring (hit impulse decays back to upright)
        s.heelVel += (-s.heel * 18f - s.heelVel * 3.2f) * dt;
        s.heel    += s.heelVel * dt;

        float roll  = Mathf.Sin(t * 0.9f + s.phase) * 2.5f + s.heel;
        float pitch = Mathf.Sin(t * 1.3f + s.phase * 3f) * 1.4f;
        s.root.position = p;
        s.root.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.forward)
                        * Quaternion.Euler(pitch, 0f, roll);
    }

    // ---------------------------------------------------------------- loop

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        time += dt;

        Place(blue, time, dt);
        Place(red,  time, dt);
        Aim(blue, red);
        Aim(red,  blue);
        TryFire(blue, red);
        TryFire(red,  blue);
        Burn(blue);
        Burn(red);
        UpdateShells(dt);
        UpdateFx(dt);
    }

    static void Aim(Ship s, Ship enemy)
    {
        var to = enemy.root.position - s.turret.position;
        var local = s.root.InverseTransformDirection(to);
        local.y = 0f;
        if (local.sqrMagnitude < 1e-4f) return;
        var want = Quaternion.LookRotation(local);
        s.turret.localRotation = Quaternion.Slerp(s.turret.localRotation, want, 0.15f);
    }

    void TryFire(Ship s, Ship enemy)
    {
        if (time < s.nextShot) return;
        s.nextShot = time + Random.Range(2.0f, 3.2f);

        var from = s.muzzle.position;
        var predicted = OrbitPos(enemy, time + Flight);
        bool hit = Random.value < HitChance;
        Vector3 to;
        if (hit) to = predicted + new Vector3(Random.Range(-1f, 1f), 1.0f, Random.Range(-2.5f, 2.5f));
        else
        {
            var off = Random.insideUnitCircle.normalized * Random.Range(4f, 7f);
            to = predicted + new Vector3(off.x, 0f, off.y);
            to.y = 0f;
        }

        var shell = Part(PrimitiveType.Sphere, transform, from, Vector3.one * 0.32f, Vector3.zero, mShell);
        shell.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shells.Add(new Shell { t = shell, from = from, to = to, hit = hit, target = enemy });

        // muzzle flash + puff, small recoil heel
        Spawn(PrimitiveType.Sphere, mFlash, from, 0.2f, 1.3f, 0.12f, Vector3.zero, 0f, 3f, 6f);
        Spawn(PrimitiveType.Sphere, mSmoke, from, 0.4f, 1.4f, 1.0f, s.muzzle.forward * 1.5f + Vector3.up * 0.8f, 0f);
        s.heelVel += Random.Range(-8f, 8f);
        SoundManager.PlayAt("torpedo_fire", from, 0.15f, 0.1f, 0.75f);
    }

    void UpdateShells(float dt)
    {
        for (int i = shells.Count - 1; i >= 0; i--)
        {
            var sh = shells[i];
            sh.age += dt;
            float k = Mathf.Clamp01(sh.age / Flight);
            sh.t.position = Vector3.Lerp(sh.from, sh.to, k) + Vector3.up * (4f * Arc * k * (1f - k));
            if (k < 1f) continue;

            if (sh.hit) Explode(sh.to, sh.target);
            else        Splash(sh.to);
            Destroy(sh.t.gameObject);
            shells.RemoveAt(i);
        }
    }

    void Explode(Vector3 p, Ship target)
    {
        Spawn(PrimitiveType.Sphere, mFlash, p, 0.4f, 2.4f, 0.22f, Vector3.zero, 0f, 9f, 16f);
        Spawn(PrimitiveType.Sphere, mFire,  p, 0.6f, 3.4f, 0.45f, Vector3.up * 1.2f, 0f);
        for (int i = 0; i < 6; i++)
            Spawn(PrimitiveType.Sphere, mSmoke, p + Random.insideUnitSphere * 0.6f, 0.6f, Random.Range(2f, 3f),
                  Random.Range(1.6f, 2.4f), new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.5f, 2.8f), Random.Range(-0.8f, 0.8f)), 0f);
        for (int i = 0; i < 7; i++)
        {
            var v = Random.insideUnitSphere * 4f; v.y = Random.Range(4f, 8f);
            var f = Spawn(PrimitiveType.Cube, mDebris, p, 0.3f, 0.2f, 1.3f, v, 14f);
            f.spin = Random.insideUnitSphere * 540f;
        }
        if (target != null)
        {
            // heel away from the blast side
            float side = Vector3.Dot(p - target.root.position, target.root.right) >= 0f ? 1f : -1f;
            target.heelVel += side * 55f;
            target.burnUntil = time + 3.5f;
        }
        SoundManager.PlayAt("big_explosion", p, 0.25f, 0.1f, 1.1f);
    }

    void Splash(Vector3 p)
    {
        p.y = 0f;
        for (int i = 0; i < 7; i++)
        {
            var v = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(6f, 10f), Random.Range(-1.2f, 1.2f));
            Spawn(PrimitiveType.Sphere, mSplash, p, Random.Range(0.5f, 0.8f), 0.15f, 1.1f, v, 16f);
        }
        var ring = Spawn(PrimitiveType.Cylinder, mSplash, p + Vector3.up * 0.05f, 0.5f, 4.5f, 0.7f, Vector3.zero, 0f);
        ring.s0 = new Vector3(0.5f, 0.02f, 0.5f);
        ring.s1 = new Vector3(4.5f, 0.02f, 4.5f);
        SoundManager.PlayAt("splash", p, 0.18f, 0.15f);
    }

    // A hit ship trails smoke from its deck for a while.
    void Burn(Ship s)
    {
        if (time > s.burnUntil || time < s.nextSmoke) return;
        s.nextSmoke = time + 0.12f;
        var p = s.deck.position + s.root.forward * Random.Range(-2f, 2f) + Vector3.up * 0.4f;
        Spawn(PrimitiveType.Sphere, Random.value < 0.25f ? mFire : mSmoke, p, 0.4f, 1.8f, 1.4f,
              new Vector3(Random.Range(-0.4f, 0.4f), 2.2f, Random.Range(-0.4f, 0.4f)), 0f);
    }

    // ---------------------------------------------------------------- effects

    Fx Spawn(PrimitiveType type, Material m, Vector3 pos, float size0, float size1, float life,
             Vector3 vel, float gravity, float lightPeak = 0f, float lightRange = 0f)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.rotation = Random.rotation;
        if (type == PrimitiveType.Cylinder) go.transform.rotation = Quaternion.identity;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var f = new Fx
        {
            t = go.transform, life = life, vel = vel, gravity = gravity,
            s0 = Vector3.one * size0, s1 = Vector3.one * size1, lightPeak = lightPeak
        };
        if (lightPeak > 0f)
        {
            f.light = go.AddComponent<Light>();
            f.light.type  = LightType.Point;
            f.light.color = new Color(1f, 0.65f, 0.3f);
            f.light.range = lightRange;
            f.light.intensity = lightPeak;
        }
        go.transform.localScale = f.s0;
        fx.Add(f);
        return f;
    }

    void UpdateFx(float dt)
    {
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            var f = fx[i];
            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f) { Destroy(f.t.gameObject); fx.RemoveAt(i); continue; }

            f.vel += Vector3.down * f.gravity * dt;
            f.t.position += f.vel * dt;
            if (f.spin != Vector3.zero) f.t.Rotate(f.spin * dt, Space.Self);
            // grow toward s1, then shrink away in the last 35 % (opaque "fade")
            float grow = 1f - (1f - k) * (1f - k);
            var s = Vector3.Lerp(f.s0, f.s1, grow);
            if (k > 0.65f) s *= 1f - (k - 0.65f) / 0.35f;
            f.t.localScale = s;
            if (f.light != null) f.light.intensity = f.lightPeak * (1f - k);
            if (f.gravity > 0f && f.t.position.y < -0.5f) f.age = f.life;   // fell back into the sea
        }
    }
}
