using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class BendingBulletController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float baseSpeed = 15f; 

    private Vector2 direction;
    private GridManager gridManager;
    private FractalScaler fractalScaler;

    private float bendDelay;
    private float bendAngle;
    private float timer = 0f;
    private bool useAutoBend = false;
    private bool hasBended = false;

    // 수동 제어 관련 (Synchronized 패턴용)
    public bool IsMoving { get; set; } = true;

    public void InitializeBending(Vector2 startDir, GridManager grid, float delay, float angle)
    {
        CommonInit(startDir, grid);
        
        bendDelay = delay;
        bendAngle = angle;
        useAutoBend = true;
    }

    public void InitializeBending(Vector2 startDir, GridManager grid, float delay, float angle, float customSpeed)
    {
        baseSpeed = customSpeed;
        InitializeBending(startDir, grid, delay, angle);
    }

    public void Initialize(Vector2 startDir, GridManager grid)
    {
        CommonInit(startDir, grid);
        useAutoBend = false;
    }

    private void CommonInit(Vector2 startDir, GridManager grid)
    {
        direction = startDir.normalized;
        gridManager = grid;
        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(gridManager);
        IsMoving = true;

        UpdateRotation();
    }

    private void Update()
    {
        if (!IsMoving) return;

        if (useAutoBend && !hasBended)
        {
            timer += Time.deltaTime;
            if (timer >= bendDelay)
            {
                ChangeDirection(bendAngle);
                hasBended = true;
            }
        }

        float actualSpeed = baseSpeed * fractalScaler.CurrentMultiplier;
        Vector2 nextPos = (Vector2)transform.position + direction * (actualSpeed * Time.deltaTime);

        if (gridManager != null && !gridManager.MapBounds.Contains(nextPos))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = nextPos;
    }

    public void ChangeDirection(float addAngle)
    {
        float rad = addAngle * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);

        direction = new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos
        ).normalized;

        UpdateRotation();
    }

    private void UpdateRotation()
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (fractalScaler.IsScaleTransitioning) return;

            int bulletDepth = fractalScaler.CurrentCell != null ? fractalScaler.CurrentCell.Depth : -1;
            FractalScaler playerFractal = collision.GetComponent<FractalScaler>();
            if (playerFractal == null || playerFractal.CurrentCell == null) return;
            if (bulletDepth != playerFractal.CurrentCell.Depth) return;

            PlayerFractalHealth playerHealth = collision.GetComponent<PlayerFractalHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(1);
                Destroy(gameObject);
            }
        }
    }
}
