using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum RunOrchestratorDebugKind
{
    RunBegan,
    FractalChoicePresented,
    CombatStarted,
    BossDefeated,
}

/// <summary>RunOrchestrator → Debugger 등 외부 수집기로만 전달. Detail 예: "initial", "after_mob_clear", "after_failed_combat_setup".</summary>
public readonly struct RunOrchestratorDebugPayload
{
    public RunOrchestratorDebugKind Kind { get; }
    public string StageName { get; }
    public int DungeonFloor { get; }
    public bool IsBoss { get; }
    public string Detail { get; }
    /// <summary>이벤트 발생 시 <see cref="Time.unscaledTime"/> (큐 처리 지연과 무관하게 구간 측정에 사용).</summary>
    public float UnscaledTime { get; }

    public RunOrchestratorDebugPayload(
        RunOrchestratorDebugKind kind,
        string stageName,
        int dungeonFloor,
        bool isBoss,
        string detail = null,
        float unscaledTime = 0f)
    {
        Kind = kind;
        StageName = stageName ?? string.Empty;
        DungeonFloor = dungeonFloor;
        IsBoss = isBoss;
        Detail = detail ?? string.Empty;
        UnscaledTime = unscaledTime;
    }
}

/// <summary>
/// 프랙탈 선택·전투·보스(depth3) 플로우:
/// 선택/공격 모두 3×3 한 겹(깊이 1). 한쪽에 들어가면 currentArenaRect만 사용(바깥 복귀 없음).
/// dungeonFloor 1~2: 진입 시 공격용 3×3 두 구역 + 잡몹(잡몹은 두 공격용 프랙탈 바깥 아레나에만 스폰). dungeonFloor 3: 보스만(그리드 depth/진입으로 보스 판단 안 함).
/// 보스 처치 후에는 플레이어가 아닌 칸에 새 3×3이 열리며, 그 칸은 대시로만 진입 가능합니다.
/// 진입 시 <see cref="onPostBossFractalDashEntered"/>로 맵 초기화 등을 연동하고, 이후 <see cref="ContinueRunAfterBossPresentation"/> 등으로 다음 런을 처리합니다.
/// (이벤트 리스너가 비어 있으면 자동으로 다음 런/스테이지로 이어 갑니다.)
/// 여러 스테이지를 이어 가려면 <see cref="RunFlowController"/>를 두고, 다음 스테이지도 <see cref="BeginRun(StageDefinition)"/>로
/// 맵을 초기 상태에서 재생성해 좌표/Depth를 초기화합니다.
/// 보스/잡몹/보스 층 구성은 모두 <see cref="StageDefinition"/>에서 가져옵니다.
/// </summary>
[RequireComponent(typeof(GridManager))]
public class RunOrchestrator : MonoBehaviour
{
    public static event Action<RunOrchestratorDebugPayload> OnStaticEvent;

    [SerializeField] private GridManager gridManager;
    [SerializeField] private Transform playerTransform;
    [Tooltip("할당하면 첫 런은 stages[0]으로 시작하고, 보스 처치 후에는 다음 StageDefinition으로 안쪽에서 이어 갑니다.")]
    [SerializeField] private RunFlowController runFlow;
    [SerializeField] private bool autoStart = true;

    [Tooltip("0이면 기본(2개). 양수면 선택 프랙탈을 그 수만큼 생성 시도합니다.")]
    [SerializeField] private int overrideChoiceCount = 0;

    public int OverrideChoiceCount
    {
        get => overrideChoiceCount;
        set => overrideChoiceCount = value;
    }

    /// <summary>보스 처치 후 생성할 선택용 프랙탈 수. 1이면 기존처럼 단일, 2 이상이면 복수 선택지.</summary>
    public int PostBossChoiceCount { get; set; } = 1;

    /// <summary>activeStage가 null이고 runFlow도 없을 때 사용하는 기본 보스 층.</summary>
    private const int DefaultBossDungeonFloor = 3;

    /// <summary>현재 런에 적용 중인 스테이지 정의. 보스/잡몹/보스 층 정보를 모두 여기서 읽어 옵니다.</summary>
    private StageDefinition activeStage;

    /// <summary>보스 처치 후 대시로 진입한 셀의 월드 Rect. <see cref="RunFlowController"/>가 다음 스테이지의 새 아레나로 사용합니다.</summary>
    public Rect PostBossDashEnteredRect { get; private set; }

    [Header("Boss victory")]
    [Tooltip("보스 전멸 직후 호출됩니다. (새 프랙탈 대시 진입 전까지의 짧은 연출 등)")]
    [SerializeField] private UnityEvent onBossDefeatedBeforeNextRun;

    [Tooltip("보스 처치 후 생긴 구역을 대시로 들어간 프레임에 호출됩니다. 맵 초기화(BeginRun)·스테이지 전환 등을 여기에 연결하세요.")]
    [SerializeField] private UnityEvent onPostBossFractalDashEntered;

    /// <summary>선택용 프랙탈이 제시되어 <see cref="Phase.WaitFractalChoice"/>로 전환된 직후 방출.</summary>
    public event System.Action<IReadOnlyList<Rect>> OnFractalChoicePresented;

    /// <summary>플레이어가 선택지 중 하나로 대시 진입해 선택이 확정된 순간 방출.</summary>
    public event System.Action<Rect> OnFractalChoiceEntered;

    /// <summary>잡몹 웨이브(보스가 아닌 전투)가 전멸한 순간 방출. 보스 클리어에는 방출되지 않습니다.</summary>
    public event System.Action OnMobWaveCleared;

    /// <summary>보스가 처치된 순간 방출. (포스트 보스 프랙탈 진입/증강 선택 이전 시점)</summary>
    public event System.Action OnBossDefeated;

    /// <summary>보스 처치 직후, 대시 전용 진입 구역(새 프랙탈)이 현재 아레나에 생겼을 때 방출. 복수 선택지를 지원합니다.</summary>
    public event System.Action<IReadOnlyList<Rect>> OnPostBossFractalPresented;

    /// <summary>보스 처치 후 새 프랙탈에 대시로 진입이 확정된 순간 방출. (rect, chosenIndex)</summary>
    public event System.Action<Rect, int> OnPostBossFractalEntered;

    private HostileRegistry hostileRegistry;
    private Transform hostileRoot;
    private CameraController mainCamController;

    private enum Phase
    {
        Idle,
        WaitFractalChoice,
        Combat,
        /// <summary>보스 격파 후 새 프랙탈 구역이 열렸고, 대시로만 진입 가능한 대기.</summary>
        WaitPostBossFractalDash,
        /// <summary>보스 격파 후(대시 진입 후) 다음 <see cref="BeginRun"/> 전. 승리 연출 구간.</summary>
        BossVictoryPresentation
    }

    private Phase phase = Phase.Idle;

    private readonly List<Rect> choiceRects = new List<Rect>();
    private Rect currentArenaRect;

    /// <summary>첫 전투=1. 전멸 시 +1. bossDungeonFloor 이상이면 다음 진입에서 보스.</summary>
    private int dungeonFloor = 1;

    /// <summary>3×3 분할 직전 부모 스냅샷 + 생성된 9칸. 제거 시 <see cref="GridManager.RevertSubdividedCell"/>로 복원.</summary>
    private struct PendingFractal3x3
    {
        public CellData ParentRestore;
        public List<CellData> SubCells;
    }

    private readonly List<PendingFractal3x3> choiceBranches = new List<PendingFractal3x3>();

    /// <summary>
    /// 잡몹 스테이지에서만 사용. 공격용 3×3 "장식" 서브 아레나들.
    /// 랜덤 경로에서는 항상 2개(기존 combatA/combatB), 고정 레이아웃 경로에서는
    /// <see cref="FixedArenaLayout"/>의 <see cref="ArenaSlotKind.SubArena"/> 슬롯 수만큼(0~9) 누적됩니다.
    /// 리스트 순서는 생성 순서이며, 전투 종료 시 <see cref="RevertCombatFractal"/>가 순회해 전부 복원합니다.
    /// </summary>
    private readonly List<PendingFractal3x3> combatCells = new List<PendingFractal3x3>();

    private bool lastWaveWasBoss;

    [Header("선택 쿨다운")]
    [Tooltip("선택 프랙탈이 제시된 후 대시로 진입할 수 없는 시간(초). 실수 방지용.")]
    [SerializeField] private float choiceEntryDelay = 1f;
    private float choicePresentedTime = -100f;

    public int DungeonFloor => dungeonFloor;

    /// <summary>보스 전투 중이면 true. Depth3 리프 영역(현재 아레나) 밖으로 나가 상위 깊이로 빠지는 것을 막기 위해 사용합니다.</summary>
    public bool IsBossCombatPhase => phase == Phase.Combat && lastWaveWasBoss;

    /// <summary>
    /// 잡몹/보스를 가리지 않고 전투 중이면 true.
    /// 전투 동안에는 플레이어가 현재 아레나(<see cref="CurrentArenaWorldRect"/>) 밖으로 나가 상위 Depth로 빠지지 못하도록
    /// 클램프/테두리 표시에 공통으로 사용합니다.
    /// </summary>
    public bool IsCombatArenaLocked => phase == Phase.Combat;

    /// <summary>현재 전투/보스가 일어나는 프랙탈 구역(월드 Rect). 보스 시 Depth3 타일이 채우는 바깥 경계와 동일합니다.</summary>
    public Rect CurrentArenaWorldRect => currentArenaRect;

    /// <summary>선택 프랙탈이 제시된 직후 쿨다운이 남아 있으면 true. 일반 증강과 핵심 증강 모두 적용.</summary>
    public bool IsChoiceCooldownActive =>
        (phase == Phase.WaitFractalChoice || phase == Phase.WaitPostBossFractalDash)
        && Time.unscaledTime - choicePresentedTime < choiceEntryDelay;

    /// <summary>현재 제시 중인 선택 프랙탈 Rect 목록.</summary>
    public IReadOnlyList<Rect> ChoiceRects => choiceRects;

    private string GetActiveStageName() => activeStage != null ? activeStage.name : string.Empty;

    private void RaiseStaticDebug(RunOrchestratorDebugKind kind, string detail = null, int? dungeonFloorOverride = null, bool isBoss = false)
    {
        int floor = dungeonFloorOverride ?? dungeonFloor;
        OnStaticEvent?.Invoke(
            new RunOrchestratorDebugPayload(kind, GetActiveStageName(), floor, isBoss, detail, Time.unscaledTime));
    }

    private void RaiseCombatStartedTelemetry(bool isBoss) => RaiseStaticDebug(RunOrchestratorDebugKind.CombatStarted, "entered", null, isBoss);

    private void Awake()
    {
        if (gridManager == null)
            gridManager = GetComponent<GridManager>();

        hostileRegistry = new HostileRegistry();

        var rootGo = new GameObject("RuntimeHostiles");
        rootGo.transform.SetParent(transform);
        hostileRoot = rootGo.transform;
        
        mainCamController = FindFirstObjectByType<CameraController>();
    }

    private void OnEnable()
    {
        if (hostileRegistry != null)
            hostileRegistry.OnAllHostilesCleared += OnAllHostilesCleared;
    }

    private void OnDisable()
    {
        if (hostileRegistry != null)
            hostileRegistry.OnAllHostilesCleared -= OnAllHostilesCleared;
    }

    private void Start()
    {
        if (!autoStart)
            return;
        if (runFlow != null)
            runFlow.NotifyOrchestratorAutoStart(this);
        else
            BeginRun();
    }

    /// <summary>분기 선택 대기 중이면 true. 플레이어 쪽에서 대시 종료·밀어내기에 사용합니다.</summary>
    public bool IsWaitingFractalChoice => phase == Phase.WaitFractalChoice;

    /// <summary>보스 처치 후 대시 전용 구역 진입 대기(스테이지 선택과 동일한 돌진 게이트)이면 true.</summary>
    public bool IsWaitingPostBossFractalDash => phase == Phase.WaitPostBossFractalDash;

    /// <summary>보스를 잡은 뒤(대시 구역 진입 후) 맵 리셋 전 연출 단계이면 true.</summary>
    public bool IsBossVictoryPresentation => phase == Phase.BossVictoryPresentation;

    /// <summary>
    /// 선택 구역은 대시로 끝난 프레임에만 진입 처리하고, 그 외에는 벽처럼 밀어냅니다.
    /// PlayerController 등 이동 후 호출하세요.
    /// </summary>
    public void ApplyFractalChoicePlayerPhysics(ref Vector3 worldPosition, bool dashJustEnded, bool isDashingNow)
    {
        if (gridManager == null)
            return;

        const float edgePad = 0.02f;

        if (phase == Phase.WaitPostBossFractalDash)
        {
            // 일반 증강과 동일하게 N초 진입 쿨다운. 보스 처치 직후 들고 있던 입력으로 실수로
            // 핵심 증강이 즉시 선택되는 것을 방지.
            bool postBossCooldownActive = Time.unscaledTime - choicePresentedTime < choiceEntryDelay;
            if (postBossCooldownActive)
            {
                if (!isDashingNow)
                    worldPosition = FractalChoiceEntryGate.PushOutsideBlockingRects(worldPosition, choiceRects, edgePad);
                return;
            }

            if (isDashingNow
                && FractalChoiceEntryGate.TryGetEnteredChoiceRect(worldPosition, choiceRects, out int postBossIndex))
            {
                ConfirmPostBossFractalDashEntry(postBossIndex);
                return;
            }

            if (!isDashingNow)
                worldPosition = FractalChoiceEntryGate.PushOutsideBlockingRects(worldPosition, choiceRects, edgePad);
            return;
        }

        if (phase != Phase.WaitFractalChoice)
            return;

        bool cooldownActive = Time.unscaledTime - choicePresentedTime < choiceEntryDelay;
        if (cooldownActive)
            return;

        if (isDashingNow
            && FractalChoiceEntryGate.TryGetEnteredChoiceRect(worldPosition, choiceRects, out int enteredIndex))
        {
            EnterChosenRegion(enteredIndex);
            return;
        }

        if (!isDashingNow)
            worldPosition = FractalChoiceEntryGate.PushOutsideBlockingRects(worldPosition, choiceRects, edgePad);
    }

    public void BeginRun()
    {
        BeginRun(null);
    }

    /// <param name="stage">null이면 인스펙터의 기본 보스/잡몹 구성을 사용합니다.</param>
    public void BeginRun(StageDefinition stage)
    {
        if (gridManager == null)
        {
            Debug.LogWarning("RunOrchestrator: GridManager가 없습니다.");
            return;
        }

        activeStage = stage;
        
        ApplyStageTheme(stage);

        phase = Phase.Idle;
        lastWaveWasBoss = false;
        combatCells.Clear();
        choiceRects.Clear();
        choiceBranches.Clear();
        PostBossDashEnteredRect = default;
        DestroyRuntimeHostiles();

        dungeonFloor = 1;

        gridManager.GenerateInitialMap();

        if (playerTransform != null)
        {
            Vector2 mapCenter = gridManager.MapBounds.center;
            Vector3 p = playerTransform.position;
            p.x = mapCenter.x;
            p.y = mapCenter.y;
            playerTransform.position = p;

            // 보스 후 대시 진입으로 이어진 스테이지 전환에서 잔여 대시 속도가
            // 새 WaitFractalChoice에서 즉시 선택지 진입을 트리거하지 않도록 초기화.
            if (playerTransform.TryGetComponent(out PlayerController pc))
                pc.CancelActiveMotion();

            // 💡 플레이어의 프랙탈 스케일도 새 depth에 맞춰 즉시 스냅.
            // 그렇지 않으면 이전 스테이지 말미(보스방 내부 등)의 작은 배율에서 새 스테이지의 배율로
            // 서서히 커지는 연출이 보여서, 플레이어가 "뿅 하고 생겨나는" 것처럼 보입니다.
            if (playerTransform.TryGetComponent(out FractalScaler playerScaler))
                playerScaler.SnapToTarget();

            // 💡 스테이지를 갈아끼우는 바로 이 프레임에 카메라 위치/줌을 한 번에 맞춥니다.
            // 그렇지 않으면 SmoothDamp 때문에 0.25초 동안 카메라가 서서히 줌아웃되며 따라가
            // "맵은 이미 바뀌었는데 카메라만 뒤따라오는" 부자연스러움이 남습니다.
            if (mainCamController != null)
                mainCamController.SnapToPlayer();
        }

        IReadOnlyList<CellData> hubs = gridManager.ChosenHubs;
        if (hubs == null || hubs.Count == 0)
        {
            Debug.LogWarning("RunOrchestrator: ChosenHubs가 비어 있습니다.");
            return;
        }

        if (hubs.Count < 2)
        {
            Debug.LogWarning("RunOrchestrator: 허브가 1개뿐입니다. 한 갈래만 사용합니다.");
            CellData only = hubs[0];
            PendingFractal3x3 branch = default;
            branch.ParentRestore = SnapshotCell(only);
            branch.SubCells = gridManager.BuildFractal3x3Only(only);
            choiceRects.Add(only.Bounds);
            choiceBranches.Add(branch);
            currentArenaRect = only.Bounds;
            phase = Phase.WaitFractalChoice;
            choicePresentedTime = Time.unscaledTime;
            OnFractalChoicePresented?.Invoke(choiceRects);
            RaiseStaticDebug(RunOrchestratorDebugKind.RunBegan, "map_ready", 1, false);
            RaiseStaticDebug(RunOrchestratorDebugKind.FractalChoicePresented, "initial", 1, false);
            return;
        }

        if (overrideChoiceCount > 2)
        {
            Vector2 excludePlayer = playerTransform != null ? (Vector2)playerTransform.position : Vector2.positiveInfinity;
            if (TryPickNCellsInRect(gridManager.MapBounds, overrideChoiceCount, excludePlayer, Vector2.positiveInfinity, out List<CellData> picked))
            {
                for (int i = 0; i < picked.Count; i++)
                {
                    PendingFractal3x3 branch = default;
                    branch.ParentRestore = SnapshotCell(picked[i]);
                    branch.SubCells = gridManager.BuildFractal3x3Only(picked[i]);
                    if (branch.SubCells == null) continue;
                    choiceRects.Add(picked[i].Bounds);
                    choiceBranches.Add(branch);
                }
            }
        }

        if (choiceRects.Count == 0)
        {
            for (int hi = 0; hi < Mathf.Min(hubs.Count, 2); hi++)
            {
                CellData hub = hubs[hi];
                PendingFractal3x3 branch = default;
                branch.ParentRestore = SnapshotCell(hub);
                branch.SubCells = gridManager.BuildFractal3x3Only(hub);
                choiceRects.Add(hub.Bounds);
                choiceBranches.Add(branch);
            }
        }

        phase = Phase.WaitFractalChoice;
        choicePresentedTime = Time.unscaledTime;
        OnFractalChoicePresented?.Invoke(choiceRects);
        RaiseStaticDebug(RunOrchestratorDebugKind.RunBegan, "map_ready", 1, false);
        RaiseStaticDebug(RunOrchestratorDebugKind.FractalChoicePresented, "initial", 1, false);
        Debug.Log($"선택용 프랙탈 {choiceRects.Count}개. 진입 전까지 적 없음.");
    }

    /// <summary>승리 연출이 끝난 뒤 다음 런을 시작합니다. 보스 격파 직후 단계에서만 동작합니다.</summary>
    public void ContinueRunAfterBossPresentation()
    {
        if (phase != Phase.BossVictoryPresentation)
            return;

        if (runFlow != null)
        {
            runFlow.ContinueAfterBossPresentation(this);
            return;
        }

        BeginRun();
    }

    private void EnterChosenRegion(int enteredIndex)
    {
        Rect entered = choiceRects[enteredIndex];

        if (playerTransform != null && playerTransform.TryGetComponent(out PlayerController pc))
        {
            GridVisual gv = gridManager.GetComponent<GridVisual>();
            Color choiceColor = gv != null ? gv.ChoiceHighlightColor : Color.cyan;
            pc.TriggerChoiceEntryShatter(choiceColor);
        }
        
        OnFractalChoiceEntered?.Invoke(entered);

        phase = Phase.Combat;

        for (int i = choiceBranches.Count - 1; i >= 0; i--)
        {
            if (i == enteredIndex) continue;
            if (i < choiceRects.Count) DestroyHostilesInRect(choiceRects[i]);
            if (choiceBranches[i].SubCells != null)
                gridManager.RevertSubdividedCell(choiceBranches[i].ParentRestore, choiceBranches[i].SubCells);
        }

        currentArenaRect = entered;

        if (dungeonFloor >= EffectiveBossDungeonFloor())
        {
            lastWaveWasBoss = true;
            GameObject boss = EffectiveBossPrefab();
            if (boss == null)
            {
                Debug.LogWarning("RunOrchestrator: bossPrefab이 없습니다.");
                lastWaveWasBoss = false;
                return;
            }

            if (!EncounterWaveSpawner.SpawnBossAtFractalCenter(
                    gridManager, playerTransform, hostileRegistry, boss, currentArenaRect, hostileRoot))
            {
                lastWaveWasBoss = false;
                return;
            }

            Debug.Log("보스 전투 (dungeonFloor >= 보스 층, 프랙탈 중앙).");
            RaiseCombatStartedTelemetry(true);
            return;
        }

        lastWaveWasBoss = false;

        // 고정 레이아웃이 있으면 그 경로로 위임. 실패하면 랜덤 경로로 폴백합니다.
        FixedArenaLayout fixedLayout = activeStage != null ? activeStage.GetFixedLayoutForFloor(dungeonFloor) : null;
        if (fixedLayout != null)
        {
            if (TrySetupFixedCombatArena(fixedLayout))
            {
                Debug.Log($"잡몹 전투 시작 — 고정 레이아웃 '{fixedLayout.name}' (dungeonFloor={dungeonFloor}).");
                RaiseCombatStartedTelemetry(false);
                return;
            }
            Debug.LogWarning($"RunOrchestrator: 고정 레이아웃 '{fixedLayout.name}' 배치에 실패해 랜덤으로 폴백합니다.");
            RevertCombatFractal();
        }

        Vector2 excludeCombatSeeds = playerTransform != null ? (Vector2)playerTransform.position : Vector2.positiveInfinity;
        if (!TryPickTwoSeparatedCellsInRect(currentArenaRect, excludeCombatSeeds, out CellData seedA, out CellData seedB))
        {
            Debug.LogWarning("RunOrchestrator: 공격용 프랙탈 시드 셀 2개를 찾지 못했습니다.");
            AdvanceAfterFailedCombatSetup();
            return;
        }

        PendingFractal3x3 combatA = default;
        PendingFractal3x3 combatB = default;
        combatA.ParentRestore = SnapshotCell(seedA);
        combatA.SubCells = gridManager.BuildFractal3x3Only(seedA);
        combatB.ParentRestore = SnapshotCell(seedB);
        combatB.SubCells = gridManager.BuildFractal3x3Only(seedB);
        if (combatA.SubCells == null || combatB.SubCells == null)
        {
            if (combatA.SubCells != null && combatB.SubCells == null)
                gridManager.RevertSubdividedCell(combatA.ParentRestore, combatA.SubCells);
            else if (combatB.SubCells != null && combatA.SubCells == null)
                gridManager.RevertSubdividedCell(combatB.ParentRestore, combatB.SubCells);
            AdvanceAfterFailedCombatSetup();
            return;
        }
        combatCells.Add(combatA);
        combatCells.Add(combatB);

        // 잡몹: 현재 아레나 안이되, 공격용 3×3 두 구역 안(각 9칸 중 중심 포함)은 제외
        List<CellData> spawnCells = gridManager.GetCellsWithCenterInRect(currentArenaRect);
        RemoveCellsWhoseCenterIsInsideCombatFractal(spawnCells, combatA.SubCells);
        RemoveCellsWhoseCenterIsInsideCombatFractal(spawnCells, combatB.SubCells);
        if (spawnCells.Count == 0)
        {
            Debug.LogWarning("RunOrchestrator: 스폰 셀이 없습니다.");
            AdvanceAfterFailedCombatSetup();
            return;
        }

        IReadOnlyList<EncounterSpawnRule> rules = PickMobRulesForCurrentFloor();
        if (rules == null || rules.Count == 0)
        {
            Debug.LogWarning($"RunOrchestrator: dungeonFloor={dungeonFloor}의 풀이 비어 있어 다음 단계로 건너뜁니다.");
            AdvanceAfterFailedCombatSetup();
            return;
        }

        int spawned = EncounterWaveSpawner.SpawnMobsInCells(
            gridManager, playerTransform, hostileRegistry, rules, spawnCells, hostileRoot);

        if (spawned == 0)
        {
            Debug.LogWarning("RunOrchestrator: 적 0마리 — 다음 단계로 건너뜁니다.");
            AdvanceAfterFailedCombatSetup();
            return;
        }

        Debug.Log($"잡몹 전투 시작 (dungeonFloor={dungeonFloor}).");
        RaiseCombatStartedTelemetry(false);
    }

    /// <summary>
    /// <see cref="FixedArenaLayout"/>에 정의된 9칸 슬롯 데이터로 현재 아레나를 세팅합니다.
    /// - SubArena 슬롯: 그 칸을 3×3으로 쪼개 <see cref="combatCells"/>에 누적하고, childLayout이 있으면 재귀.
    /// - Mob 슬롯: 셀 로컬 좌표(localPos01)에 프리팹을 스폰.
    /// 슬롯 순회로 한 마리도 스폰되지 않으면 false를 반환해 호출부에서 폴백할 수 있게 합니다.
    /// </summary>
    private bool TrySetupFixedCombatArena(FixedArenaLayout layout)
    {
        if (layout == null) return false;

        int totalSpawned = 0;
        if (!TryPlaceFixedLayoutRecursive(layout, currentArenaRect, ref totalSpawned))
            return false;

        if (totalSpawned == 0)
        {
            Debug.LogWarning("RunOrchestrator: 고정 레이아웃에 Mob 슬롯이 하나도 없거나 모두 스폰에 실패했습니다.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// <paramref name="arenaRect"/>를 점유하는 3×3 9칸을 <see cref="FixedArenaLayout"/> 슬롯에 매핑합니다.
    /// 호출 시점에 그 9칸은 이미 <see cref="GridManager"/>에 만들어져 있어야 합니다
    /// (= 선택 프랙탈 진입으로 <see cref="GridManager.BuildFractal3x3Only"/>가 수행된 결과).
    /// </summary>
    private bool TryPlaceFixedLayoutRecursive(FixedArenaLayout layout, Rect arenaRect, ref int totalSpawned)
    {
        if (layout == null) return false;

        List<CellData> cells9 = GetOrderedNineCellsInArena(arenaRect);
        if (cells9 == null || cells9.Count != 9)
        {
            Debug.LogWarning($"RunOrchestrator: 아레나 3×3 9칸 정렬 실패 (찾은 칸 수={cells9?.Count ?? 0}).");
            return false;
        }

        for (int i = 0; i < 9; i++)
        {
            ArenaSlot slot = layout.GetSlot(i);
            if (slot == null || slot.kind == ArenaSlotKind.Empty) continue;

            CellData cell = cells9[i];

            if (slot.kind == ArenaSlotKind.Mob)
            {
                if (slot.mobs == null) continue;
                for (int m = 0; m < slot.mobs.Count; m++)
                {
                    MobPlacement mp = slot.mobs[m];
                    if (mp == null || mp.enemyPrefab == null) continue;
                    bool ok = EncounterWaveSpawner.SpawnOneMobAtLocalPoint(
                        gridManager, playerTransform, hostileRegistry, mp.enemyPrefab,
                        cell.Bounds, mp.localPos01, hostileRoot);
                    if (ok) totalSpawned++;
                }
            }
            else if (slot.kind == ArenaSlotKind.SubArena)
            {
                PendingFractal3x3 pending = default;
                pending.ParentRestore = SnapshotCell(cell);
                pending.SubCells = gridManager.BuildFractal3x3Only(cell);
                if (pending.SubCells == null)
                {
                    Debug.LogWarning($"RunOrchestrator: 슬롯 {i}의 SubArena 서브분할에 실패했습니다.");
                    continue;
                }
                combatCells.Add(pending);

                if (slot.childLayout != null)
                {
                    if (!TryPlaceFixedLayoutRecursive(slot.childLayout, cell.Bounds, ref totalSpawned))
                    {
                        // 자식 내부에서 정렬 실패 등 치명적 문제면 계속 진행하되 로그만 남깁니다.
                        // (서브 아레나 자체는 이미 combatCells에 등록되어 전투 종료 시 복원됩니다.)
                        Debug.LogWarning($"RunOrchestrator: 슬롯 {i}의 childLayout '{slot.childLayout.name}' 내부 배치에 실패했습니다.");
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// 현재 <see cref="GridManager.AllCells"/>에서 <paramref name="arenaRect"/>를 3×3으로 정확히 채우는 9개의 셀을
    /// <c>(yMin, xMin)</c> 오름차순(= 슬롯 인덱스 <c>i = y*3 + x</c>, 왼쪽 아래 시작)으로 반환합니다.
    /// </summary>
    private List<CellData> GetOrderedNineCellsInArena(Rect arenaRect)
    {
        if (gridManager == null) return null;
        if (arenaRect.width <= 0f || arenaRect.height <= 0f) return null;

        List<CellData> all = gridManager.GetCellsWithCenterInRect(arenaRect);
        if (all == null || all.Count == 0) return null;

        // 아레나를 3×3으로 채우는 셀은 가로/세로가 정확히 arenaRect의 1/3. 더 깊게 쪼개진 자손은 제외합니다.
        float expected = arenaRect.width / 3f;
        const float eps = 1e-3f;
        List<CellData> nine = all.FindAll(c =>
            c != null && Mathf.Abs(c.Bounds.width - expected) < eps);

        if (nine.Count != 9) return null;

        nine.Sort((a, b) =>
        {
            int cy = a.Bounds.yMin.CompareTo(b.Bounds.yMin);
            if (cy != 0) return cy;
            return a.Bounds.xMin.CompareTo(b.Bounds.xMin);
        });
        return nine;
    }

    private void AdvanceAfterFailedCombatSetup()
    {
        RevertCombatFractal();
        dungeonFloor++;
        if (!TryPlaceChoiceFractals())
        {
            BeginRun(activeStage);
        }
        else
        {
            phase = Phase.WaitFractalChoice;
            choicePresentedTime = Time.unscaledTime;
            OnFractalChoicePresented?.Invoke(choiceRects);
            RaiseStaticDebug(RunOrchestratorDebugKind.FractalChoicePresented, "after_failed_combat_setup");
        }
    }

    private void OnAllHostilesCleared()
    {
        if (phase != Phase.Combat)
            return;

        if (lastWaveWasBoss)
        {
            RaiseStaticDebug(RunOrchestratorDebugKind.BossDefeated, "boss_waves", null, true);
            bool openedDashGate = SpawnOneFractalInCurrentArenaAfterBoss();
            lastWaveWasBoss = false;
            phase = openedDashGate ? Phase.WaitPostBossFractalDash : Phase.BossVictoryPresentation;
            if (openedDashGate)
                choicePresentedTime = Time.unscaledTime;
            OnBossDefeated?.Invoke();
            onBossDefeatedBeforeNextRun?.Invoke();
            return;
        }

        OnMobWaveCleared?.Invoke();

        RevertCombatFractal();

        int floorJustCleared = dungeonFloor;
        dungeonFloor++;

        if (!TryPlaceChoiceFractals())
        {
            BeginRun(activeStage);
            return;
        }

        phase = Phase.WaitFractalChoice;
        choicePresentedTime = Time.unscaledTime;
        OnFractalChoicePresented?.Invoke(choiceRects);
        RaiseStaticDebug(RunOrchestratorDebugKind.FractalChoicePresented, "after_mob_clear", floorJustCleared, false);
        Debug.Log($"전멸. dungeonFloor -> {dungeonFloor}. 다음 선택 대기.");
    }

    private bool TryPlaceChoiceFractals()
    {
        int desired = overrideChoiceCount > 0 ? overrideChoiceCount : 2;

        Vector2 excludePlayer = playerTransform != null ? (Vector2)playerTransform.position : Vector2.positiveInfinity;
        Vector2 excludeCenter = currentArenaRect.width > 0f && currentArenaRect.height > 0f
            ? currentArenaRect.center
            : Vector2.positiveInfinity;

        if (!TryPickNCellsInRect(currentArenaRect, desired, excludePlayer, excludeCenter, out List<CellData> picked))
        {
            Debug.LogWarning($"RunOrchestrator: 선택용 시드 셀을 고르지 못했습니다 (요청={desired}).");
            return false;
        }

        choiceRects.Clear();
        choiceBranches.Clear();

        for (int i = 0; i < picked.Count; i++)
        {
            PendingFractal3x3 branch = default;
            branch.ParentRestore = SnapshotCell(picked[i]);
            branch.SubCells = gridManager.BuildFractal3x3Only(picked[i]);
            if (branch.SubCells == null) continue;
            choiceRects.Add(picked[i].Bounds);
            choiceBranches.Add(branch);
        }

        if (choiceRects.Count < 2)
        {
            for (int i = choiceBranches.Count - 1; i >= 0; i--)
                if (choiceBranches[i].SubCells != null)
                    gridManager.RevertSubdividedCell(choiceBranches[i].ParentRestore, choiceBranches[i].SubCells);
            choiceRects.Clear();
            choiceBranches.Clear();
            return false;
        }

        return true;
    }

    private bool TryPickNCellsInRect(Rect arena, int n, Vector2 excludePoint1, Vector2 excludePoint2, out List<CellData> picked)
    {
        picked = new List<CellData>();
        List<CellData> candidates = gridManager.GetCellsWithCenterInRect(arena);
        if (candidates.Count < 2) return false;
        Shuffle(candidates);

        const float touchEps = 1e-3f;
        bool BoundsTouches(Rect r, Vector2 p) =>
            p.x >= r.xMin - touchEps && p.x <= r.xMax + touchEps &&
            p.y >= r.yMin - touchEps && p.y <= r.yMax + touchEps;

        List<CellData> preferred = new List<CellData>();
        List<CellData> fallback = new List<CellData>();
        for (int i = 0; i < candidates.Count; i++)
        {
            if (BoundsTouches(candidates[i].Bounds, excludePoint1) ||
                BoundsTouches(candidates[i].Bounds, excludePoint2))
                fallback.Add(candidates[i]);
            else
                preferred.Add(candidates[i]);
        }

        for (int i = 0; i < preferred.Count && picked.Count < n; i++)
        {
            bool adjacent = false;
            for (int j = 0; j < picked.Count; j++)
            {
                if (FractalChoiceEntryGate.AreAxisAlignedRectsCardinallyAdjacent(preferred[i].Bounds, picked[j].Bounds))
                { adjacent = true; break; }
            }
            if (!adjacent) picked.Add(preferred[i]);
        }

        for (int i = 0; i < preferred.Count && picked.Count < n; i++)
            if (!picked.Contains(preferred[i]))
                picked.Add(preferred[i]);

        for (int i = 0; i < fallback.Count && picked.Count < n; i++)
            if (!picked.Contains(fallback[i]))
                picked.Add(fallback[i]);

        // 플레이어가 갇히지 않도록: 플레이어 셀과 카디널 인접한 후보 중 최소 1칸은 비워둔다.
        EnsurePlayerHasOpenAdjacent(candidates, picked);

        return picked.Count >= 2;
    }

    // 플레이어 셀의 4방향 인접 셀이 모두 picked에 들어가 있으면, 그 중 하나를
    // 인접하지 않은 다른 후보(아직 비-pick)와 교체해 빠져나갈 길을 보장한다.
    private void EnsurePlayerHasOpenAdjacent(List<CellData> candidates, List<CellData> picked)
    {
        if (gridManager == null || playerTransform == null) return;
        if (picked == null || picked.Count == 0) return;

        CellData playerCell = gridManager.GetCellAtPosition(playerTransform.position);
        if (playerCell == null) return;

        // 후보 중 플레이어 셀과 카디널 인접한 셀들 수집
        List<CellData> playerNeighbors = new List<CellData>();
        for (int i = 0; i < candidates.Count; i++)
        {
            if (FractalChoiceEntryGate.AreAxisAlignedRectsCardinallyAdjacent(
                    playerCell.Bounds, candidates[i].Bounds))
                playerNeighbors.Add(candidates[i]);
        }
        if (playerNeighbors.Count == 0) return;

        // picked 안의 인접 셀 개수 카운트
        int pickedNeighborCount = 0;
        int swapTargetIndex = -1;
        for (int i = 0; i < picked.Count; i++)
        {
            if (playerNeighbors.Contains(picked[i]))
            {
                pickedNeighborCount++;
                swapTargetIndex = i; // 마지막 인접 pick을 교체 대상으로
            }
        }

        // 인접 셀이 전부 picked → 빠져나갈 길 없음. 1칸 교체 시도.
        if (pickedNeighborCount < playerNeighbors.Count) return;
        if (swapTargetIndex < 0) return;

        for (int i = 0; i < candidates.Count; i++)
        {
            CellData c = candidates[i];
            if (picked.Contains(c)) continue;
            if (playerNeighbors.Contains(c)) continue;
            picked[swapTargetIndex] = c;
            return;
        }
        // 교체 가능한 비-인접 후보가 없으면 그대로 둔다(상황 자체가 아주 좁은 아레나).
    }

    private static CellData SnapshotCell(CellData c)
    {
        return new CellData(c.Bounds, c.ParentBounds, c.Depth, c.CellID);
    }

    private void RevertCombatFractal()
    {
        if (combatCells.Count == 0) return;

        // 자식(깊게 분할된 쪽)부터 복원해야 상위 복원 시 이미 해체된 서브 셀이 남지 않습니다.
        // 생성 순서의 역순으로 되돌리면, 재귀적 서브 아레나 구성에서도 항상 안전합니다.
        for (int i = combatCells.Count - 1; i >= 0; i--)
        {
            PendingFractal3x3 p = combatCells[i];
            if (p.SubCells != null && p.ParentRestore != null)
                gridManager.RevertSubdividedCell(p.ParentRestore, p.SubCells);
        }
        combatCells.Clear();
    }

    private static bool RectsMatch(Rect a, Rect b)
    {
        return Mathf.Approximately(a.xMin, b.xMin)
            && Mathf.Approximately(a.yMin, b.yMin)
            && Mathf.Approximately(a.width, b.width)
            && Mathf.Approximately(a.height, b.height);
    }

    private bool TryPickRandomCellInRect(Rect arena, out CellData cell)
    {
        cell = null;
        List<CellData> list = gridManager.GetCellsWithCenterInRect(arena);
        if (list.Count == 0)
            return false;
        cell = list[UnityEngine.Random.Range(0, list.Count)];
        return true;
    }

    /// <summary>
    /// 보스가 제거된 직후, <see cref="PostBossChoiceCount"/>개의 프랙탈을 아레나에 생성하고
    /// <see cref="choiceRects"/>에 설정해 대시 전용 진입 게이트로 씁니다.
    /// 1개면 중앙 셀, 2개 이상이면 분산 배치합니다.
    /// </summary>
    /// <returns>대시 게이트를 쓸 수 있게 성공했으면 true.</returns>
    private bool SpawnOneFractalInCurrentArenaAfterBoss()
    {
        if (gridManager == null)
            return false;
        if (currentArenaRect.width <= 0f || currentArenaRect.height <= 0f)
            return false;

        choiceRects.Clear();
        choiceBranches.Clear();

        int desired = Mathf.Max(1, PostBossChoiceCount);

        if (desired == 1)
        {
            CellData seed = gridManager.GetCellAtPosition(currentArenaRect.center);
            if (seed == null)
            {
                Debug.LogWarning("RunOrchestrator: 보스 처치 후 중앙 셀을 찾지 못했습니다.");
                return false;
            }

            List<CellData> created = gridManager.BuildFractal3x3Only(seed);
            if (created == null)
            {
                Debug.LogWarning("RunOrchestrator: 보스 처치 후 프랙탈 생성에 실패했습니다.");
                return false;
            }

            choiceRects.Add(seed.Bounds);
        }
        else
        {
            Vector2 excludeCenter = currentArenaRect.center;
            if (!TryPickNCellsInRect(currentArenaRect, desired, Vector2.positiveInfinity, excludeCenter, out List<CellData> picked))
            {
                Debug.LogWarning($"RunOrchestrator: 보스 처치 후 프랙탈 {desired}개 셀 선택 실패.");
                return false;
            }

            for (int i = 0; i < picked.Count; i++)
            {
                PendingFractal3x3 branch = default;
                branch.ParentRestore = SnapshotCell(picked[i]);
                branch.SubCells = gridManager.BuildFractal3x3Only(picked[i]);
                if (branch.SubCells == null) continue;
                choiceRects.Add(picked[i].Bounds);
                choiceBranches.Add(branch);
            }

            if (choiceRects.Count == 0)
            {
                Debug.LogWarning("RunOrchestrator: 보스 처치 후 프랙탈 생성에 실패했습니다.");
                return false;
            }
        }

        Debug.Log($"보스 처치: 아레나에 새 프랙탈(3×3) {choiceRects.Count}개 + 대시 진입 구역 설정.");
        OnPostBossFractalPresented?.Invoke(choiceRects);
        return true;
    }

    [Header("Post-boss glide")]
    [Tooltip("보스 후 대시 진입 확정 직후 플레이어를 맵 중앙으로 끌어당기는 글라이드 시간(초).")]
    [SerializeField] private float postBossGlideDuration = 0.8f;

    [Tooltip("글라이드가 프랙탈 중앙에 도착한 뒤, 맵 리셋(카메라 스냅)까지 잠시 머무르는 시간(초). " +
             "스냅 전 플레이어가 도착점을 시각적으로 인지할 여유를 줍니다.")]
    [SerializeField] private float postBossGlideHoldDuration = 0.25f;

    private Coroutine postBossGlideCo;

    private void ConfirmPostBossFractalDashEntry(int chosenIndex)
    {
        PlayerController pc = null;
        if (playerTransform != null)
            playerTransform.TryGetComponent(out pc);

        if (pc != null)
        {
            GridVisual gv = gridManager.GetComponent<GridVisual>();
            Color choiceColor = gv != null ? gv.PostBossRewardHighlightColor : Color.yellow;
            pc.TriggerChoiceEntryShatter(choiceColor);
        }

        Rect enteredRect = (chosenIndex >= 0 && chosenIndex < choiceRects.Count)
            ? choiceRects[chosenIndex]
            : (choiceRects.Count > 0 ? choiceRects[0] : default);

        PostBossDashEnteredRect = enteredRect;
        phase = Phase.BossVictoryPresentation;

        OnPostBossFractalEntered?.Invoke(enteredRect, chosenIndex);

        if (postBossGlideCo != null)
            StopCoroutine(postBossGlideCo);
        postBossGlideCo = StartCoroutine(PostBossGlideAndContinueCoroutine(pc));
    }

    private IEnumerator PostBossGlideAndContinueCoroutine(PlayerController pc)
    {
        if (pc != null)
        {
            // CancelActiveMotion이 TrailRenderer도 같이 Clear/비활성화하므로
            // 글라이드 동안 이전 스테이지 색의 트레일이 잔존하지 않습니다.
            pc.CancelActiveMotion();
            pc.SetScriptedMotion(true);
        }

        // 💡 맵을 재생성하기 전(글라이드 시작 시점)에 다음 스테이지의 테마색을 미리 적용합니다.
        // 기존 CellVisual들이 ColorLerpSpeed로 선 색을 스르륵 보간하고, 카메라 배경색도
        // 동시에 페이드되기 때문에 플레이어가 중앙으로 빨려 들어가는 글라이드 동안
        // 테마 전환이 자연스럽게 진행됩니다. 이후 BeginRun에서 맵을 새로 생성해도
        // 새 셀들이 같은 색으로 만들어져 깜빡임(플래시)이 생기지 않습니다.
        StageDefinition nextStage = runFlow != null ? runFlow.PeekNextStage(this) : null;
        if (nextStage != null)
            ApplyStageTheme(nextStage);

        // 💡 글라이드 목표는 "새로 생성될 맵의 중앙"이 아니라, 방금 대시로 진입한
        // 원래 프랙탈(보스 보상 구역)의 중앙입니다. 플레이어는 작아진 스케일 그대로
        // 그 작은 방의 한가운데로 스르륵 빨려 들어간 뒤에야 맵이 리셋됩니다.
        // (PostBossDashEnteredRect가 비어 있는 예외 상황에만 맵 중앙으로 폴백.)
        Vector2 glideTarget;
        if (PostBossDashEnteredRect.width > 0f && PostBossDashEnteredRect.height > 0f)
            glideTarget = PostBossDashEnteredRect.center;
        else
            glideTarget = gridManager != null ? gridManager.MapBounds.center : Vector2.zero;

        if (playerTransform != null)
        {
            Vector3 start = playerTransform.position;
            Vector3 end = new Vector3(glideTarget.x, glideTarget.y, start.z);
            float duration = Mathf.Max(0f, postBossGlideDuration);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                // ease-out cubic: 시작은 빠르게, 끝은 부드럽게 "빨려 들어가는" 감
                float e = 1f - Mathf.Pow(1f - u, 3f);
                playerTransform.position = Vector3.Lerp(start, end, e);
                yield return null;
            }
            playerTransform.position = end;
        }

        // 💡 글라이드 도착 직후 카메라 스냅이 곧바로 일어나면 "도착 → 확 변함"이 동시에 보여
        // 눈이 도착점을 인지할 틈이 없습니다. 스테이지 스왑(맵 리셋 + 카메라 스냅) 전에
        // 짧게 머무는 홀드 시간을 둡니다. SetScriptedMotion은 여전히 true로 두어
        // 이 구간에서 입력에 의한 이동/대시가 시작되지 않게 합니다.
        float hold = Mathf.Max(0f, postBossGlideHoldDuration);
        if (hold > 0f)
        {
            float h = 0f;
            while (h < hold)
            {
                h += Time.deltaTime;
                yield return null;
            }
        }

        if (pc != null)
            pc.SetScriptedMotion(false);

        // 이동·홀드가 완전히 끝난 직후에 스테이지를 갈아끼웁니다.
        // 인스펙터에 리스너가 없으면(테스트 씬 등) 다음 스테이지 진행이 영영 안 일어나므로 자동으로 이어 갑니다.
        // 리스너가 있으면 그쪽이 연출 후 ContinueRunAfterBossPresentation()을 직접 호출할 책임을 집니다.
        bool hasPersistentListeners = onPostBossFractalDashEntered != null
                                      && onPostBossFractalDashEntered.GetPersistentEventCount() > 0;

        onPostBossFractalDashEntered?.Invoke();

        if (!hasPersistentListeners)
            ContinueRunAfterBossPresentation();

        postBossGlideCo = null;
    }

    private bool TryPickTwoSeparatedCellsInRect(Rect arena, Vector2 excludeWorldPoint, out CellData a, out CellData b)
    {
        return TryPickTwoSeparatedCellsInRect(arena, excludeWorldPoint, Vector2.positiveInfinity, out a, out b);
    }

    /// <summary>
    /// <paramref name="arena"/> 안에서 서로 인접하지 않고 떨어진 두 셀을 고릅니다.
    /// <paramref name="excludeWorldPoint1"/>/<paramref name="excludeWorldPoint2"/>에 해당하는 셀(플레이어 위치·아레나 중앙 등)은 후보에서 제외합니다.
    /// 제외가 필요 없는 슬롯은 <see cref="Vector2.positiveInfinity"/>를 넘기세요.
    /// </summary>
    private bool TryPickTwoSeparatedCellsInRect(Rect arena, Vector2 excludeWorldPoint1, Vector2 excludeWorldPoint2, out CellData a, out CellData b)
    {
        a = null;
        b = null;
        List<CellData> candidates = gridManager.GetCellsWithCenterInRect(arena);
        if (candidates.Count < 2)
            return false;

        float minSep = Mathf.Min(arena.width, arena.height) * 0.1f;
        Shuffle(candidates);

        // Rect.Contains는 반개구간 비교라 공유 꼭짓점(예: 아레나 중앙이 4개 셀 경계에 얹힐 때)을
        // 어느 셀도 포함하지 않는다고 판정해 필터가 무력화된다. 약간의 ε 여유를 두고 경계를 포함하도록 비교한다.
        const float touchEps = 1e-3f;
        bool BoundsTouches(Rect r, Vector2 p) =>
            p.x >= r.xMin - touchEps && p.x <= r.xMax + touchEps &&
            p.y >= r.yMin - touchEps && p.y <= r.yMax + touchEps;
        bool IsCandidateCell(CellData c) =>
            !BoundsTouches(c.Bounds, excludeWorldPoint1) &&
            !BoundsTouches(c.Bounds, excludeWorldPoint2);
        bool NotCardinallyAdjacent(CellData x, CellData y) =>
            !FractalChoiceEntryGate.AreAxisAlignedRectsCardinallyAdjacent(x.Bounds, y.Bounds);

        for (int i = 0; i < candidates.Count; i++)
        {
            if (!IsCandidateCell(candidates[i]))
                continue;
            for (int j = i + 1; j < candidates.Count; j++)
            {
                if (!IsCandidateCell(candidates[j]))
                    continue;
                if (!NotCardinallyAdjacent(candidates[i], candidates[j]))
                    continue;
                if (Vector2.Distance(candidates[i].Bounds.center, candidates[j].Bounds.center) >= minSep)
                {
                    a = candidates[i];
                    b = candidates[j];
                    return true;
                }
            }
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            if (!IsCandidateCell(candidates[i]))
                continue;
            for (int j = i + 1; j < candidates.Count; j++)
            {
                if (!IsCandidateCell(candidates[j]))
                    continue;
                if (!NotCardinallyAdjacent(candidates[i], candidates[j]))
                    continue;
                a = candidates[i];
                b = candidates[j];
                return true;
            }
        }

        return false;
    }

    /// <summary>잡몹 스폰 후보에서, 셀 중심이 공격용 3×3 한 구역(<paramref name="combatSubCells"/>)의 9칸 중 어느 칸에든 들어가면 제거합니다.</summary>
    private static void RemoveCellsWhoseCenterIsInsideCombatFractal(List<CellData> spawnCells, List<CellData> combatSubCells)
    {
        if (spawnCells == null || combatSubCells == null || combatSubCells.Count == 0)
            return;

        spawnCells.RemoveAll(c =>
        {
            if (c == null)
                return false;
            Vector2 p = c.Bounds.center;
            for (int i = 0; i < combatSubCells.Count; i++)
            {
                CellData sub = combatSubCells[i];
                if (sub != null && sub.Bounds.Contains(p))
                    return true;
            }

            return false;
        });
    }

    private static void Shuffle(List<CellData> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            CellData tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private void DestroyHostilesInRect(Rect rect)
    {
        if (hostileRoot == null) return;
        if (rect.width <= 0f || rect.height <= 0f) return;

        for (int i = hostileRoot.childCount - 1; i >= 0; i--)
        {
            Transform t = hostileRoot.GetChild(i);
            if (rect.Contains((Vector2)t.position))
                Destroy(t.gameObject);
        }
    }

    private void DestroyRuntimeHostiles()
    {
        if (hostileRoot == null) return;
        for (int i = hostileRoot.childCount - 1; i >= 0; i--)
            Destroy(hostileRoot.GetChild(i).gameObject);
    }

    private GameObject EffectiveBossPrefab()
    {
        return activeStage != null ? activeStage.BossPrefab : null;
    }

    private int EffectiveBossDungeonFloor()
    {
        return activeStage != null ? activeStage.BossDungeonFloor : DefaultBossDungeonFloor;
    }

    private IReadOnlyList<EncounterSpawnRule> PickMobRulesForCurrentFloor()
    {
        if (activeStage == null) return null;
        IReadOnlyList<MobCombo> combos = activeStage.GetCombosForFloor(dungeonFloor);
        if (combos == null || combos.Count == 0) return null;
        MobCombo picked = combos[UnityEngine.Random.Range(0, combos.Count)];
        return picked != null ? picked.rules : null;
    }
    
    public bool IsChoiceBoundary(Rect cellBounds, WallDirection dir)
    {
        if (phase != Phase.WaitFractalChoice && phase != Phase.WaitPostBossFractalDash) return false;

        for (int i = 0; i < choiceRects.Count; i++)
        {
            if (choiceRects[i].width > 0f && gridManager.IsOnRectBoundary(cellBounds, choiceRects[i], dir))
                return true;
        }
        return false;
    }

    /// <summary>
    /// 보스 처치 후 보상 프랙탈에 대시로 막 진입해 글라이드 연출(<see cref="Phase.BossVictoryPresentation"/>) 중이며,
    /// 해당 벽이 그 프랙탈의 테두리인지 여부. 진입 직전까지 노랑(<see cref="GridVisual.PostBossRewardHighlightColor"/>)이었던
    /// 테두리를 이 구간 동안 빨강(<see cref="GridVisual.BossBoundaryColor"/>)으로 Color.Lerp시키기 위한 판정자입니다.
    /// </summary>
    public bool IsPostBossTransitionBoundary(Rect cellBounds, WallDirection dir)
    {
        if (phase != Phase.BossVictoryPresentation) return false;
        if (PostBossDashEnteredRect.width <= 0f || PostBossDashEnteredRect.height <= 0f) return false;
        if (gridManager == null) return false;
        return gridManager.IsOnRectBoundary(cellBounds, PostBossDashEnteredRect, dir);
    }
    
    private void ApplyStageTheme(StageDefinition stage)
    {
        if (stage == null) return;

        // 1. 카메라 배경색 부드럽게 변경 (약 1.5초에 걸쳐 스르륵 물듦)
        if (mainCamController != null)
        {
            mainCamController.TransitionBackgroundColor(stage.StageBackgroundColor, 1.5f);
        }

        // 2. 그리드 선 색상 변경 
        // (GridVisual의 값을 바꾸면 CellVisual이 알아서 부드럽게 선 색을 바꿉니다)
        GridVisual gv = gridManager.GetComponent<GridVisual>();
        if (gv != null)
        {
            gv.SetThemeColors(stage.StageLineColor);
        }
    }
}
