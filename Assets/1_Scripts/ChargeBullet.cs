using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class ChargeBullet : MonoBehaviour
{
    [Header("Drift Phase (대기 중 회전)")]
    [SerializeField] private float driftSpeed = 3f;
    [SerializeField] private float spinSpeed = 360f;
    [SerializeField] private float waitTimeMin = 1f;
    [SerializeField] private float waitTimeMax = 2.5f;

    [Header("Charge Phase")]
    [SerializeField] private float chargeSpeed = 15f;

    [Header("General")]
    [SerializeField] private float lifetime = 8f;
    [SerializeField] private int damage = 1;

    private FractalScaler fractalScaler;
    private GridManager gridManager;
    private Transform player;
    private RunOrchestrator orchestrator;
    private bool initialized;

    private Vector2 moveDirection;
    private float age;
    private float waitDuration;
    private bool isCharging;

    private TrailRenderer trailRenderer;
    private float initialTrailWidth;
    private float initialMinVertexDistance;

    public void Initialize(GridManager manager, float customSpeed = -1f, float customLifetime = -1f)
    {
        Initialize(manager, null, customSpeed, -1f, customLifetime);
    }

    public void Initialize(GridManager manager, Transform playerTarget,
        float customDriftSpeed = -1f, float customChargeSpeed = -1f, float customLifetime = -1f)
    {
        gridManager = manager;
        player = playerTarget;
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);
        orchestrator = Object.FindFirstObjectByType<RunOrchestrator>();

        if (customDriftSpeed >= 0f) driftSpeed = customDriftSpeed;
        if (customChargeSpeed >= 0f) chargeSpeed = customChargeSpeed;
        if (customLifetime >= 0f) lifetime = customLifetime;

        waitDuration = Random.Range(waitTimeMin, waitTimeMax);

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

        initialized = true;
    }

    private void Update()
    {
        if (!initialized) return;

        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (!isCharging)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);

            float t = Mathf.Clamp01(age / waitDuration);
            float currentDriftSpeed = Mathf.Lerp(driftSpeed, 0f, t);

            if (currentDriftSpeed <= 0.01f)
            {
                isCharging = true;
                if (player != null)
                {
                    moveDirection = ((Vector2)player.position - (Vector2)transform.position).normalized;
                    float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

            float actualDrift = currentDriftSpeed * fractalScaler.CurrentMultiplier;
            Vector2 pos = transform.position;
            Vector2 delta = moveDirection * (actualDrift * Time.deltaTime);

            Rect bounds = gridManager.MapBounds;
            if (orchestrator != null && orchestrator.IsCombatArenaLocked)
            {
                Rect arena = orchestrator.CurrentArenaWorldRect;
                float padding = fractalScaler.CurrentMultiplier * 0.4f;
                float hitT = RaycastPaddedRect(pos, delta, arena, padding);
                if (hitT < 1f)
                {
                    Vector2 hitPos = pos + delta * hitT;
                    ReflectOffWall(ref moveDirection, hitPos, arena, padding);
                    float remaining = delta.magnitude * (1f - hitT);
                    pos = ClampInsidePaddedRect(hitPos + moveDirection * remaining, arena, padding);
                    transform.position = pos;
                    return;
                }
            }

            Vector2 nextPos = pos + delta;
            if (!bounds.Contains(nextPos))
            {
                Destroy(gameObject);
                return;
            }

            transform.position = nextPos;
        }
        else
        {
            float actualSpeed = chargeSpeed * fractalScaler.CurrentMultiplier;
            Vector2 nextPos = (Vector2)transform.position + moveDirection * (actualSpeed * Time.deltaTime);

            if (!gridManager.MapBounds.Contains(nextPos))
            {
                Destroy(gameObject);
                return;
            }

            transform.position = nextPos;
        }

        if (trailRenderer != null)
        {
            float mult = fractalScaler.CurrentMultiplier;
            trailRenderer.widthMultiplier = initialTrailWidth * mult;
            trailRenderer.minVertexDistance = initialMinVertexDistance * mult;
        }
    }

    private static float RaycastPaddedRect(Vector2 pos, Vector2 delta, Rect rect, float padding)
    {
        float t = 1f;
        float xMin = rect.xMin + padding;
        float xMax = rect.xMax - padding;
        float yMin = rect.yMin + padding;
        float yMax = rect.yMax - padding;

        if (delta.x > 0.0001f)      { float tx = (xMax - pos.x) / delta.x; if (tx > 0f && tx < t) t = tx; }
        else if (delta.x < -0.0001f){ float tx = (xMin - pos.x) / delta.x; if (tx > 0f && tx < t) t = tx; }
        if (delta.y > 0.0001f)      { float ty = (yMax - pos.y) / delta.y; if (ty > 0f && ty < t) t = ty; }
        else if (delta.y < -0.0001f){ float ty = (yMin - pos.y) / delta.y; if (ty > 0f && ty < t) t = ty; }

        return t;
    }

    private static void ReflectOffWall(ref Vector2 dir, Vector2 hitPos, Rect rect, float padding)
    {
        float xMin = rect.xMin + padding;
        float xMax = rect.xMax - padding;
        float yMin = rect.yMin + padding;
        float yMax = rect.yMax - padding;

        const float eps = 0.01f;
        if (hitPos.x <= xMin + eps || hitPos.x >= xMax - eps) dir.x = -dir.x;
        if (hitPos.y <= yMin + eps || hitPos.y >= yMax - eps) dir.y = -dir.y;
        dir.Normalize();
    }

    private static Vector2 ClampInsidePaddedRect(Vector2 pos, Rect rect, float padding)
    {
        pos.x = Mathf.Clamp(pos.x, rect.xMin + padding, rect.xMax - padding);
        pos.y = Mathf.Clamp(pos.y, rect.yMin + padding, rect.yMax - padding);
        return pos;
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
