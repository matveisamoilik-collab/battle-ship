using UnityEngine;

// Kraken ship ability: an ink blob that flies like a torpedo (so every torpedo target reacts to it) and
// deals Damage. Enemy ships it hits can't fire for JamSeconds (BotShip.JamGuns); bosses and pillars
// only take the damage. Visuals are built in code — no assets.
public static class InkShot
{
    public const float Cooldown   = 12f;
    public const float Damage     = 1f;
    public const float JamSeconds = 3f;

    static readonly Color InkColor = new Color(0.07f, 0.03f, 0.13f);

    static Material s_ink;
    static Material InkMaterial(Material template)
    {
        if (s_ink == null) s_ink = ModernShipVisual.Mat(template, InkColor, 0f, 0.9f);
        return s_ink;
    }

    // Turns a freshly spawned torpedo into an ink blob
    public static void Dress(Torpedo torpedo, Material template)
    {
        torpedo.isPlayerTorpedo = true;
        torpedo.damage          = Damage;
        torpedo.jamSeconds      = JamSeconds;

        Material ink = InkMaterial(template);
        foreach (var r in torpedo.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
        var trail = torpedo.GetComponent<TrailRenderer>();
        if (trail != null)
        {
            trail.sharedMaterial = ink;
            trail.startWidth     = 0.9f;
        }

        Transform t = torpedo.transform;
        Blob(t, new Vector3( 0f,    0f,     0.1f), new Vector3(1.15f, 1.05f, 1.5f), ink);
        Blob(t, new Vector3( 0.3f,  0.25f, -0.8f), Vector3.one * 0.55f, ink);
        Blob(t, new Vector3(-0.3f, -0.1f,  -1.2f), Vector3.one * 0.42f, ink);
        Blob(t, new Vector3( 0.1f, -0.2f,  -1.7f), Vector3.one * 0.28f, ink);
    }

    // Dark version of the explosion burst
    public static void Burst(GameObject explosionPrefab, Vector3 pos)
    {
        SoundManager.PlayAt("poop_splat", pos, 0.9f, 0.05f, 0.7f);
        if (explosionPrefab == null) return;
        var go = Object.Instantiate(explosionPrefab, pos, Quaternion.identity);
        if (go.TryGetComponent<ParticleSystem>(out var ps))
        {
            var main = ps.main; // the burst is emitted on the first particle update, so this colours all of it
            main.startColor = new ParticleSystem.MinMaxGradient(InkColor, new Color(0.22f, 0.10f, 0.36f));
        }
    }

    // Ink stuck to a jammed enemy ship; hidden until BotShip.JamGuns shows it
    public static GameObject BuildShipStains(Transform ship, Material template)
    {
        var root = new GameObject("InkStains");
        root.transform.SetParent(ship, false);
        Material ink = InkMaterial(template);
        Blob(root.transform, new Vector3( 0f,   1.2f,  4.2f), new Vector3(3.0f, 1.1f, 2.4f), ink);
        Blob(root.transform, new Vector3( 1.9f, 1.0f,  1.5f), new Vector3(1.5f, 1.4f, 2.2f), ink);
        Blob(root.transform, new Vector3(-1.9f, 1.0f, -0.6f), new Vector3(1.5f, 1.3f, 2.6f), ink);
        Blob(root.transform, new Vector3( 0.4f, 2.3f,  1.0f), new Vector3(2.0f, 1.0f, 2.2f), ink);
        Blob(root.transform, new Vector3( 1.2f, 1.1f, -3.6f), new Vector3(2.2f, 1.0f, 1.9f), ink);
        root.SetActive(false);
        return root;
    }

    static void Blob(Transform parent, Vector3 pos, Vector3 scale, Material mat) =>
        ModernShipVisual.Part(parent, "Ink", PrimitiveType.Sphere, pos, scale, mat);
}
