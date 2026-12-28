using UnityEngine;

/// <summary>
/// GridManager는 더 이상 Start에서 맵을 만들지 않습니다.
/// 기본 동작을 유지하려면 이 컴포넌트를 씬에 두고 generateDefaultMapOnStart를 켜거나,
/// 원하는 타이밍에 <see cref="BuildDefaultInitialMap"/> / <see cref="GridManager.GenerateInitialMap"/>을 호출하세요.
/// </summary>
public class GridMapRuntimeBootstrap : MonoBehaviour
{
    [SerializeField] private GridManager gridManager;
    [Tooltip("비우면 GridManager만 사용합니다. 있으면 맵 생성·전투 루프는 RunOrchestrator가 담당합니다.")]
    [SerializeField] private RunOrchestrator runOrchestrator;
    [Tooltip("RunOrchestrator가 없을 때만: GenerateInitialMap 호출. 있으면 RunOrchestrator.Start에서 BeginRun()이 맵·루프를 담당하므로 여기서는 맵을 만들지 않습니다.")]
    [SerializeField] private bool generateDefaultMapOnStart = true;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = GetComponent<GridManager>();
        if (runOrchestrator == null)
            runOrchestrator = GetComponent<RunOrchestrator>();
    }

    private void Start()
    {
        if (runOrchestrator != null)
            return;
        if (generateDefaultMapOnStart && gridManager != null)
            gridManager.GenerateInitialMap();
    }

    /// <summary>기본 7×4 루트 + 랜덤 보스 프랙탈 맵을 지금 생성합니다.</summary>
    public void BuildDefaultInitialMap()
    {
        if (gridManager == null)
            gridManager = GetComponent<GridManager>();
        if (runOrchestrator == null)
            runOrchestrator = GetComponent<RunOrchestrator>();
        if (runOrchestrator != null)
        {
            runOrchestrator.BeginRun();
            return;
        }
        gridManager?.GenerateInitialMap();
    }
}
