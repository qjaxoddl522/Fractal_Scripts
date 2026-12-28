using UnityEngine;

/// <summary>
/// 맵만 빠르게 깔아 두는 임시 러너. 적·던전 사이클 없이 <see cref="GridManager"/> 상태를 확인할 때 사용합니다.
/// <see cref="RunOrchestrator"/> 또는 <see cref="BossTestRunner"/>와 같은 오브젝트에서 autoStart를 동시에 켜면
/// Start 순서에 따라 맵이 중복 생성되거나 서로 덮어쓸 수 있으니 한 스크립트만 autoStart 하세요.
/// </summary>
[RequireComponent(typeof(GridManager))]
public class MapTestRunner : MonoBehaviour
{
    public enum BuildMode
    {
        [Tooltip("루트 격자 + 허브 선정만 (안쪽 3×3 없음)")]
        RootOnly,
        [Tooltip("선정된 허브마다 3×3 한 겹 (RunOrchestrator BeginRun의 맵 부분과 동일)")]
        ChoiceLayersOnHubs,
        [Tooltip("첫 허브 하나만 BuildNestedFractalUnderHub (던전 플로우에서는 쓰지 않는 중첩 패턴)")]
        NestedOnFirstHub
    }

    [SerializeField] private GridManager gridManager;
    [SerializeField] private BuildMode buildMode = BuildMode.ChoiceLayersOnHubs;
    [Tooltip("Play 시 BuildTempMap() 자동 호출")]
    [SerializeField] private bool autoStart = true;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = GetComponent<GridManager>();
    }

    private void Start()
    {
        if (autoStart)
            BuildTempMap();
    }

    /// <summary>GenerateInitialMap 후 buildMode에 따라 3×3 또는 중첩 프랙탈을 추가합니다.</summary>
    public void BuildTempMap()
    {
        if (gridManager == null)
        {
            Debug.LogWarning("MapTestRunner: GridManager가 없습니다.");
            return;
        }

        gridManager.GenerateInitialMap();

        switch (buildMode)
        {
            case BuildMode.RootOnly:
                Debug.Log("MapTestRunner: 루트 맵만 생성했습니다.");
                break;

            case BuildMode.ChoiceLayersOnHubs:
                ApplyChoiceLayersOnChosenHubs();
                break;

            case BuildMode.NestedOnFirstHub:
                ApplyNestedOnFirstHub();
                break;
        }
    }

    private void ApplyChoiceLayersOnChosenHubs()
    {
        var hubs = gridManager.ChosenHubs;
        if (hubs == null || hubs.Count == 0)
        {
            Debug.LogWarning("MapTestRunner: ChosenHubs가 비어 3×3을 깔 수 없습니다.");
            return;
        }

        if (hubs.Count < 2)
        {
            gridManager.BuildFractal3x3Only(hubs[0]);
            Debug.Log("MapTestRunner: 허브 1곳에만 선택용 3×3을 생성했습니다.");
            return;
        }

        gridManager.BuildFractal3x3Only(hubs[0]);
        gridManager.BuildFractal3x3Only(hubs[1]);
        Debug.Log("MapTestRunner: 허브 2곳에 선택용 3×3을 생성했습니다.");
    }

    private void ApplyNestedOnFirstHub()
    {
        var hubs = gridManager.ChosenHubs;
        if (hubs == null || hubs.Count == 0)
        {
            Debug.LogWarning("MapTestRunner: ChosenHubs가 비어 중첩 프랙탈을 깔 수 없습니다.");
            return;
        }

        gridManager.BuildNestedFractalUnderHub(hubs[0]);
        Debug.Log($"MapTestRunner: 첫 허브({hubs[0].CellID})에 중첩 프랙탈을 생성했습니다.");
    }
}
