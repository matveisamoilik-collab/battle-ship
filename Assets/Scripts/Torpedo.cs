using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Torpedo : MonoBehaviour
{
    public float speed = 50f;
    public float lifetime = 5f;
    public float damage = 1f;
    public GameObject explosionPrefab;
    public bool isPlayerTorpedo = false;
    [HideInInspector] public float jamSeconds; // > 0 = Kraken ship ink shot: enemy ships it hits can't fire for this long

    private Rigidbody rb;
    // Prevents self-collision with the firing ship on the spawn frame
    private bool collisionEnabled;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.linearVelocity = transform.forward * speed;
        Destroy(gameObject, lifetime);
        // 0.1 s gives the torpedo 5 units of travel before any collision is checked
        Invoke(nameof(EnableCollision), 0.1f);
    }

    void EnableCollision() { collisionEnabled = true; }

    void OnCollisionEnter(Collision collision)
    {
        if (!collisionEnabled) return;

        // Non-ship targets (L6 pillars, L7 kraken / sunfish / jellyfish / throne) handle the hit themselves
        ITorpedoTarget target = collision.collider.GetComponentInParent<ITorpedoTarget>();
        if (target != null)
        {
            if (target.OnTorpedoHit(this))
            {
                SpawnExplosion();
                Destroy(gameObject);
            }
            return;
        }

        // Reach the ship script on the root GO — ships are multi-object hierarchies
        Transform root = collision.transform.root;

        if (isPlayerTorpedo && root.CompareTag("Enemy"))
        {
            BotShip bot = root.GetComponent<BotShip>();
            if (bot != null)
            {
                bot.TakeDamage(damage);
                if (jamSeconds > 0f) bot.JamGuns(jamSeconds);
            }
            HitEffect();
        }
        else if (!isPlayerTorpedo && root.CompareTag("Player"))
        {
            PlayerShip ps = root.GetComponent<PlayerShip>();
            if (ps != null) ps.TakeDamage(damage);
            HitEffect();
        }
        else if (!root.CompareTag("Player") && !root.CompareTag("Enemy"))
        {
            // Hit a wall, the water, or any other object — just explode
            SoundManager.PlayAt("hit_island", transform.position, 0.6f);
            SpawnExplosion();
            Destroy(gameObject);
        }
        // Hitting the wrong ship (own fire bouncing back) does nothing
    }

    void HitEffect()
    {
        SoundManager.PlayAt("hit_ship", transform.position, 1f);
        SpawnExplosion();
        if (GameManager.Instance != null)
            GameManager.Instance.ShakeCamera(0.3f, 0.3f);
        Destroy(gameObject);
    }

    void SpawnExplosion()
    {
        if (jamSeconds > 0f)
            InkShot.Burst(explosionPrefab, transform.position);
        else if (explosionPrefab != null)
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
    }
}
