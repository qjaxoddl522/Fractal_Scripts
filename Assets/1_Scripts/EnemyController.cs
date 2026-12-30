using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class EnemyController : MonoBehaviour
{
    /// <summary>아무 적이든 사망할 때 발생하는 전역 이벤트 (TrainingWheelsCore 등에서 구독).</summary>
    public static event Action OnAnyEnemyDied;

    [Header("Stats")]
    [SerializeField] private int maxHp = 3;
    private int currentHp;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalSpriteColors;

    [Header("UI & Feedback")]
    [SerializeField] private DamageFloatingText damageTextPrefab;
    [SerializeField] private SpriteOffScreenIndicator indicatorPrefab;

    [Header("Floating Text Offset")]
    [SerializeField] private float textOffsetXMin = -0.2f;
    [SerializeField] private float textOffsetXMax = 0.2f;
    [SerializeField] private float textOffsetYMin = 0.0f;
    [SerializeField] private float textOffsetYMax = 0.3f;
    
    // ==========================================
    // 피격 연출(스프라이트 플래시·카메라 흔들림)
    // ==========================================
    [Header("Hit Feedback")]
    [Tooltip("피격 시 잠시 덮어쓸 색(밝기/HDR 느낌용으로 1 초과도 가능)")]
    [SerializeField] private Color hitFlashColor = new Color(5f, 5f, 5f, 1f);
    [Tooltip("위 색이 유지되는 시간(초). 짧을수록 번쩍이는 느낌(예: 0.05)")]
    [SerializeField] private float hitFlashDuration = 0.05f;
    
    [Tooltip("피격 시 카메라 흔들림 강도(0.1~0.15 정도 권장)")]
    [SerializeField] private float hitShakeIntensity = 0.1f;
    [Tooltip("흔들림이 지속되는 시간(초)")]
    [SerializeField] private float hitShakeDuration = 0.1f;

    public enum MoveType { Static, Horizontal, Vertical, EdgePatrol, Wander, PatternDriven }
    public enum PatternSelection { Random, Sequential }

    [Header("Movement Settings")]
    [SerializeField] private MoveType moveType = MoveType.Static;
    [SerializeField] private float moveSpeed = 2f;

    [Header("Edge Patrol Settings")]
    [Tooltip("엣지 패트롤에서 경로를 모서리에서 얼마나 안쪽으로 붙일지(0=셀 끝, 0.5=중심 쪽)")]
    [Range(-0.4f, 0.5f)]
    [SerializeField] private float edgeOffset = 0.4f;

    [Header("Wander Settings")]
    [Tooltip("배회: 한 방향으로 이동하는 시간(초)")]
    [SerializeField] private float wanderMoveDuration = 2f;
    [Tooltip("이동이 끝난 뒤 발사(패턴) 직전 대기 시간(초)")]
    [SerializeField] private float wanderShootDuration = 0.5f;
    [Tooltip("발사 후 쉬는 시간(초). 0이면 쉬지 않고 다음 이동으로")]
    [SerializeField] private float wanderRestDuration = 0.5f;
    [Tooltip("스폰보다 깊은 뎁스에 머문 스텝이 이 횟수에 도달하면 강제로 스폰 뎁스로 복귀")]
    [SerializeField] private int wanderDeepDepthLimit = 3;

    [Header("Pattern Settings")]
    [SerializeReference] public List<IEnemyPattern> patterns = new List<IEnemyPattern>();
    [SerializeField] private PatternSelection selectionMode = PatternSelection.Random;
    [SerializeField] private float patternInterval = 2.0f;

    [Header("Death Effect")]
    [Tooltip("사망 시 EffectManager 에서 재생할 이펙트 키. None 이면 이펙트 없음.")]
    [SerializeField] private EffectId deathEffectId = EffectId.EnemyDeath;

    [Header("Encroach Effect")]
    [Tooltip("잠식 이펙트 최대 스케일 보정. 자동 측정한 스프라이트 크기에 곱해진다. (1 = 자동값 그대로)")]
    [SerializeField] private float encroachScaleMultiplier = 1f;

    [Header("Health Bar")]
    [Tooltip("적 머리 위에 표시될 체력바 프리팹. EnemyHealthBarView 컴포넌트를 가진 프리팹.")]
    [SerializeField] private EnemyHealthBarView healthBarPrefab;
    [Tooltip("체력바 로컬 Y 오프셋 (적 origin 기준 위쪽 위치).")]
    [SerializeField] private float healthBarYOffset = 0.6f;


    private FractalScaler fractalScaler;
    private GridManager gridManager;
    private Transform playerTarget;
    private HostileRegistry hostileRegistry;
    private int currentPatternIndex = 0;
    private CameraController camController;
    private EnemyContext patternContext;

    private int spawnDepth;
    private Vector2 currentMoveDir;

    private Vector2 currentLogicalPos;
    private int currentDirIndex = 0;
    private int deepDepthCounter = 0;
    private readonly Vector2[] dirVectors = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
    private bool isFindingWall = true;

    private Coroutine flashCoroutine;
    private GameObject encroachEffectInstance;
    private float encroachTimer;
    private float encroachBaseScale = 1f;

    // ── 글로벌 히트박스 스케일 (CoreAugment: EnemyHitboxExpand) ──
    public static float GlobalHitboxScaleMultiplier { get; set; } = 1f;

    private EnemyHealthBarView healthBarInstance;
    private bool isDying;

    private void Awake()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>();
        originalSpriteColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
            originalSpriteColors[i] = spriteRenderers[i].color;

        camController = FindFirstObjectByType<CameraController>();
    }

    private void Update()
    {
        // 플래시 중에는 HitFlashRoutine이 색을 들고 있으니 색조 적용은 양보.
        if (flashCoroutine == null) ApplyEncroachTint();
    }

    private void ApplyEncroachTint()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0) return;

        EncroachmentCore active = EncroachmentCore.Active;
        if (active == null)
        {
            encroachTimer = 0f;
            for (int i = 0; i < spriteRenderers.Length; i++)
                if (spriteRenderers[i] != null) spriteRenderers[i].color = originalSpriteColors[i];
            DestroyEncroachEffect();
            return;
        }

        int playerDepth = active.GetPlayerDepth();
        CellData myCell = gridManager != null ? gridManager.GetCellAtPosition(transform.position) : null;
        int myDepth = myCell != null ? myCell.Depth : -2;

        if (playerDepth >= 0 && myDepth == playerDepth)
            encroachTimer += Time.deltaTime;
        else
            encroachTimer = Mathf.Max(0f, encroachTimer - Time.deltaTime * active.DecayRate);

        float t = Mathf.Clamp01(encroachTimer / active.RampUpSeconds);
        // 색지(필터) 느낌: tint를 흰색 쪽으로 약화시킨 뒤 원본 컬러에 곱셈으로 얹는다.
        // 곱셈이라 텍스처 명도/디테일은 보존되고 색조만 입혀진다.
        Color filter = Color.Lerp(Color.white, active.VisualColor, t * active.TintStrength);

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] == null) continue;
            spriteRenderers[i].color = originalSpriteColors[i] * filter;
        }

        ApplyEncroachEffect(t);
    }

    private void ApplyEncroachEffect(float t)
    {
        EncroachmentCore active = EncroachmentCore.Active;
        if (active == null || active.EffectPrefab == null) return;

        if (t <= 0f)
        {
            DestroyEncroachEffect();
            return;
        }

        if (encroachEffectInstance == null)
        {
            // 부모(적) transform이 이미 FractalScaler.CurrentMultiplier로 스케일되어 있으므로
            // 자식 localScale에는 잠식 진행도(t)만 적용한다.
            encroachEffectInstance = Instantiate(active.EffectPrefab, transform);
            encroachEffectInstance.transform.localPosition = Vector3.zero;
        }

        // 위치만 따라가고 회전은 무시: 매 프레임 월드 회전을 단위(identity)로 고정.
        encroachEffectInstance.transform.rotation = Quaternion.identity;
        encroachEffectInstance.transform.localScale =
            Vector3.one * (Mathf.Clamp01(t) * encroachBaseScale * active.EffectScaleMultiplier);
    }

    // 모든 자식 SpriteRenderer의 월드 AABB를 합쳐 부모의 lossyScale로 정규화.
    // FractalScaler가 적용된 후 호출하면, 결과는 "스케일 1 기준 스프라이트 한 변 길이"가 된다.
    private float ComputeSpriteSizeUnits()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0) return 1f;

        bool hasAny = false;
        Bounds combined = default;
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer r = spriteRenderers[i];
            if (r == null || !r.enabled || r.sprite == null) continue;
            if (!hasAny) { combined = r.bounds; hasAny = true; }
            else combined.Encapsulate(r.bounds);
        }
        if (!hasAny) return 1f;

        float worldScale = Mathf.Abs(transform.lossyScale.x);
        if (worldScale <= 0.0001f) return 1f;

        float maxExtent = Mathf.Max(combined.size.x, combined.size.y);
        return maxExtent / worldScale;
    }

    private void DestroyEncroachEffect()
    {
        if (encroachEffectInstance != null)
        {
            Destroy(encroachEffectInstance);
            encroachEffectInstance = null;
        }
    }

    private void SpawnHealthBar()
    {
        if (healthBarPrefab == null) return;

        healthBarInstance = Instantiate(healthBarPrefab, transform);
        // 피벗 보정: 부모 Scale의 절반만큼 X를 빼서 좌측으로 이동
        float halfParentScaleX = healthBarInstance.transform.localScale.x * 0.5f;
        healthBarInstance.transform.localPosition = new Vector3(-halfParentScaleX, healthBarYOffset, 0f);
        healthBarInstance.transform.localRotation = Quaternion.identity;
    }

    public void Initialize(GridManager manager, Transform player = null, HostileRegistry registry = null)
    {
        gridManager = manager;
        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);
        currentHp = maxHp;

        encroachBaseScale = ComputeSpriteSizeUnits() * encroachScaleMultiplier;
        ApplyHitboxScale();

        SpawnHealthBar();

        if (player != null) playerTarget = player;
        else
        {
            PlayerController foundPlayer = FindFirstObjectByType<PlayerController>();
            if (foundPlayer != null) playerTarget = foundPlayer.transform;
        }

        hostileRegistry = registry;
        hostileRegistry?.Register(gameObject);

        if (indicatorPrefab != null && playerTarget != null)
        {
            SpriteOffScreenIndicator indicator = Instantiate(indicatorPrefab);
            indicator.Initialize(transform, playerTarget);
        }

        CellData myCell = gridManager.GetCellAtPosition(transform.position);
        spawnDepth = myCell != null ? myCell.Depth : 0;

        if (myCell != null)
        {
            currentLogicalPos = myCell.Bounds.center;

            if (moveType == MoveType.EdgePatrol)
            {
                Rect bounds = myCell.ParentBounds;
                Vector2 pos = transform.position;

                float distUp = Mathf.Abs(bounds.yMax - pos.y);
                float distRight = Mathf.Abs(bounds.xMax - pos.x);
                float distDown = Mathf.Abs(pos.y - bounds.yMin);
                float distLeft = Mathf.Abs(pos.x - bounds.xMin);

                float minDist = Mathf.Min(distUp, distRight, distDown, distLeft);

                if (minDist == distUp) currentDirIndex = 1;         
                else if (minDist == distRight) currentDirIndex = 2; 
                else if (minDist == distDown) currentDirIndex = 3;  
                else currentDirIndex = 0;                           
            }
        }

        if (moveType == MoveType.Horizontal) currentMoveDir = Vector2.right;
        else if (moveType == MoveType.Vertical) currentMoveDir = Vector2.up;

        if (patterns != null && patterns.Count > 0)
        {
            patternContext = new EnemyContext
            {
                Grid = this.gridManager,
                Owner = transform,
                Player = playerTarget,
                Entity = fractalScaler
            };
            // Wander는 GridMovementRoutine 안에서 발사·휴지까지 처리하므로, 여기서는 별도 패턴만
            if (moveType != MoveType.Wander) StartCoroutine(PatternRunner_Routine());
        }
        // Static/PatternDriven은 내장 이동 루틴을 돌리지 않음.
        // PatternDriven은 패턴(예: ChasePlayerPattern)이 transform을 직접 다루는 모드.
        if (moveType != MoveType.Static && moveType != MoveType.PatternDriven) StartCoroutine(GridMovementRoutine());
    }

    private Vector2 RandomUnitDir()
    {
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private CellData FindNearestSpawnDepthCell()
    {
        if (gridManager == null) return null;

        CellData best = null;
        float bestDistSqr = float.MaxValue;
        Vector2 myPos = transform.position;

        foreach (CellData cell in gridManager.AllCells)
        {
            if (cell == null || cell.Depth != spawnDepth) continue;
            float distSqr = ((Vector2)cell.Bounds.center - myPos).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = cell;
            }
        }
        return best;
    }

    // spawn보다 깊은 뎁스가 wanderDeepDepthLimit에 도달하면 강제로 스폰 뎁스 쪽으로 복귀
    // 이동 속도·스케일은 FractalScaler의 배율을 반영
    private IEnumerator WanderForceExitRoutine()
    {
        CellData targetCell = FindNearestSpawnDepthCell();
        if (targetCell == null) yield break;

        Vector2 targetPos = targetCell.Bounds.center;
        // 이동에 비해 상한(이동 3스텝 분량)을 두어 무한 루프 방지
        float maxExitTime = Mathf.Max(0.5f, wanderMoveDuration * 3f);
        float elapsed = 0f;

        while (elapsed < maxExitTime)
        {
            float liveMultiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
            float liveSpeed = moveSpeed * liveMultiplier;

            Vector2 curPos = transform.position;
            Vector2 toTarget = targetPos - curPos;
            float dist = toTarget.magnitude;

            Vector2 dir = dist > 0.0001f ? toTarget / dist : Vector2.zero;
            Vector2 step = dir * liveSpeed * Time.deltaTime;
            if (step.magnitude > dist) step = toTarget;

            Vector2 newPos = curPos + step;
            CellData newCell = gridManager.GetCellAtPosition(newPos);

            // 셀 밖(그리드 끝)이면 가장 가까운 스폰 뎁스 셀을 다시 잡는다
            if (newCell == null)
            {
                targetCell = FindNearestSpawnDepthCell();
                if (targetCell == null) yield break;
                targetPos = targetCell.Bounds.center;
                elapsed += Time.deltaTime;
                yield return null;
                continue;
            }

            transform.position = newPos;

            if (newCell.Depth == spawnDepth) yield break;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator GridMovementRoutine()
    {
        while (currentHp > 0)
        {
            Vector2 nextPos = transform.position;

            if (moveType == MoveType.Horizontal || moveType == MoveType.Vertical)
            {
                CellData currentCell = gridManager.GetCellAtPosition(transform.position);
                if (currentCell == null) { yield return null; continue; }

                float stepDistance = currentCell.Bounds.width;
                nextPos = (Vector2)currentCell.Bounds.center + (currentMoveDir * stepDistance);

                CellData nextCell = gridManager.GetCellAtPosition(nextPos);
                bool canMove = (nextCell != null && nextCell.Depth == spawnDepth);

                if (canMove)
                {
                    while (Vector2.Distance(transform.position, nextPos) > 0.001f)
                    {
                        float liveMultiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
                        float liveSpeed = moveSpeed * liveMultiplier;
                        transform.position = Vector2.MoveTowards(transform.position, nextPos, liveSpeed * Time.deltaTime);
                        yield return null;
                    }
                    transform.position = nextPos;
                }
                else
                {
                    currentMoveDir *= -1;
                    yield return new WaitForSeconds(0.2f);
                }
            }
            else if (moveType == MoveType.EdgePatrol)
            {
                CellData currentCell = gridManager.GetCellAtPosition(currentLogicalPos);
                if (currentCell == null) { yield return null; continue; }

                float stepDist = currentCell.Bounds.width;
                CellData nextCell = null;
                int nextDir = currentDirIndex;

                if (isFindingWall)
                {
                    Vector2 leftPos = currentLogicalPos + dirVectors[(currentDirIndex + 3) % 4] * stepDist;
                    CellData leftCell = gridManager.GetCellAtPosition(leftPos);

                    if (leftCell == null || leftCell.Depth != spawnDepth)
                    {
                        isFindingWall = false; 
                        continue;
                    }
                    else
                    {
                        Vector2 aheadPos = currentLogicalPos + dirVectors[currentDirIndex] * stepDist;
                        CellData aheadCell = gridManager.GetCellAtPosition(aheadPos);
                        if (aheadCell != null && aheadCell.Depth == spawnDepth)
                        {
                            nextCell = aheadCell;
                            nextDir = currentDirIndex;
                        }
                        else
                        {
                            isFindingWall = false;
                            continue;
                        }
                    }
                }
                else
                {
                    Vector2 posAhead = currentLogicalPos + dirVectors[currentDirIndex] * stepDist;
                    Vector2 posLeftAhead = posAhead + dirVectors[(currentDirIndex + 3) % 4] * stepDist;

                    CellData leftAheadCell = gridManager.GetCellAtPosition(posLeftAhead);

                    if (leftAheadCell != null && leftAheadCell.Depth == spawnDepth)
                    {
                        nextCell = leftAheadCell;
                        nextDir = (currentDirIndex + 3) % 4; 
                    }
                    else
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            int checkDir = (currentDirIndex + i) % 4;
                            Vector2 checkPos = currentLogicalPos + dirVectors[checkDir] * stepDist;
                            CellData checkCell = gridManager.GetCellAtPosition(checkPos);

                            if (checkCell != null && checkCell.Depth == spawnDepth)
                            {
                                if (i == 0)
                                {
                                    nextCell = checkCell;      
                                    nextDir = currentDirIndex;
                                }
                                else
                                {
                                    nextCell = currentCell;    
                                    nextDir = checkDir;
                                }
                                break;
                            }
                        }
                    }
                }

                if (nextCell == null) { yield return null; continue; } 

                Vector2 p1 = (Vector2)currentCell.Bounds.center + dirVectors[(currentDirIndex + 3) % 4] * (edgeOffset * stepDist);
                Vector2 p2 = (Vector2)nextCell.Bounds.center + dirVectors[(nextDir + 3) % 4] * (edgeOffset * stepDist);
                Vector2 v1 = dirVectors[currentDirIndex];
                Vector2 v2 = dirVectors[nextDir];

                Vector2 targetPos;
                if (v1 == v2)
                {
                    targetPos = p2; 
                }
                else
                {
                    if (v1.x != 0) targetPos = new Vector2(p2.x, p1.y);
                    else targetPos = new Vector2(p1.x, p2.y);
                }

                while (Vector2.Distance(transform.position, targetPos) > 0.001f)
                {
                    float liveMultiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
                    float liveSpeed = moveSpeed * liveMultiplier;
                    transform.position = Vector2.MoveTowards(transform.position, targetPos, liveSpeed * Time.deltaTime);
                    yield return null;
                }
                transform.position = targetPos;

                currentLogicalPos = nextCell.Bounds.center;
                currentDirIndex = nextDir;
            }
            else if (moveType == MoveType.Wander)
            {
                CellData startCell = gridManager.GetCellAtPosition(transform.position);
                bool isDeep = startCell != null && startCell.Depth > spawnDepth;
                bool mustExit = isDeep && deepDepthCounter + 1 >= wanderDeepDepthLimit;

                if (mustExit)
                {
                    // 깊이 한도: 스폰 뎁스 쪽으로 강제 이동(배율·속도는 코루틴 내부에서 동일)
                    yield return StartCoroutine(WanderForceExitRoutine());
                    deepDepthCounter = 0;
                }
                else
                {
                    Vector2 dir = RandomUnitDir();
                    float moveTimer = wanderMoveDuration;
                    while (moveTimer > 0f)
                    {
                        // FractalScaler 배율에 맞는 실제 이동 속도
                        float liveMultiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
                        float liveSpeed = moveSpeed * liveMultiplier;

                        Vector2 step = dir * liveSpeed * Time.deltaTime;
                        Vector2 newPos = (Vector2)transform.position + step;
                        CellData newCell = gridManager.GetCellAtPosition(newPos);

                        // 빈 셀이거나 스폰 뎁스보다 얕은(상위) 셀이면 방향을 다시 뽑는다
                        if (newCell == null || newCell.Depth < spawnDepth)
                        {
                            dir = RandomUnitDir();
                            yield return null;
                            continue;
                        }

                        transform.position = newPos;
                        moveTimer -= Time.deltaTime;
                        yield return null;
                    }

                    // 이동 끝 위치가 스폰보다 깊으면 카운트 증가, 아니면 리셋
                    CellData endCell = gridManager.GetCellAtPosition(transform.position);
                    if (endCell != null && endCell.Depth > spawnDepth) deepDepthCounter++;
                    else deepDepthCounter = 0;
                }

                // 발사 직전 대기(wanderShootDuration) → 한 발 → 휴지(wanderRestDuration)
                // 리듬은 그대로, 이동·발사·쉬기 순서
                yield return new WaitForSeconds(wanderShootDuration);
                StartCoroutine(FireOnePattern());
                yield return new WaitForSeconds(wanderRestDuration);
            }
        }
    }

    public void TakeDamage(int damage)
    {
        // Destroy(gameObject)는 프레임 끝에 실제 파괴되므로 같은 프레임에 다중 피격이 들어오면
        // currentHp가 음수로 더 떨어지면서 Die()가 중복 호출되는 것을 막는다.
        if (isDying) return;

        if (EncroachmentCore.Active != null)
            damage = EncroachmentCore.Active.ApplyTo(damage, encroachTimer);

        currentHp -= damage;
        if (healthBarInstance != null)
            healthBarInstance.OnHealthChanged(maxHp > 0 ? (float)currentHp / maxHp : 0f);

        // 피격 시 짧은 화이트 플래시(아래 루틴에서 색 복원)
        if (spriteRenderers != null && spriteRenderers.Length > 0)
        {
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (damageTextPrefab != null)
        {
            float textScale = DamageFloatingText.GetDamageTextDisplayScale(
                fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f);

            Vector3 scaledOffset = new Vector3(
                UnityEngine.Random.Range(textOffsetXMin, textOffsetXMax) * textScale,
                UnityEngine.Random.Range(textOffsetYMin, textOffsetYMax) * textScale,
                0f
            );

            DamageFloatingText floatingText = Instantiate(damageTextPrefab, transform.position + scaledOffset, Quaternion.identity);
            floatingText.Initialize(damage, gridManager, textScale);
        }

        if (camController != null)
        {
            camController.AddShake(hitShakeIntensity, hitShakeDuration);
        }

        if (currentHp <= 0)
        {
            Die();
        }
        else
        {
            SoundManager.soundManager?.PlaySFX(SoundManager.SFX.EnemyHit);
        }
    }

    // 히트 플래시: 잠시 밝힌 뒤 인크로치 색조 상태로 복귀
    private IEnumerator HitFlashRoutine()
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
            if (spriteRenderers[i] != null) spriteRenderers[i].color = hitFlashColor;

        yield return new WaitForSeconds(hitFlashDuration);

        flashCoroutine = null;
        // 플래시 종료 즉시 인크로치 색조로 복귀(Update 한 프레임 지연 회피).
        ApplyEncroachTint();
    }

    private void Die()
    {
        if (isDying) return;
        isDying = true;

        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.EnemyKill);

        if (deathEffectId != EffectId.None)
        {
            float multiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
            EffectManager.Spawn(deathEffectId, transform.position, multiplier);
        }

        OnAnyEnemyDied?.Invoke();
        Destroy(gameObject);
    }

    private IEnumerator PatternRunner_Routine()
    {
        while (true)
        {
            yield return new WaitForSeconds(patternInterval);
            yield return StartCoroutine(FireOnePattern());
        }
    }

    private IEnumerator FireOnePattern()
    {
        if (patterns == null || patterns.Count == 0) yield break;

        IEnemyPattern currentPattern;
        if (selectionMode == PatternSelection.Random)
        {
            currentPattern = patterns[UnityEngine.Random.Range(0, patterns.Count)];
        }
        else
        {
            currentPattern = patterns[currentPatternIndex];
            currentPatternIndex = (currentPatternIndex + 1) % patterns.Count;
        }

        if (currentPattern != null) yield return StartCoroutine(currentPattern.Execute(this, patternContext));
    }

    private void ApplyHitboxScale()
    {
        if (fractalScaler != null)
            fractalScaler.SetExternalScaleMultiplier(GlobalHitboxScaleMultiplier);
    }

    public void RefreshHitboxScale()
    {
        ApplyHitboxScale();
    }

    public static void RefreshAllHitboxScales()
    {
        var enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
            enemies[i].RefreshHitboxScale();

        var bosses = FindObjectsByType<BossController>(FindObjectsSortMode.None);
        for (int i = 0; i < bosses.Length; i++)
        {
            FractalScaler fs = bosses[i].GetComponent<FractalScaler>();
            if (fs != null) fs.SetExternalScaleMultiplier(GlobalHitboxScaleMultiplier);
        }
    }

    private void OnDestroy()
    {
        patternContext.Cleanup();
        hostileRegistry?.Unregister(gameObject);
        hostileRegistry = null;
    }
}