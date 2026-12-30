using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class BulletController : MonoBehaviour
{
    public enum BulletOwner { Enemy, Boss }

    [SerializeField] private float baseSpeed = 15f;
    [SerializeField] private BulletOwner bulletOwner = BulletOwner.Enemy;

    private FractalScaler fractalScaler;
    private GridManager gridManager;
    protected Vector2 moveDirection;

    private TrailRenderer trailRenderer;
    private float initialTrailWidth;
    private float initialMinVertexDistance;

    public void Initialize(Vector2 direction, GridManager manager, float customSpeed = -1f, bool playSfx = true)
    {
        if (customSpeed >= 0f)
        {
            baseSpeed = customSpeed;
        }

        gridManager = manager;
        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);

        moveDirection = direction.normalized;

        if (playSfx && SoundManager.soundManager != null)
        {
            float volume = bulletOwner == BulletOwner.Boss ? 1f : 0.4f;
            SoundManager.soundManager.PlaySFX(SoundManager.SFX.Bullet, volume);
        }

        trailRenderer = GetComponent<TrailRenderer>();
        if (trailRenderer != null)
        {
            initialTrailWidth = trailRenderer.widthMultiplier;
            initialMinVertexDistance = trailRenderer.minVertexDistance;

            float mult = fractalScaler.CurrentMultiplier;
            trailRenderer.widthMultiplier = initialTrailWidth * mult;
            trailRenderer.minVertexDistance = initialMinVertexDistance * mult;
            trailRenderer.Clear();
        }
    }

    protected virtual void Update()
    {
        float actualSpeed = baseSpeed * fractalScaler.CurrentMultiplier;
        Vector2 nextPos = (Vector2)transform.position + moveDirection * (actualSpeed * Time.deltaTime);

        if (trailRenderer != null)
        {
            float mult = fractalScaler.CurrentMultiplier;
            trailRenderer.widthMultiplier = initialTrailWidth * mult;
            trailRenderer.minVertexDistance = initialMinVertexDistance * mult;
        }

        if (!gridManager.MapBounds.Contains(nextPos))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = nextPos;
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (fractalScaler.IsScaleTransitioning) return;

            int bulletDepth = fractalScaler.CurrentCell != null ? fractalScaler.CurrentCell.Depth : -1;

            FractalScaler playerFractal = collision.GetComponent<FractalScaler>();
            if (playerFractal != null && playerFractal.CurrentCell != null)
            {
                int playerDepth = playerFractal.CurrentCell.Depth;

                if (bulletDepth == playerDepth)
                {
                    PlayerFractalHealth playerHealth = collision.GetComponent<PlayerFractalHealth>();
                    if (playerHealth != null)
                    {
                        playerHealth.TakeDamage(1);
                        Destroy(gameObject);
                    }
                }
            }
        }
    }
}
