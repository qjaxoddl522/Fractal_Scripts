using UnityEngine;

/// <summary>
/// 보스 단독 테스트용 러너.
///   1) <see cref="GridManager.GenerateInitialMap"/>으로 루트 맵을 깔고
///   2) 선정된 허브 1곳을 한 번만 분할(= 깊이 1짜리 3×3 프랙탈 1개)
///   3) 그 9칸의 중앙 셀에 보스 1체를 스폰합니다.
/// 잡몹/사이클 진행 없이 보스 패턴만 빠르게 확인하고 싶을 때 사용하세요.
/// 같은 GameObject에 <see cref="RunOrchestrator"/>가 함께 붙어 있으면 충돌하니 둘 중 하나만 사용합니다.
/// </summary>
[RequireComponent(typeof(GridManager))]
public class BossTestRunner : MonoBehaviour
{
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private GameObject bossPrefab;

    [Tooltip("Start 시점에 자동으로 BeginBossTest()를 호출합니다.")]
    [SerializeField] private bool autoStart = true;

    [Tooltip("보스가 죽으면 맵을 다시 깔고 보스를 재스폰합니다.")]
    [SerializeField] private bool autoRestartOnClear = true;

    private HostileRegistry hostileRegistry;
    private Transform hostileRoot;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = GetComponent<GridManager>();

        hostileRegistry = new HostileRegistry();

        var rootGo = new GameObject("BossTestHostiles");
        rootGo.transform.SetParent(transform);
        hostileRoot = rootGo.transform;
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
        if (autoStart)
            BeginBossTest();
    }

    /// <summary>맵을 새로 깔고 허브 1곳을 깊이 1로 분할한 뒤 중앙 셀에 보스를 스폰합니다.</summary>
    public void BeginBossTest()
    {
        if (gridManager == null)
        {
            Debug.LogWarning("BossTestRunner: GridManager가 없습니다.");
            return;
        }
        if (bossPrefab == null)
        {
            Debug.LogWarning("BossTestRunner: bossPrefab이 비어 있어 보스를 스폰할 수 없습니다.");
            return;
        }

        DestroyRuntimeHostiles();
        gridManager.GenerateInitialMap();

        if (gridManager.ChosenHubs == null || gridManager.ChosenHubs.Count == 0)
        {
            Debug.LogWarning("BossTestRunner: ChosenHubs가 비어 보스 위치를 잡을 수 없습니다.");
            return;
        }

        CellData hub = gridManager.ChosenHubs[0];
        var children = gridManager.SubdivideTargetCellData(hub);
        if (children == null || children.Count == 0)
        {
            Debug.LogWarning("BossTestRunner: 허브 분할 결과가 비어 보스를 스폰할 수 없습니다.");
            return;
        }

        // GridManager.DivideAndCreateCell는 y 외부 / x 내부 루프로 0..8을 채우므로
        // 3×3 프랙탈의 중앙 셀은 인덱스 4. 혹시 카운트가 다를 경우엔 가운데 인덱스로 폴백.
        int centerIndex = children.Count == 9 ? 4 : children.Count / 2;
        CellData centerCell = children[centerIndex];

        bool spawned = EncounterWaveSpawner.SpawnBossInCell(
            gridManager, playerTransform, hostileRegistry, bossPrefab, centerCell, hostileRoot);

        if (spawned)
            Debug.Log($"보스 테스트 시작: 허브 {hub.CellID} → 중앙 셀 {centerCell.CellID}에 보스 스폰");
        else
            Debug.LogWarning("BossTestRunner: 보스 스폰에 실패했습니다.");
    }

    private void OnAllHostilesCleared()
    {
        if (autoRestartOnClear)
            BeginBossTest();
    }

    private void DestroyRuntimeHostiles()
    {
        if (hostileRoot == null) return;
        for (int i = hostileRoot.childCount - 1; i >= 0; i--)
            Destroy(hostileRoot.GetChild(i).gameObject);
    }
}
