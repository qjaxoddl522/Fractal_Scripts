using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class TwinSphere : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float initialSpeed = 5f;
    [SerializeField] private float maxSpeed = 25f;
    [SerializeField] private float acceleration = 15f;
    [SerializeField] private float curveForce = 40f;
    [SerializeField] private float curveDecay = 1.5f;
    [Tooltip("筌뤴뫚紐?筌왖?癒?퓠 ??椰꾧퀡?곻쭕?곌껍 揶쎛繹먮슣?숋쭪?筌??癒?염??살쓦野?揶쏅Ŋ???몃빍??")]
    [SerializeField] private float slowDownDistance = 3.0f; // [?곕떽??? 揶쏅Ŋ????뽰삂 椰꾧퀡??

    [Header("Homing & Lock-On Settings")]
    [SerializeField] private float trackingDuration = 1.5f;
    [SerializeField] private float turnSpeed = 5f;

    [Header("Explosion & Fusion Settings")]
    [SerializeField] private float timeToExplode = 3.5f;
    [SerializeField] private float fusionGraceTime = 0.5f;
    [SerializeField] private float fusionUnlockForceRatio = 0.3f;
    [SerializeField] private float fusionDistanceMultiplier = 0.8f;

    [Header("Trap Settings")]
    [SerializeField] private float trapSlowdownFactor = 0.2f;

    [Header("Prefabs")]
    [SerializeField] private GameObject smallExplosionPrefab;
    [SerializeField] private GameObject massiveFusionExplosionPrefab;

    private FractalScaler fractalScaler;
    private Transform playerTarget;
    private GridManager gridManager;
    private TwinSphere twinPartner;

    private float currentCurveForce;
    private float realTimer = 0f;
    private int sign;
    private int originBossDepth;
    private Vector2 currentDirection;
    private float currentSpeed;
    private bool isLocked = false;
    private Vector2 lockedTargetPosition;

    private Rect arenaBounds;
    private GameObject bulletPrefab;
    private int massiveBulletCount;
    [HideInInspector] public bool isFused = false;

    public void Initialize(Transform target, int directionSign, GridManager manager, TwinSphere partner, int bossDepth, Rect bounds, GameObject bullet, int massiveCount)
    {
        playerTarget = target;
        sign = directionSign;
        gridManager = manager;
        twinPartner = partner;
        originBossDepth = bossDepth;

        arenaBounds = bounds;
        bulletPrefab = bullet;
        massiveBulletCount = massiveCount;

        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(gridManager);

        currentDirection = (playerTarget.position - transform.position).normalized;
        currentSpeed = initialSpeed;
        currentCurveForce = curveForce * sign;
    }

    private void Update()
    {
        if (playerTarget == null) return;

        realTimer += Time.deltaTime;
        float relativeDeltaTime = Time.deltaTime * fractalScaler.CurrentMultiplier;

        if (realTimer >= timeToExplode)
        {
            Explode();
            return;
        }

        if (realTimer >= fusionGraceTime) CheckFusion();

        Vector2 targetPos;
        if (realTimer < trackingDuration)
        {
            // Phase 1: ???쟿??곷선 ??쇰뻻揶??곕뗄??(揶쎛??
            targetPos = playerTarget.position;
            float trackingWeight = 1f - (realTimer / trackingDuration);
            currentDirection = Vector3.Slerp(currentDirection, (targetPos - (Vector2)transform.position).normalized, (turnSpeed * trackingWeight) * relativeDeltaTime).normalized;
            currentSpeed = Mathf.MoveTowards(currentSpeed, maxSpeed, acceleration * relativeDeltaTime);
        }
        else
        {
            // Phase 2: ?袁⑺뒄 ?⑥쥙??(Lock-on) 獄?揶쏅Ŋ??
            if (!isLocked)
            {
                lockedTargetPosition = playerTarget.position;
                isLocked = true;
                currentCurveForce = 0f;
            }
            targetPos = lockedTargetPosition;

            float distanceToTarget = Vector2.Distance(transform.position, targetPos);

            // [??륁젟?? 筌뤴뫚紐?筌왖?癒?퓠 ?袁⑤뼎?????봔??브탢?귐? ??꾪??癒?염??살쓦野?筌롫뜆??袁⑥쨯 揶쏅Ŋ??嚥≪뮇彛??곕떽?
            if (distanceToTarget < slowDownDistance)
            {
                // 椰꾧퀡?곩첎? 揶쎛繹먮슣?숋쭪?됰땾嚥?筌뤴뫚紐???얜즲??0????롮죨??띿쓺 筌띾슢諭얏??봔??뺤쓦野?揶쏅Ŋ??Lerp)
                float targetSpeed = maxSpeed * (distanceToTarget / slowDownDistance);
                currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, relativeDeltaTime * 5f);

                // ?袁⑼폒 揶쎛繹먮슣?숋쭪?筌?獄쎻뫚堉????읈??筌롫뜆?????뽰쁽??筌욊쑬猷?筌먮쵎??? 獄쎻뫗?
                if (distanceToTarget > 0.1f)
                {
                    currentDirection = Vector3.Slerp(currentDirection, (targetPos - (Vector2)transform.position).normalized, (turnSpeed * 1.5f) * relativeDeltaTime).normalized;
                }
            }
            else
            {
                // ?袁⑹춦 筌렺??덈뼄筌???깅꺖筌ｌ꼶?????읈 獄?揶쎛??
                currentDirection = Vector3.Slerp(currentDirection, (targetPos - (Vector2)transform.position).normalized, (turnSpeed * 1.5f) * relativeDeltaTime).normalized;
                currentSpeed = Mathf.MoveTowards(currentSpeed, maxSpeed, acceleration * relativeDeltaTime);
            }
        }

        Vector2 rightVector = new Vector2(currentDirection.y, -currentDirection.x);
        Vector2 curveVector = rightVector * currentCurveForce;

        float currentMultiplier = fractalScaler.CurrentMultiplier;
        CellData currentCell = gridManager.GetCellAtPosition(transform.position);

        if (currentCell != null && currentCell.Depth > originBossDepth)
            currentMultiplier *= trapSlowdownFactor;

        Vector2 finalVelocity = (currentDirection * currentSpeed + curveVector) * currentMultiplier;
        transform.Translate(finalVelocity * Time.deltaTime, Space.World);

        if (!isLocked) currentCurveForce = Mathf.Lerp(currentCurveForce, 0f, curveDecay * Time.deltaTime);

        KeepInsideArena();
    }

    private void CheckFusion()
    {
        if (twinPartner != null && twinPartner.gameObject != null)
        {
            if (Mathf.Abs(currentCurveForce) > curveForce * fusionUnlockForceRatio) return;

            float distance = Vector2.Distance(transform.position, twinPartner.transform.position);
            float combinedRadius = fractalScaler.VisualScale + twinPartner.fractalScaler.VisualScale;

            if (distance <= combinedRadius * fusionDistanceMultiplier)
            {
                if (!isFused && !twinPartner.isFused)
                {
                    isFused = true;
                    twinPartner.isFused = true;

                    if (massiveFusionExplosionPrefab != null)
                    {
                        Vector3 centerPoint = (transform.position + twinPartner.transform.position) / 2f;
                        GameObject fx = Instantiate(massiveFusionExplosionPrefab, centerPoint, Quaternion.identity);
                        fx.GetComponent<TwinSphereExplosion>()?.Initialize(combinedRadius * 1.5f);
                    }
                    FireExplosionBullets(true);
                }
                Destroy(twinPartner.gameObject);
                Destroy(gameObject);
            }
        }
    }

    private void KeepInsideArena()
    {
        Rect arena = arenaBounds;
        if (arena.width <= 0f) arena = gridManager.MapBounds;

        Vector3 pos = transform.position;
        float padding = fractalScaler.VisualScale * 0.5f;

        pos.x = Mathf.Clamp(pos.x, arena.xMin + padding, arena.xMax - padding);
        pos.y = Mathf.Clamp(pos.y, arena.yMin + padding, arena.yMax - padding);
        transform.position = pos;
    }

    private void Explode()
    {
        if (smallExplosionPrefab != null)
        {
            GameObject fx = Instantiate(smallExplosionPrefab, transform.position, Quaternion.identity);
            fx.GetComponent<TwinSphereExplosion>()?.Initialize(fractalScaler.VisualScale);
        }
        FireExplosionBullets(false);
        Destroy(gameObject);
    }

    private void FireExplosionBullets(bool isMassive)
    {
        if (bulletPrefab == null) return;

        int count = isMassive ? massiveBulletCount : 4;
        float angleStep = 360f / count;
        float startAngle = 0f;

        for (int i = 0; i < count; i++)
        {
            float angle = startAngle + i * angleStep;
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            GameObject b = Instantiate(bulletPrefab, transform.position, Quaternion.identity);
            b.GetComponent<BulletController>()?.Initialize(dir, gridManager);
        }
    }

    private void OnDrawGizmos()
    {
        float currentScale = transform.localScale.x;
        if (Application.isPlaying && fractalScaler != null) currentScale = fractalScaler.VisualScale;

        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, currentScale);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, currentScale * fusionDistanceMultiplier);

        if (isLocked)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(lockedTargetPosition + Vector2.up * 0.5f, lockedTargetPosition + Vector2.down * 0.5f);
            Gizmos.DrawLine(lockedTargetPosition + Vector2.left * 0.5f, lockedTargetPosition + Vector2.right * 0.5f);
        }
    }
}