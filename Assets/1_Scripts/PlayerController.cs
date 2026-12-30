using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 대시로 셀(깊이)을 넘을 때, 어느 쪽 벽이 깨지는지를 나누는 전환 구분.
/// (부모 쪽으로 나감 = Exit, 한 단계 더 깊은 쪽으로 들어감 = Enter)
/// </summary>
public enum DimensionTransition
{
    None,
    Exit,   // 상위(부모) 차원으로 나가는 전환
    Enter,  // 하위(한 단계 더 깊은) 차원으로 들어가는 전환
}

/// <summary>
/// 차원(깊이) 돌파 시 <see cref="HandleDimensionalBreak"/>에 넘기는 맥락.
/// <see cref="CellToBreak"/> / <see cref="BrokenDir"/> — 깨뜨릴 벽(Exit=나가는 면, Enter=들어가는 면).
/// <see cref="DashDirection"/> — 팬 탄막(파동)이 퍼질 기준 방향.
/// </summary>
public readonly struct DimensionBreakContext
{
    public readonly DimensionTransition Transition;
    public readonly CellData CellToBreak;
    public readonly WallDirection BrokenDir;
    public readonly Vector2 Position;
    public readonly Vector2 DashDirection;

    public DimensionBreakContext(DimensionTransition transition, CellData cellToBreak, WallDirection brokenDir, Vector2 position, Vector2 dashDirection)
    {
        Transition = transition;
        CellToBreak = cellToBreak;
        BrokenDir = brokenDir;
        Position = position;
        DashDirection = dashDirection;
    }
}

[RequireComponent(typeof(FractalScaler))]
[RequireComponent(typeof(PlayerInput))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float baseMoveSpeed = 5f;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private RunOrchestrator runOrchestrator;
    
    [Tooltip("대시 종료 직후 일정 시간 동안 보탤 이동 속도")]
    [SerializeField] private float postDashSpeedBonus = 4f;
    [Tooltip("대시 보너스 속도가 유지되는 시간(초)")]
    [SerializeField] private float postDashSpeedBonusDuration = 0.4f;
    
    [Header("Input Settings")]
    [Tooltip("대각 입력 시 짧은 유예 시간(초). 끊김 없이 8방 이동이 느껴지게 함")]
    [SerializeField] private float diagonalGracePeriod = 0.08f;
    
    [Header("Depth Transition Settings")]
    [Tooltip("깊이(스케일)가 내려갈 때 속도에 곱해 완화하는 지수(클수록 감속이 부드러움)")]
    [SerializeField] private float depthEntryResistance = 2.0f;

    [Header("Dash Settings (New)")]
    [Tooltip("대시 힘(가속). 실제 최대 속도는 FractalScaler 배율과 함께 스케일됨")]
    [SerializeField] private float dashForce = 30f;
    [Tooltip("대시 쿨다운(초)")]
    [SerializeField] private float dashCooldown = 1.0f;
    [SerializeField] private float normalFriction = 5f;
    [SerializeField] private float slideFriction = 10f;
    [SerializeField] private float breakDamping = 0.3f;
    
    [Header("Visual Feedback")]
    [Tooltip("대시 중 스프라이트 가로 늘림 배율(속도 방향에 맞춤)")]
    [SerializeField] private float dashStretchMultiplier = 1.5f;
    [Tooltip("대시 중 스프라이트 세로 으쓱(압축) 배율")]
    [SerializeField] private float dashSquashMultiplier = 0.5f;
    [Tooltip("대시 자세에서 보통 자세로 돌아오는 시각 복원 속도")]
    [SerializeField] private float visualRecoverySpeed = 20f;

    // ==========================================
    // 대시: TrailRenderer(잔상) on/off
    // ==========================================
    [Header("Dash Trail Settings")]
    [Tooltip("대시 시 사용할 TrailRenderer(없으면 무시)")]
    [SerializeField] private TrailRenderer dashTrail;
    [Tooltip("대시가 끝난 뒤 잔상을 끄기 전 유예 시간(초). 짧은 틱에서도 끊기지 않게 함")]
    [SerializeField] private float trailGraceTime = 0.1f;
    
    [Header("Skill Settings")]
    [SerializeField] private float riftRecoveryTime = 5f;
    [SerializeField] private GameObject playerWaveBulletPrefab;
    [SerializeField] private int waveBulletCount = 15;
    [Tooltip("차원 돌파 시 쏘는 파동 탄(부채꼴)의 전체 스프레드 각(도)")]
    [Range(10f, 360f)]
    [SerializeField] private float waveSpreadAngle = 180f;

    [Header("Feedback Settings")]
    [SerializeField] private float fireShakeIntensity = 5f;
    [SerializeField] private float fireShakeDuration = 0.2f;
    [SerializeField] private float choiceShatterScaleMultiplier = 2.5f;
    [SerializeField] private float choiceShatterSpeedMultiplier = 2.0f;
    
    [Header("Damage Feedback Settings")]
    [SerializeField] private float damageShakeIntensity = 5f;
    [SerializeField] private float damageShakeDuration = 0.2f;
    [SerializeField] private float damageFlashInterval = 0.1f;
    
    [Header("Hitstop Settings")]
    [SerializeField] private float hitstopDuration = 0.05f;
    [Range(0f, 1f)]
    [SerializeField] private float hitstopTimeScale = 0f;
    [SerializeField] private Color wallBreakHitstopColor = Color.white;

    // --- State Variables ---
    private float baselineMoveSpeed;
    private bool dashEndPending = false;
    private float currentSpeedBonusTimer = 0f;
    private float currentDashCooldownTimer = 0f;
    private float diagonalGraceTimer = 0f;
    private float currentTrailGraceTimer = 0f; // 잔상 끄기 전 남은 유예 시간

    private bool isDashing = false;
    private bool isSliding = false;
    private bool isScriptedMotion = false;
    
    private int currentDepth;
    private CellData dashStartCell;
    private Vector3 originalScale; 
    private float lastMultiplier = -1f;
    private Vector2 lastInputDirection = Vector2.up;
    private Vector2 currentVelocity;

    private float originalTrailWidth;
    private int waveBulletDamageBonus;
    private float waveBulletSpeedBonus;
    private float waveBulletScaleBonus;
    private int waveBulletCountDivisor = 1;

    // --- Components ---
    private FractalScaler fractalScaler;
    private CameraController camController; 
    private PlayerFractalHealth playerHealth;
    private PlayerInput input;
    private SpriteRenderer spriteRenderer;
    private PlayerFragmentCritSettings fragmentCritSettings;

    private static int _nextAttackId;
    private Coroutine hitstopCoroutine; 
    private Coroutine damageFlashCoroutine;
    private Color originalColorValue;
    private int previousHearts;

    public Vector2 Velocity => currentVelocity;
    public bool IsCharging => false; 
    public float ChargeRatio => 0f;
    public bool IsDashing => isDashing;
    public Vector2 InputDirection => GetInputDirection();
    
    public float MoveSpeed => baseMoveSpeed;
    public int WaveBulletCount => Mathf.Max(1, waveBulletCount / Mathf.Max(1, waveBulletCountDivisor));
    public float WaveSpreadAngle => waveSpreadAngle;
    public int WaveBulletDamageBonus => waveBulletDamageBonus;

    public void AddMoveSpeed(float amount) => baseMoveSpeed = Mathf.Max(0f, baseMoveSpeed + amount);
    public void AddWaveBulletCount(int amount) => waveBulletCount = Mathf.Max(0, waveBulletCount + amount);
    public void SetWaveBulletCount(int count) => waveBulletCount = Mathf.Max(1, count);
    public void SetWaveBulletCountDivisor(int divisor) => waveBulletCountDivisor = Mathf.Max(1, divisor);
    public void SetWaveSpreadAngle(float angle) => waveSpreadAngle = Mathf.Clamp(angle, 5f, 360f);
    public void AddWaveBulletDamage(int amount) => waveBulletDamageBonus += amount;
    public void AddWaveBulletSpeed(float amount) => waveBulletSpeedBonus += amount;
    public void AddWaveBulletScale(float amount) => waveBulletScaleBonus += amount;

    private float DashSpeedRatio => baselineMoveSpeed > 0f ? baseMoveSpeed / baselineMoveSpeed : 1f;

    private void Start()
    {
        baselineMoveSpeed = baseMoveSpeed;
        originalScale = transform.localScale;

        if (gridManager == null) gridManager = FindFirstObjectByType<GridManager>();
        if (runOrchestrator == null) runOrchestrator = FindFirstObjectByType<RunOrchestrator>();

        fractalScaler = GetComponent<FractalScaler>();
        fragmentCritSettings = GetComponent<PlayerFragmentCritSettings>();

        if (gridManager != null) fractalScaler.Initialize(gridManager);

        lastMultiplier = fractalScaler.CurrentMultiplier;
        camController = FindFirstObjectByType<CameraController>();

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) originalColorValue = spriteRenderer.color;

        playerHealth = GetComponent<PlayerFractalHealth>();
        if (playerHealth != null)
        {
            previousHearts = playerHealth.CurrentHearts;
            playerHealth.OnHeartsChanged += HandleHeartsChanged;
        }

        input = GetComponent<PlayerInput>();
        input.OnChargePressed += HandleChargePressed;

        if (dashTrail != null)
        {
            originalTrailWidth = dashTrail.widthMultiplier;
            dashTrail.emitting = false;
        }
    }

    private void Update()
    {
        if (isScriptedMotion) return;

        if (currentDashCooldownTimer > 0f) currentDashCooldownTimer -= Time.deltaTime;

        Vector2 currentInput = GetInputDirection();
        if (currentInput != Vector2.zero)
        {
            bool isDiagonal = Mathf.Abs(currentInput.x) > 0.1f && Mathf.Abs(currentInput.y) > 0.1f;
            if (isDiagonal)
            {
                lastInputDirection = currentInput;
                diagonalGraceTimer = diagonalGracePeriod;
            }
            else
            {
                if (diagonalGraceTimer > 0f) diagonalGraceTimer -= Time.deltaTime;
                else lastInputDirection = currentInput;
            }
        }
        else
        {
            diagonalGraceTimer = 0f;
        }

        UpdateCurrentDepth();

        float currentMulti = fractalScaler.CurrentMultiplier;
        if (lastMultiplier > 0f)
        {
            float scaleRatio = currentMulti / lastMultiplier; 
            if (scaleRatio < 0.999f) scaleRatio = Mathf.Pow(scaleRatio, depthEntryResistance);
            currentVelocity *= scaleRatio; 
        }
        lastMultiplier = currentMulti;

        HandleMovement();
        ClampToCombatArenaIfNeeded();
        ResolveChoiceCooldownWalls();

        ApplyFractalChoiceBlockingIfNeeded(false);
        CheckDimensionalBreak();

        // 모든 대시 판정(벽 파괴·스테이지 진입)이 끝난 후 대시 종료를 확정
        bool dashJustEnded = false;
        if (dashEndPending)
        {
            isDashing = false;
            isSliding = false;
            currentSpeedBonusTimer = postDashSpeedBonusDuration;
            dashEndPending = false;
            dashJustEnded = true;
        }

        if (dashJustEnded)
        {
            currentTrailGraceTimer = trailGraceTime;
        }

        if (!isDashing && currentTrailGraceTimer > 0f)
        {
            currentTrailGraceTimer -= Time.deltaTime;
            if (currentTrailGraceTimer <= 0f && dashTrail != null)
            {
                dashTrail.emitting = false;
            }
        }
    }

    private void LateUpdate()
    {
        // 1. 프랙탈(깊이)에 맞춰 전체 축척(몸+트레일) 동기화
        transform.localScale = originalScale * fractalScaler.CurrentMultiplier;

        // 2. 대시 느낌: 스프라이트만 늘/잡(회전·스쿼시)
        if (spriteRenderer != null)
        {
            Vector3 targetSpriteScale = Vector3.one;

            if (isDashing && currentVelocity.sqrMagnitude > 0.1f)
            {
                targetSpriteScale = new Vector3(dashStretchMultiplier, dashSquashMultiplier, 1f);
                float angle = Mathf.Atan2(currentVelocity.y, currentVelocity.x) * Mathf.Rad2Deg;
                spriteRenderer.transform.localRotation = Quaternion.Euler(0, 0, angle);
            }

            spriteRenderer.transform.localScale = Vector3.Lerp(spriteRenderer.transform.localScale, targetSpriteScale, visualRecoverySpeed * Time.deltaTime);
        }

        // 3. TrailRenderer 두께도 FractalScaler에 맞춤
        if (dashTrail != null)
        {
            dashTrail.widthMultiplier = originalTrailWidth * fractalScaler.CurrentMultiplier;
        }
    }

    private void HandleChargePressed()
    {
        if (isScriptedMotion) return;
        if (isDashing || isSliding || currentDashCooldownTimer > 0f) return;
        ExecuteDash();
    }

    private void ExecuteDash()
    {
        isDashing = true;
        isSliding = false;
        
        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.Dash);
        currentDashCooldownTimer = dashCooldown;

        dashStartCell = gridManager.GetCellAtPosition(transform.position);
        currentSpeedBonusTimer = 0f;

        Vector2 inputDir = GetInputDirection();
        if (inputDir == Vector2.zero) inputDir = lastInputDirection;

        currentVelocity = inputDir * (dashForce * DashSpeedRatio * fractalScaler.CurrentMultiplier);

        // 대시 시작: 잔상 켜기(이전에 남은 유예 타이머는 리셋)
        if (dashTrail != null)
        {
            dashTrail.emitting = true;
            currentTrailGraceTimer = 0f; 
        }
    }

    private void HandleMovement()
    {
        float currentBonus = 0f;
        if (!isDashing && currentSpeedBonusTimer > 0f)
        {
            currentSpeedBonusTimer -= Time.deltaTime;
            currentBonus = postDashSpeedBonus;
        }

        float actualSpeed = (baseMoveSpeed + currentBonus) * fractalScaler.CurrentMultiplier;

        if (isDashing)
        {
            float sr = DashSpeedRatio;
            float friction = (isSliding ? slideFriction : normalFriction) * sr;
            currentVelocity = Vector2.Lerp(currentVelocity, Vector2.zero, friction * Time.deltaTime);

            float dashEndSpeed = baselineMoveSpeed * fractalScaler.CurrentMultiplier;
            if (currentVelocity.magnitude < dashEndSpeed)
            {
                dashEndPending = true;
            }
        }
        else
        {
            Vector2 targetVelocity = GetInputDirection() * actualSpeed;
            currentVelocity = Vector2.Lerp(currentVelocity, targetVelocity, 15f * Time.deltaTime);
        }

        Vector2 frameDelta = currentVelocity * Time.deltaTime;
        float frameDistance = frameDelta.magnitude;

        float smallestCell = gridManager.MapBounds.width
                             / gridManager.RootGridCount.x
                             / Mathf.Pow(3, gridManager.maxDepth);
        float maxStep = smallestCell * 0.5f;

        int steps = (maxStep > 0f && frameDistance > maxStep)
            ? Mathf.Min(Mathf.CeilToInt(frameDistance / maxStep), 10)
            : 1;

        Vector2 stepDelta = frameDelta / steps;

        for (int i = 0; i < steps; i++)
        {
            Vector3 preMovePos = transform.position;
            CellData preMoveCell = gridManager.GetCellAtPosition(preMovePos);

            transform.Translate(stepDelta, Space.World);

            ClampToMapBounds();
            ClampToActiveRoomBounds();
            ClampAgainstInnerFractals(preMovePos, preMoveCell);
        }
    }

    private void ClampToActiveRoomBounds()
    {
        if (isDashing || isSliding) return;

        CellData currentCell = gridManager.GetCellAtPosition(transform.position);
        if (currentCell == null || currentCell.Depth <= 0) return;

        Rect roomBounds = currentCell.ParentBounds; 
        Vector3 pos = transform.position;
        float padding = fractalScaler.VisualScale * 0.5f;
        const float eps = 0.01f;

        bool isAtLeftEdge = Mathf.Abs(currentCell.Bounds.xMin - roomBounds.xMin) < eps;
        bool isAtRightEdge = Mathf.Abs(currentCell.Bounds.xMax - roomBounds.xMax) < eps;
        bool isAtBottomEdge = Mathf.Abs(currentCell.Bounds.yMin - roomBounds.yMin) < eps;
        bool isAtTopEdge = Mathf.Abs(currentCell.Bounds.yMax - roomBounds.yMax) < eps;

        bool isLeftBroken = currentCell.Walls[(int)WallDirection.Left].IsShattered || currentCell.Walls[(int)WallDirection.Left].RecoveryTimer > 0f;
        bool isRightBroken = currentCell.Walls[(int)WallDirection.Right].IsShattered || currentCell.Walls[(int)WallDirection.Right].RecoveryTimer > 0f;
        bool isBottomBroken = currentCell.Walls[(int)WallDirection.Bottom].IsShattered || currentCell.Walls[(int)WallDirection.Bottom].RecoveryTimer > 0f;
        bool isTopBroken = currentCell.Walls[(int)WallDirection.Top].IsShattered || currentCell.Walls[(int)WallDirection.Top].RecoveryTimer > 0f;

        if (isAtLeftEdge && !isLeftBroken && pos.x < roomBounds.xMin + padding) pos.x = roomBounds.xMin + padding;
        if (isAtRightEdge && !isRightBroken && pos.x > roomBounds.xMax - padding) pos.x = roomBounds.xMax - padding;
        if (isAtBottomEdge && !isBottomBroken && pos.y < roomBounds.yMin + padding) pos.y = roomBounds.yMin + padding;
        if (isAtTopEdge && !isTopBroken && pos.y > roomBounds.yMax - padding) pos.y = roomBounds.yMax - padding;

        transform.position = pos;
    }

    private void ClampAgainstInnerFractals(Vector3 preMovePos, CellData preMoveCell)
    {
        if (isDashing || isSliding) return;
        if (preMoveCell == null) return;

        float radius = fractalScaler.VisualScale * 0.5f;
        Vector2 pos = transform.position;
        int refDepth = preMoveCell.Depth;

        _clampSeenCount = 0;
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iy = -1; iy <= 1; iy++)
            {
                Vector2 sample = new Vector2(pos.x + ix * radius, pos.y + iy * radius);
                CellData c = gridManager.GetCellAtPosition(sample);
                if (c == null || c.Depth <= refDepth) continue;

                bool isNew = true;
                for (int i = 0; i < _clampSeenCount; i++)
                {
                    if (_clampSeen[i] == c) { isNew = false; break; }
                }
                if (!isNew) continue;
                _clampSeen[_clampSeenCount++] = c;

                ResolveCircleVsDeeperCell(ref pos, c, radius);
            }
        }

        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    }

    private readonly CellData[] _clampSeen = new CellData[9];
    private int _clampSeenCount;

    private void ResolveCircleVsDeeperCell(ref Vector2 pos, CellData cell, float radius)
    {
        Rect b = cell.Bounds;
        bool insideX = pos.x > b.xMin && pos.x < b.xMax;
        bool insideY = pos.y > b.yMin && pos.y < b.yMax;

        if (insideX && insideY)
        {
            // 셀 안+벽이 뚫림: 상위(얕은) 셀에 완전히 들어가 있는 취급(막힘 없음)
            if (IsWallOpen(cell, WallDirection.Top) || IsWallOpen(cell, WallDirection.Bottom)
                || IsWallOpen(cell, WallDirection.Left) || IsWallOpen(cell, WallDirection.Right))
                return;

            // 셀 안+벽 막힘: 가장 가까운 쪽 밖으로 밀어냄(모서리도 처리)
            float dL = pos.x - b.xMin;
            float dR = b.xMax - pos.x;
            float dBo = pos.y - b.yMin;
            float dTo = b.yMax - pos.y;
            float m = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dBo, dTo));
            if (m == dL) { pos.x = b.xMin - radius; if (currentVelocity.x > 0f) currentVelocity.x = 0f; }
            else if (m == dR) { pos.x = b.xMax + radius; if (currentVelocity.x < 0f) currentVelocity.x = 0f; }
            else if (m == dBo) { pos.y = b.yMin - radius; if (currentVelocity.y > 0f) currentVelocity.y = 0f; }
            else { pos.y = b.yMax + radius; if (currentVelocity.y < 0f) currentVelocity.y = 0f; }
            return;
        }

        // 셀 밖: 원-박스(AABB) 최근접
        float cx = Mathf.Clamp(pos.x, b.xMin, b.xMax);
        float cy = Mathf.Clamp(pos.y, b.yMin, b.yMax);
        float dx = pos.x - cx;
        float dy = pos.y - cy;
        float distSq = dx * dx + dy * dy;
        if (distSq >= radius * radius) return;

        // 박스 가장자리(면) 쪽
        WallDirection facing;
        if (!insideX && insideY)
            facing = (pos.x < b.xMin) ? WallDirection.Left : WallDirection.Right;
        else if (insideX && !insideY)
            facing = (pos.y < b.yMin) ? WallDirection.Bottom : WallDirection.Top;
        else
        {
            // 모서리: 더 가깝다고 판정된 축(거리)으로 면 선택
            if (Mathf.Abs(dx) < Mathf.Abs(dy))
                facing = (pos.x < b.xMin) ? WallDirection.Left : WallDirection.Right;
            else
                facing = (pos.y < b.yMin) ? WallDirection.Bottom : WallDirection.Top;
        }

        if (IsWallOpen(cell, facing)) return;

        // 연속 충돌: 법선 투영해 분리(벽 쪽으로 밀릴 수 있게 속도 절제)
        float dist = Mathf.Sqrt(distSq);
        if (dist > 1e-4f)
        {
            float nx = dx / dist;
            float ny = dy / dist;
            float overlap = radius - dist;
            pos.x += nx * overlap;
            pos.y += ny * overlap;

            // (nx,ny) 쪽(침범 방향)으로 들어가는 속도만 제거
            float vn = currentVelocity.x * nx + currentVelocity.y * ny;
            if (vn < 0f)
            {
                currentVelocity.x -= nx * vn;
                currentVelocity.y -= ny * vn;
            }
        }
        else
        {
            // 중심과 박스 겹침(거의 0): 면 push로 분리
            switch (facing)
            {
                case WallDirection.Left: pos.x = b.xMin - radius; if (currentVelocity.x > 0f) currentVelocity.x = 0f; break;
                case WallDirection.Right: pos.x = b.xMax + radius; if (currentVelocity.x < 0f) currentVelocity.x = 0f; break;
                case WallDirection.Bottom: pos.y = b.yMin - radius; if (currentVelocity.y > 0f) currentVelocity.y = 0f; break;
                case WallDirection.Top: pos.y = b.yMax + radius; if (currentVelocity.y < 0f) currentVelocity.y = 0f; break;
            }
        }
    }

    private static bool IsWallOpen(CellData cell, WallDirection dir)
    {
        CellData.WallState w = cell.Walls[(int)dir];
        return w.IsShattered || w.RecoveryTimer > 0f;
    }

    /// <summary>
    /// 전투(잡몹/보스) 중에는 현재 아레나 Rect 밖으로 나가지 못하도록 플레이어를 클램프합니다.
    /// 이 규칙 덕분에 대시로 상위 Depth(아레나 바깥)로 빠져나가는 경로가 막혀,
    /// 아레나 테두리가 보스전처럼 "절대 지나갈 수 없는 빨간 경계"로 일관되게 작동합니다.
    /// </summary>
    private void ClampToCombatArenaIfNeeded()
    {
        if (runOrchestrator == null || !runOrchestrator.IsCombatArenaLocked) return;

        Rect r = runOrchestrator.CurrentArenaWorldRect;
        if (r.width <= 0f || r.height <= 0f) return;

        Vector3 p = transform.position;
        float padding = fractalScaler.VisualScale * 0.5f;
        p.x = Mathf.Clamp(p.x, r.xMin + padding, r.xMax - padding);
        p.y = Mathf.Clamp(p.y, r.yMin + padding, r.yMax - padding);
        transform.position = p;
    }

    private void ResolveChoiceCooldownWalls()
    {
        if (runOrchestrator == null || !runOrchestrator.IsChoiceCooldownActive) return;

        IReadOnlyList<Rect> rects = runOrchestrator.ChoiceRects;
        if (rects == null || rects.Count == 0) return;

        float radius = fractalScaler.VisualScale * 0.5f;
        Vector2 pos = transform.position;

        for (int r = 0; r < rects.Count; r++)
            ResolveCircleVsBlockingRect(ref pos, rects[r], radius);

        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    }

    private void ResolveCircleVsBlockingRect(ref Vector2 pos, Rect b, float radius)
    {
        bool insideX = pos.x > b.xMin && pos.x < b.xMax;
        bool insideY = pos.y > b.yMin && pos.y < b.yMax;

        if (insideX && insideY)
        {
            float dL = pos.x - b.xMin;
            float dR = b.xMax - pos.x;
            float dBo = pos.y - b.yMin;
            float dTo = b.yMax - pos.y;
            float m = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dBo, dTo));
            if (m == dL) { pos.x = b.xMin - radius; if (currentVelocity.x > 0f) currentVelocity.x = 0f; }
            else if (m == dR) { pos.x = b.xMax + radius; if (currentVelocity.x < 0f) currentVelocity.x = 0f; }
            else if (m == dBo) { pos.y = b.yMin - radius; if (currentVelocity.y > 0f) currentVelocity.y = 0f; }
            else { pos.y = b.yMax + radius; if (currentVelocity.y < 0f) currentVelocity.y = 0f; }
            return;
        }

        float cx = Mathf.Clamp(pos.x, b.xMin, b.xMax);
        float cy = Mathf.Clamp(pos.y, b.yMin, b.yMax);
        float dx = pos.x - cx;
        float dy = pos.y - cy;
        float distSq = dx * dx + dy * dy;
        if (distSq >= radius * radius) return;

        float dist = Mathf.Sqrt(distSq);
        if (dist > 1e-4f)
        {
            float nx = dx / dist;
            float ny = dy / dist;
            float overlap = radius - dist;
            pos.x += nx * overlap;
            pos.y += ny * overlap;

            float vn = currentVelocity.x * nx + currentVelocity.y * ny;
            if (vn < 0f)
            {
                currentVelocity.x -= nx * vn;
                currentVelocity.y -= ny * vn;
            }
        }
        else
        {
            WallDirection facing;
            if (!insideX && insideY)
                facing = (pos.x < b.xMin) ? WallDirection.Left : WallDirection.Right;
            else if (insideX)
                facing = (pos.y < b.yMin) ? WallDirection.Bottom : WallDirection.Top;
            else
                facing = Mathf.Abs(dx) < Mathf.Abs(dy)
                    ? ((pos.x < b.xMin) ? WallDirection.Left : WallDirection.Right)
                    : ((pos.y < b.yMin) ? WallDirection.Bottom : WallDirection.Top);

            switch (facing)
            {
                case WallDirection.Left: pos.x = b.xMin - radius; if (currentVelocity.x > 0f) currentVelocity.x = 0f; break;
                case WallDirection.Right: pos.x = b.xMax + radius; if (currentVelocity.x < 0f) currentVelocity.x = 0f; break;
                case WallDirection.Bottom: pos.y = b.yMin - radius; if (currentVelocity.y > 0f) currentVelocity.y = 0f; break;
                case WallDirection.Top: pos.y = b.yMax + radius; if (currentVelocity.y < 0f) currentVelocity.y = 0f; break;
            }
        }
    }

    private void ApplyFractalChoiceBlockingIfNeeded(bool dashJustEnded)
    {
        if (runOrchestrator == null) return;
        if (!runOrchestrator.IsWaitingFractalChoice && !runOrchestrator.IsWaitingPostBossFractalDash) return;

        Vector3 pos = transform.position;
        runOrchestrator.ApplyFractalChoicePlayerPhysics(ref pos, dashJustEnded, isDashing);
        transform.position = pos;
    }

    private void UpdateCurrentDepth()
    {
        CellData cell = gridManager.GetCellAtPosition(transform.position);
        currentDepth = cell != null ? cell.Depth : 0;
    }

    private Vector2 GetInputDirection()
    {
        return input != null ? input.Move.normalized : Vector2.zero;
    }

    private void CheckDimensionalBreak()
    {
        if (!isDashing || isSliding || dashStartCell == null) return;

        CellData currentCell = gridManager.GetCellAtPosition(transform.position);
        if (currentCell == null || currentCell == dashStartCell) return;

        DimensionTransition transition = ResolveTransition(dashStartCell, currentCell);
        if (transition != DimensionTransition.None)
        {
            // Exit: 이전(상위) 셀의 벽을 깬다. Enter: 더 깊은 셀의 맞은편 벽을 깬다.
            CellData cellToBreak = transition == DimensionTransition.Exit ? dashStartCell : currentCell;
            WallDirection brokenDir = GetOuterWallDirection(cellToBreak, transform.position);

            if (!cellToBreak.Walls[(int)brokenDir].IsShattered)
            {
                Vector2 dashDir = currentVelocity.sqrMagnitude > 0.0001f
                    ? currentVelocity.normalized
                    : lastInputDirection;
                var ctx = new DimensionBreakContext(transition, cellToBreak, brokenDir, transform.position, dashDir);
                HandleDimensionalBreak(ctx);
            }
        }

        dashStartCell = currentCell;
    }

    private DimensionTransition ResolveTransition(CellData from, CellData to)
    {
        if (from == null || to == null || from == to) return DimensionTransition.None;
        // 깊이 감소 = Exit (한 단계 위로, 엄밀한 부등호)
        if (to.Depth < from.Depth) return DimensionTransition.Exit;
        // 정확히 1만 깊어질 때만 Enter(건너뛴 깊이 전환은 무시)
        if (to.Depth == from.Depth + 1) return DimensionTransition.Enter;
        return DimensionTransition.None;
    }

    private WallDirection GetOuterWallDirection(CellData cell, Vector3 playerPos)
    {
        Rect cb = cell.Bounds;
        Rect pb = cell.ParentBounds;
        const float tol = 0.5f;

        bool leftOuter  = Mathf.Abs(cb.xMin - pb.xMin) < tol;
        bool rightOuter = Mathf.Abs(cb.xMax - pb.xMax) < tol;
        bool bottomOuter= Mathf.Abs(cb.yMin - pb.yMin) < tol;
        bool topOuter   = Mathf.Abs(cb.yMax - pb.yMax) < tol;

        float bestDist = float.MaxValue;
        WallDirection bestDir = WallDirection.Left;

        if (leftOuter)   { float d = Mathf.Abs(playerPos.x - cb.xMin); if (d < bestDist) { bestDist = d; bestDir = WallDirection.Left; } }
        if (rightOuter)  { float d = Mathf.Abs(playerPos.x - cb.xMax); if (d < bestDist) { bestDist = d; bestDir = WallDirection.Right; } }
        if (bottomOuter) { float d = Mathf.Abs(playerPos.y - cb.yMin); if (d < bestDist) { bestDist = d; bestDir = WallDirection.Bottom; } }
        if (topOuter)    { float d = Mathf.Abs(playerPos.y - cb.yMax); if (d < bestDist) { bestDist = d; bestDir = WallDirection.Top; } }

        if (bestDist < float.MaxValue) return bestDir;

        float dx = playerPos.x - cb.center.x;
        float dy = playerPos.y - cb.center.y;
        float normX = dx / (cb.width / 2f);
        float normY = dy / (cb.height / 2f);
        if (Mathf.Abs(normX) > Mathf.Abs(normY)) return normX > 0 ? WallDirection.Right : WallDirection.Left;
        else return normY > 0 ? WallDirection.Top : WallDirection.Bottom;
    }

    private void HandleDimensionalBreak(DimensionBreakContext ctx)
    {
        isSliding = true;
        currentVelocity *= breakDamping;

        // 시각(카메라) + 탄(Exit/Enter 공통, ctx.Transition은 셀/벽 로직)
        if (playerWaveBulletPrefab != null)
        {
            SpawnAttackFan(ctx.Position, ctx.DashDirection);
            if (camController != null)
            {
                camController.AddShake(fireShakeIntensity, fireShakeDuration);
                camController.TriggerDimensionalRipple();
            }
        }

        gridManager.BreakSpecificWall(ctx.CellToBreak, ctx.BrokenDir, riftRecoveryTime);
        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.GridBreak);

        Transform cellVisualTransform = gridManager.transform.Find(ctx.CellToBreak.CellID);
        if (cellVisualTransform != null)
        {
            CellVisual cv = cellVisualTransform.GetComponent<CellVisual>();
            if (cv != null) cv.TriggerWobble(ctx.DashDirection);
        }

        TriggerHitstop();
    }

    private void TriggerHitstop()
    {
        if (hitstopDuration <= 0f) return;
        if (hitstopCoroutine != null) StopCoroutine(hitstopCoroutine);
        hitstopCoroutine = StartCoroutine(HitstopRoutine());
    }

    private IEnumerator HitstopRoutine()
    {
        Time.timeScale = hitstopTimeScale;

        if (spriteRenderer != null)
            spriteRenderer.color = wallBreakHitstopColor;
        
        yield return new WaitForSecondsRealtime(hitstopDuration);
        
        if (spriteRenderer != null) spriteRenderer.color = originalColorValue;

        Time.timeScale = 1f;
        hitstopCoroutine = null;
    }

    private void OnDisable()
    {
        if (hitstopCoroutine != null)
        {
            StopCoroutine(hitstopCoroutine);
            hitstopCoroutine = null;
        }
        if (spriteRenderer != null) spriteRenderer.color = originalColorValue;
        if (Time.timeScale != 1f) Time.timeScale = 1f;
    }

    /// <summary>
    /// origin을 중심으로 forward를 정면으로 두고 양옆으로 부채꼴 탄을 쏨.
    /// Exit/Enter에 관계없이 대시 방향 기준으로 파동(팬)을 펼침.
    /// </summary>
    private void SpawnAttackFan(Vector2 origin, Vector2 forward)
    {
        int bulletCount = WaveBulletCount;
        if (playerWaveBulletPrefab == null || bulletCount <= 0) return;
        if (forward.sqrMagnitude < 0.0001f) forward = lastInputDirection;

        int attackId = ++_nextAttackId;

        float baseAngle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
        float startAngle = baseAngle - (waveSpreadAngle / 2f);
        float angleStep = bulletCount > 1 ? waveSpreadAngle / (bulletCount - 1) : 0f;

        for (int i = 0; i < bulletCount; i++)
        {
            float angle = (startAngle + angleStep * i) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            GameObject bulletObj = Instantiate(playerWaveBulletPrefab, origin, Quaternion.identity);
            PlayerWaveBullet bullet = bulletObj.GetComponent<PlayerWaveBullet>();
            bullet.Initialize(dir, gridManager, 1f + waveBulletScaleBonus, 1f + waveBulletSpeedBonus, attackId);
            if (waveBulletDamageBonus > 0) bullet.AddDamage(waveBulletDamageBonus);
            fragmentCritSettings?.ApplyIfCritical(bullet);
        }
    }

    private void ClampToMapBounds()
    {
        Rect bounds = gridManager.MapBounds;
        Vector3 pos = transform.position;
        float padding = fractalScaler.VisualScale * 0.5f;

        pos.x = Mathf.Clamp(pos.x, bounds.xMin + padding, bounds.xMax - padding);
        pos.y = Mathf.Clamp(pos.y, bounds.yMin + padding, bounds.yMax - padding);
        transform.position = pos;
    }
    
    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnHeartsChanged -= HandleHeartsChanged;
        if (input != null) input.OnChargePressed -= HandleChargePressed;
    }

    private void HandleHeartsChanged(int current, int max)
    {
        if (current < previousHearts) TriggerDamageFeedback();
        previousHearts = current;
    }
    
    private void TriggerDamageFeedback()
    {
        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.PlayerHit);

        if (camController != null) camController.AddShake(damageShakeIntensity, damageShakeDuration);

        if (damageFlashCoroutine != null)
        {
            StopCoroutine(damageFlashCoroutine);
            if (spriteRenderer != null) spriteRenderer.enabled = true;
        }

        if (playerHealth != null)
        {
            damageFlashCoroutine = StartCoroutine(DamageFlashRoutine(playerHealth.InvincibilitySeconds));
        }
    }

    private IEnumerator DamageFlashRoutine(float duration)
    {
        float timer = 0f;
        while (timer < duration)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = !spriteRenderer.enabled;
            yield return new WaitForSeconds(damageFlashInterval);
            timer += damageFlashInterval;
        }

        if (spriteRenderer != null) spriteRenderer.enabled = true;
        damageFlashCoroutine = null;
    }
    
    /// <summary>
    /// 대시/미끄러짐/속도 보너스를 끄고, 보스 UI 등에 맞게 움직임을 즉시 멈출 때.
    /// 외부에서 <c>isDashing && Contains(arena)</c> 같은 판정과 함께 쓰는 전제.
    /// TrailRenderer는 잔상 끄고 <see cref="TrailRenderer.Clear"/>까지 호출.
    /// </summary>
    public void CancelActiveMotion()
    {
        isDashing = false;
        isSliding = false;
        dashEndPending = false;
        currentVelocity = Vector2.zero;
        currentSpeedBonusTimer = 0f;
        dashStartCell = null;
        currentTrailGraceTimer = 0f;

        if (hitstopCoroutine != null)
        {
            StopCoroutine(hitstopCoroutine);
            hitstopCoroutine = null;
            if (spriteRenderer != null) spriteRenderer.color = originalColorValue;
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }

        if (dashTrail != null)
        {
            dashTrail.emitting = false;
            dashTrail.Clear();
        }
    }

    /// <summary>
    /// 컷신 등에서 입력 없이 <see cref="Transform.position"/>만 옮기는 동안
    /// 일반 이동/대시/충돌 로직을 막는다. 끄면 <c>false</c>로 복귀.
    /// </summary>
    public void SetScriptedMotion(bool active) => isScriptedMotion = active;

    public void TriggerChoiceEntryShatter(Color particleColor)
    {
        isSliding = true;
        currentVelocity *= breakDamping;

        Vector2 dashDir = currentVelocity.normalized;
        if (dashDir == Vector2.zero) 
        {
            Vector2 inputDir = GetInputDirection();
            dashDir = inputDir != Vector2.zero ? inputDir : lastInputDirection;
        }

        int bulletCount = WaveBulletCount;
        float baseAngle = Mathf.Atan2(dashDir.y, dashDir.x) * Mathf.Rad2Deg;
        float startAngle = baseAngle - (waveSpreadAngle / 2f);
        float angleStep = bulletCount > 1 ? waveSpreadAngle / (bulletCount - 1) : 0f;

        for (int i = 0; i < bulletCount; i++)
        {
            float angle = startAngle + (angleStep * i);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            GameObject bulletObj = Instantiate(playerWaveBulletPrefab, transform.position, Quaternion.identity);
            PlayerWaveBullet bullet = bulletObj.GetComponent<PlayerWaveBullet>();

            bullet.Initialize(dir, gridManager, choiceShatterScaleMultiplier, choiceShatterSpeedMultiplier);
            bullet.SetVisualOnly(particleColor);
        }

        if (camController != null) 
        {
            camController.AddShake(fireShakeIntensity, fireShakeDuration);
            camController.TriggerDimensionalRipple();
        }
        TriggerHitstop();
    }
}