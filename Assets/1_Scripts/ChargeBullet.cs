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
            Vector2 nextPos = (Vector2)transform.position + moveDirection * (actualDrift * Time.deltaTime);

            if (!gridManager.MapBounds.Contains(nextPos))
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
