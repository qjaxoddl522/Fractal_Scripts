using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class DriftBullet : MonoBehaviour
{
    [SerializeField] private float baseSpeed = 3f;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private int damage = 1;

    private FractalScaler fractalScaler;
    private GridManager gridManager;
    private Vector2 moveDirection;
    private float age;

    private TrailRenderer trailRenderer;
    private float initialTrailWidth;
    private float initialMinVertexDistance;

    public void Initialize(GridManager manager, float customSpeed = -1f, float customLifetime = -1f)
    {
        gridManager = manager;
        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);

        if (customSpeed >= 0f) baseSpeed = customSpeed;
        if (customLifetime >= 0f) lifetime = customLifetime;

        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        moveDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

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

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float actualSpeed = baseSpeed * fractalScaler.CurrentMultiplier;
        Vector2 nextPos = (Vector2)transform.position + moveDirection * (actualSpeed * Time.deltaTime);

        if (!gridManager.MapBounds.Contains(nextPos))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = nextPos;

        if (trailRenderer != null)
        {
            float mult = fractalScaler.CurrentMultiplier;
            trailRenderer.widthMultiplier = initialTrailWidth * mult;
            trailRenderer.minVertexDistance = initialMinVertexDistance * mult;
        }

    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;

        if (fractalScaler.IsScaleTransitioning) return;

        int bulletDepth = fractalScaler.CurrentCell != null ? fractalScaler.CurrentCell.Depth : -1;

        FractalScaler playerFractal = collision.GetComponent<FractalScaler>();
        if (playerFractal == null || playerFractal.CurrentCell == null) return;

        if (bulletDepth != playerFractal.CurrentCell.Depth) return;

        PlayerFractalHealth health = collision.GetComponent<PlayerFractalHealth>();
        if (health != null)
        {
            health.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
