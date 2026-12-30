using UnityEngine;

// 프랙탈 공간의 "깊이(depth) → 스케일 배율" 계산만 담당하는 컴포넌트.
// 과거 FractalEntity 에 포함되어 있던 논리적 충돌(shape/layer/collidesWith/OnFractalCollision)은
// Unity Collider2D 기반으로 대체되어 제거되었습니다.
public class FractalScaler : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("크기가 커질 때의 상대적 성장률 (초당 현재 크기의 몇 배). " +
             "Depth 차이가 클수록 목표까지 걸리는 시간이 비례해서 늘어나므로 안쪽 프랙탈과 겹치지 않음")]
    [SerializeField] private float scaleUpSpeed = 4f;

    [Tooltip("크기가 작아질 때 얼마나 부드럽게 변할지 설정")]
    [SerializeField] private float scaleDownSpeed = 20f;

    [Tooltip("자신이 위치한 공간보다 크기를 몇 단계 더 작게 보일 것인지 (기본 0, 스포너는 1)")]
    [SerializeField] private int depthOffset = 0;

    [Tooltip("자신이 위치한 cell 대비 시각적으로 차지할 비율 (1.0 = cell 전체, 0.1 = 10%)")]
    [Range(0.01f, 1f)]
    [SerializeField] private float visualFillRatio = 0.1f;

    private GridManager gridManager;

    // 크기와 속도를 모두 담당하는 단일 배율 변수
    public float CurrentMultiplier { get; private set; } = 1f;
    private float targetMultiplier = 1f;

    private Vector3 baseLocalScale;

    /// <summary>
    /// 외부에서 추가로 곱하는 스케일 배율. transform.localScale에만 반영되며
    /// CurrentMultiplier(이동 속도 등)에는 영향을 주지 않습니다.
    /// </summary>
    private float externalScaleMultiplier = 1f;

    // 내부 상태를 외부에 노출 (시각적 스케일 및 렌더링용)
    public float VisualScale => CurrentMultiplier;
    public CellData CurrentCell { get; private set; }

    /// <summary>현재 스케일이 목표값과 15% 이상 차이 나서 전환 애니메이션 중인지 여부</summary>
    public bool IsScaleTransitioning { get; private set; }

    public void Initialize(GridManager manager)
    {
        gridManager = manager;
        baseLocalScale = transform.localScale;

        UpdateTargetMultiplier();
        CurrentMultiplier = targetMultiplier;
        transform.localScale = baseLocalScale * CurrentMultiplier * externalScaleMultiplier;
    }

    private void Update()
    {
        if (gridManager == null) return;

        UpdateTargetMultiplier();

        float diff = Mathf.Abs(CurrentMultiplier - targetMultiplier);
        IsScaleTransitioning = diff / Mathf.Max(targetMultiplier, 0.001f) > 0.15f;

        if (diff > 0.001f)
        {
            if (targetMultiplier > CurrentMultiplier)
            {
                float maxStep = CurrentMultiplier * scaleUpSpeed * Time.deltaTime;
                CurrentMultiplier = Mathf.MoveTowards(CurrentMultiplier, targetMultiplier, maxStep);
            }
            else
            {
                CurrentMultiplier = Mathf.Lerp(CurrentMultiplier, targetMultiplier, scaleDownSpeed * Time.deltaTime);
            }
            transform.localScale = baseLocalScale * CurrentMultiplier * externalScaleMultiplier;
        }
    }

    private void UpdateTargetMultiplier()
    {
        // gridManager 가 아직 Initialize 되지 않았을 때에도 안전하게 동작하도록 방어합니다.
        // (예: RunOrchestrator.BeginRun 이 최초 실행되는 타이밍에 SnapToTarget 이 호출될 수 있음)
        if (gridManager == null) return;

        CurrentCell = gridManager.GetCellAtPosition(transform.position);
        if (CurrentCell != null)
        {
            int effectiveDepth = CurrentCell.Depth + depthOffset;
            targetMultiplier = visualFillRatio * Mathf.Pow(3, gridManager.maxDepth - effectiveDepth);
        }
    }

    public void SetDepthOffset(int offset)
    {
        depthOffset = offset;
        UpdateTargetMultiplier();
    }

    /// <summary>
    /// 현재 위치/깊이에 해당하는 목표 배율로 보간 없이 즉시 스냅합니다.
    /// 스테이지가 교체되어 플레이어가 새 depth로 순간 이동하는 경우에,
    /// 이전 스테이지 말미의 작은 배율에서 "서서히 커지는" 연출이 보이지 않도록 호출합니다.
    /// </summary>
    public void SnapToTarget()
    {
        // Initialize 가 아직 호출되지 않아 baseLocalScale 이 설정되지 않은 경우에도 안전하도록
        // 현재 transform.localScale 을 기반으로 우선 baseLocalScale 를 채웁니다.
        if (baseLocalScale == Vector3.zero) baseLocalScale = transform.localScale;

        UpdateTargetMultiplier();
        CurrentMultiplier = targetMultiplier;
        transform.localScale = baseLocalScale * CurrentMultiplier * externalScaleMultiplier;
    }

    public void SetExternalScaleMultiplier(float multiplier)
    {
        externalScaleMultiplier = Mathf.Max(0.01f, multiplier);
        if (baseLocalScale != Vector3.zero)
            transform.localScale = baseLocalScale * CurrentMultiplier * externalScaleMultiplier;
    }

    public void AddDepthOffset(int offsetAmount)
    {
        depthOffset += offsetAmount;
        depthOffset = Mathf.Clamp(depthOffset, -1, 1);
        UpdateTargetMultiplier();
    }
}
