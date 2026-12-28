using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class EnemyController : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private int maxHp = 3;
    private int currentHp;
    private SpriteRenderer spriteRenderer;

    [Header("UI & Feedback")]
    [SerializeField] private DamageFloatingText damageTextPrefab;
    [SerializeField] private SpriteOffScreenIndicator indicatorPrefab;

    [Header("Floating Text Offset")]
    [SerializeField] private float textOffsetXMin = -0.2f;
    [SerializeField] private float textOffsetXMax = 0.2f;
    [SerializeField] private float textOffsetYMin = 0.0f;
    [SerializeField] private float textOffsetYMax = 0.3f;
    
    // ==========================================
    // ?裕?筌롫?源????뉩?????野꺿뫕而??紐낅샒
    // ==========================================
    [Header("Hit Feedback")]
    [Tooltip("??④봄 ??繹먯뮆臾????깃맒 (疫꿸퀡??첎? HDR嚥?5獄?獄쏆빘? ?????")]
    [SerializeField] private Color hitFlashColor = new Color(5f, 5f, 5f, 1f);
    [Tooltip("?癒?늾 筌왖????볦퍢 (筌롫?源????뉩紐꾩퓗??0.05?λ뜄以??袁⑼폒 筌욁룓苡??醫?)")]
    [SerializeField] private float hitFlashDuration = 0.05f;
    
    [Tooltip("??④봄 ???遺얇늺 ?遺얜굶??揶쏅베猷?(0.1 ~ 0.15 ?곕뗄荑?")]
    [SerializeField] private float hitShakeIntensity = 0.1f;
    [Tooltip("??④봄 ???遺얇늺 ?遺얜굶????볦퍢 (筌욁룓苡?0.1 ?곕뗄荑?")]
    [SerializeField] private float hitShakeDuration = 0.1f;

    public enum MoveType { Static, Horizontal, Vertical, EdgePatrol, Wander }
    public enum PatternSelection { Random, Sequential }

    [Header("Movement Settings")]
    [SerializeField] private MoveType moveType = MoveType.Static;
    [SerializeField] private float moveSpeed = 2f;

    [Header("Edge Patrol Settings")]
    [Tooltip("?硫몃궦?醫롫퓠????곗춳????λ선?紐꾧퐣 椰꾨챷?ｏ쭪? (0 = ????餓λ쵐釉? 0.5 = 甕곗럥????袁④펾???븐늿??")]
    [Range(-0.4f, 0.5f)]
    [SerializeField] private float edgeOffset = 0.4f;

    [Header("Wander Settings")]
    [Tooltip("???????곷퓠????猷??롫뮉 ??볦퍢(??.")]
    [SerializeField] private float wanderMoveDuration = 2f;
    [Tooltip("??猷???獄쏆뮇沅?????而???袁る퉸 筌롫뜆???덈뮉 ??볦퍢(??.")]
    [SerializeField] private float wanderShootDuration = 0.5f;
    [Tooltip("獄쏆뮇沅????곕떽? ??곷뻼 ??볦퍢(??. ???????= ??猷?獄쏆뮇沅???곷뻼.")]
    [SerializeField] private float wanderRestDuration = 0.5f;
    [Tooltip("??繹먮봿? ?袁⑥삌??됰퓠 ?믩챶窺 ????덈뮉 筌ㅼ뮆? ??????? ?袁⑤뼎 ????쇱벉 ??猷?癒?퐣 揶쏅벡????됲뀱.")]
    [SerializeField] private int wanderDeepDepthLimit = 3;

    [Header("Pattern Settings")]
    [SerializeReference] public List<IEnemyPattern> patterns = new List<IEnemyPattern>();
    [SerializeField] private PatternSelection selectionMode = PatternSelection.Random;
    [SerializeField] private float patternInterval = 2.0f;

    [Header("Death Effect")]
    [Tooltip("사망 시 EffectManager 에서 재생할 이펙트 키. None 이면 이펙트 없음.")]
    [SerializeField] private EffectId deathEffectId = EffectId.EnemyDeath;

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

    // ?裕??癒?늾 ?쀑딆뿫 獄쎻뫗???筌?Ŋ??癰궰??
    private Color originalSpriteColor = Color.white;
    private Coroutine flashCoroutine;

    private void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) originalSpriteColor = spriteRenderer.color;
        
        camController = FindFirstObjectByType<CameraController>();
    }

    public void Initialize(GridManager manager, Transform player = null, HostileRegistry registry = null)
    {
        gridManager = manager;
        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);
        currentHp = maxHp;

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
            // Wander???類? ?닌덉퍢 ????癒?퐣 筌욊낯?????쉘??獄쏆뮇沅???嚥???瑗ョ몴????봺筌왖 ??녿뮸??덈뼄.
            if (moveType != MoveType.Wander) StartCoroutine(PatternRunner_Routine());
        }
        if (moveType != MoveType.Static) StartCoroutine(GridMovementRoutine());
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

    // ??됥걹 Depth??wanderDeepDepthLimit ???????곴맒 ?믩챶窺???????紐꾪뀱??롫뮉 揶쏅벡????됲뀱 ?룐뫂??
    // 揶쎛??揶쎛繹먮슣??spawn-depth ????餓λ쵐????館鍮?筌욊낯苑???猷??랁? ??얜즲??筌??袁⑥쟿???袁⑹삺 Multiplier嚥?????怨좊???덈뼄.
    private IEnumerator WanderForceExitRoutine()
    {
        CellData targetCell = FindNearestSpawnDepthCell();
        if (targetCell == null) yield break;

        Vector2 targetPos = targetCell.Bounds.center;
        // ???????볦퍢 ??볧????3獄쏄퀗?댐쭪?????됲뀱?癒?춸 筌욌쵐夷?(?얜똾釉??룐뫂遊???됱읈?關??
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

            // 筌?獄쏅떽臾??곗쨮????猷?疫뀀뜆?. ??繹먭퍔????源??뀀퉸??癰귣벀????뺣즲.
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
                    // ??됥걹 Depth???袁⑹읅 筌ｋ?履???볧???袁⑤뼎 ??揶쎛??揶쎛繹먮슣??spawn-depth ??繹먮슣? 筌욊낯苑???猷?
                    yield return StartCoroutine(WanderForceExitRoutine());
                    deepDepthCounter = 0;
                }
                else
                {
                    Vector2 dir = RandomUnitDir();
                    float moveTimer = wanderMoveDuration;
                    while (moveTimer > 0f)
                    {
                        // 筌??袁⑥쟿???袁⑹삺 Depth??筌띿쉶??Multiplier嚥???얜즲 ?????
                        float liveMultiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
                        float liveSpeed = moveSpeed * liveMultiplier;

                        Vector2 step = dir * liveSpeed * Time.deltaTime;
                        Vector2 newPos = (Vector2)transform.position + step;
                        CellData newCell = gridManager.GetCellAtPosition(newPos);

                        // ?袁⑹삺 繹먮봿?좄퉪????類?탢??筌?獄?????猷?椰꾧퀡?, 獄쎻뫚堉????쏉㎗?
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

                    // ??????ル굝利???뽰젎??繹먮봿?졿에?燁삳똻???揶쏄퉮??
                    CellData endCell = gridManager.GetCellAtPosition(transform.position);
                    if (endCell != null && endCell.Depth > spawnDepth) deepDepthCounter++;
                    else deepDepthCounter = 0;
                }

                // ?類? ??뽰삂 ??0.5??wanderShootDuration) ??疫??????쉘 獄쏆뮇沅?????곷뻼
                // ???쉘?? 癰귣쵎???꾨뗀竊??곸몵嚥????젻 ??猷??????곸뱽 ?됰뗀以?諭곷릭筌왖 ??낅즲嚥???몃빍??
                yield return new WaitForSeconds(wanderShootDuration);
                StartCoroutine(FireOnePattern());
                yield return new WaitForSeconds(wanderRestDuration);
            }
        }
    }

    public void TakeDamage(int damage)
    {
        currentHp -= damage;

        // ?裕?[???뼎] ????獄쏆뮇??筌띿쉶???곕즲 ?癒?늾???⑥쥙????? ??낅즲嚥?疫꿸퀣???꾨뗀竊???띯뫁?????????
        if (spriteRenderer != null)
        {
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (damageTextPrefab != null)
        {
            float multiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;

            Vector3 scaledOffset = new Vector3(
                UnityEngine.Random.Range(textOffsetXMin, textOffsetXMax) * multiplier,
                UnityEngine.Random.Range(textOffsetYMin, textOffsetYMax) * multiplier,
                0f
            );

            DamageFloatingText floatingText = Instantiate(damageTextPrefab, transform.position + scaledOffset, Quaternion.identity);
            floatingText.Initialize(damage, gridManager, multiplier);
        }

        if (camController != null)
        {
            camController.AddShake(hitShakeIntensity, hitShakeDuration);
        }

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // ?裕?[???뼎] ?????깆몵嚥?筌욁룓苡??癒?늾??롫뮉 ?꾨뗀竊??
    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);
        if (spriteRenderer != null) spriteRenderer.color = originalSpriteColor;
    }

    private void Die()
    {
        if (deathEffectId != EffectId.None)
        {
            float multiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
            EffectManager.Spawn(deathEffectId, transform.position, multiplier);
        }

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
            currentPattern = patterns[Random.Range(0, patterns.Count)];
        }
        else
        {
            currentPattern = patterns[currentPatternIndex];
            currentPatternIndex = (currentPatternIndex + 1) % patterns.Count;
        }

        if (currentPattern != null) yield return StartCoroutine(currentPattern.Execute(this, patternContext));
    }

    private void OnDestroy()
    {
        patternContext.Cleanup();
        hostileRegistry?.Unregister(gameObject);
        hostileRegistry = null;
    }
}