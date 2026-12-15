using UnityEngine;

// Level 8: the player's ship rams the stone ship. Built at runtime from existing assets
// (the torpedo's ExplosionEffect + primitive debris), so no Build All is needed.
public static class ShipCrashEffect
{
    static readonly Color SparkA = new Color(1.00f, 0.80f, 0.35f);
    static readonly Color SparkB = new Color(0.55f, 0.50f, 0.45f);
    static Material s_stoneMat, s_woodMat;

    public static void Play(Vector3 contact, Vector3 awayFromStone, GameObject explosionPrefab, Material template)
    {
        contact.y = 1.6f;
        awayFromStone.y = 0f;
        if (awayFromStone.sqrMagnitude < 0.0001f) awayFromStone = Vector3.forward;
        awayFromStone.Normalize();

        SoundManager.PlayAt("island_crash", contact, 1f);
        SoundManager.PlayAt("hit_ship", contact, 0.9f, 0.05f, 0.8f);
        GameManager.Instance?.ShakeCamera(0.45f, 2.2f);

        // Dusty orange burst at the point of impact
        if (explosionPrefab != null)
        {
            var go = Object.Instantiate(explosionPrefab, contact, Quaternion.identity);
            go.transform.localScale *= 1.3f;
            if (go.TryGetComponent<ParticleSystem>(out var ps))
            {
                var main = ps.main;   // emitted on the first particle update, so this colours the whole burst
                main.startColor = new ParticleSystem.MinMaxGradient(SparkA, SparkB);
            }
        }

        // Stone chips and hull splinters thrown out of the contact point, falling into the sea
        EnsureMaterials(template);
        for (int i = 0; i < 10; i++)
        {
            bool stone = i % 2 == 0;
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(piece.GetComponent<Collider>());
            piece.name = "CrashDebris";
            piece.transform.position = contact + Random.insideUnitSphere * 0.8f;
            piece.transform.rotation = Random.rotation;
            piece.transform.localScale = stone
                ? Vector3.one * Random.Range(0.35f, 0.7f)
                : new Vector3(Random.Range(0.12f, 0.2f), Random.Range(0.12f, 0.2f), Random.Range(0.6f, 1.2f));
            piece.GetComponent<MeshRenderer>().sharedMaterial = stone ? s_stoneMat : s_woodMat;

            Vector3 side = Vector3.Cross(Vector3.up, awayFromStone) * Random.Range(-1f, 1f);
            var fp = piece.AddComponent<FallingPiece>();
            fp.velocity  = (awayFromStone * Random.Range(0.3f, 1f) + side) * Random.Range(4f, 9f)
                         + Vector3.up * Random.Range(5f, 10f);
            fp.spinAxis  = Random.onUnitSphere;
            fp.spinSpeed = Random.Range(200f, 600f);
            fp.playSound = i == 0;
        }
    }

    static void EnsureMaterials(Material template)
    {
        if (s_stoneMat != null && s_woodMat != null) return;
        Shader sh = template != null ? template.shader : Shader.Find("Universal Render Pipeline/Lit");
        s_stoneMat = template != null ? new Material(template) : new Material(sh);
        s_stoneMat.color = new Color(0.45f, 0.44f, 0.40f);
        s_woodMat = template != null ? new Material(template) : new Material(sh);
        s_woodMat.color = new Color(0.42f, 0.28f, 0.16f);
    }
}
