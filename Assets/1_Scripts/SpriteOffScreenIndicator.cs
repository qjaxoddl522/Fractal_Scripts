using UnityEngine;

public class SpriteOffScreenIndicator : MonoBehaviour
{
    public enum IndicatorType { ScreenEdge, PlayerRadius }

    [Header("References")]
    [SerializeField] private GameObject visualRoot;

    [Header("General Settings")]
    [SerializeField] private IndicatorType indicatorType = IndicatorType.ScreenEdge;
    [Tooltip("화살표 이미지의 기본 방향 보정")]
    [SerializeField] private float rotationOffset = -90f;

    [Header("Screen Edge Settings (Boss)")]
    [Tooltip("기준이 되는 카메라 사이즈 (이 사이즈일 때 인디케이터가 본래 크기로 보입니다)")]
    [SerializeField] private float baseOrthographicSize = 10f;
    [Tooltip("화면 가장자리 간격")]
    [SerializeField] private float baseEdgePadding = 2f;

    [Header("Player Radius Settings (Enemy)")]
    [Tooltip("플레이어 주변을 맴돌 때의 기본 반경 (기준 카메라 사이즈 일 때의 거리)")]
    [SerializeField] private float basePlayerRadius = 2.5f;

    private Transform target;
    private Transform playerTarget;
    private Camera mainCam;
    private Vector3 initialScale;

    private void Awake()
    {
        mainCam = Camera.main;
        initialScale = transform.localScale;

        if (visualRoot != null) visualRoot.SetActive(false);
    }

    // 💡 playerFractal 참조를 제거하고 타겟만 받습니다.
    public void Initialize(Transform newTarget, Transform player)
    {
        target = newTarget;
        playerTarget = player;
    }

    private void LateUpdate()
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            Destroy(gameObject);
            return;
        }

        if (visualRoot == null) return;

        Vector3 targetPos = target.position;
        Vector3 viewportPos = mainCam.WorldToViewportPoint(targetPos);

        bool isOffScreen = viewportPos.x <= 0 || viewportPos.x >= 1 ||
                           viewportPos.y <= 0 || viewportPos.y >= 1 ||
                           viewportPos.z < 0;

        if (isOffScreen)
        {
            if (!visualRoot.activeSelf) visualRoot.SetActive(true);

            // ==========================================
            // 💡 [핵심 해결] 프랙탈 배율 대신 카메라의 줌(Zoom) 비율만 사용합니다.
            // 이렇게 하면 카메라가 줌인/줌아웃될 때 크기와 거리가 화면 비율에 맞춰 고정됩니다.
            // ==========================================
            float scaleRatio = mainCam.orthographicSize / baseOrthographicSize;

            if (indicatorType == IndicatorType.ScreenEdge)
            {
                transform.localScale = initialScale * scaleRatio;

                Vector3 camPos = mainCam.transform.position;
                Vector2 dir = new Vector2(targetPos.x - camPos.x, targetPos.y - camPos.y);
                if (viewportPos.z < 0) dir *= -1;
                dir.Normalize();

                float currentPadding = baseEdgePadding * scaleRatio;
                float halfHeight = mainCam.orthographicSize - currentPadding;
                float halfWidth = (mainCam.orthographicSize * mainCam.aspect) - currentPadding;

                float tX = dir.x != 0 ? halfWidth / Mathf.Abs(dir.x) : float.MaxValue;
                float tY = dir.y != 0 ? halfHeight / Mathf.Abs(dir.y) : float.MaxValue;
                float t = Mathf.Min(tX, tY);

                Vector2 finalPos2D = new Vector2(camPos.x, camPos.y) + dir * t;
                transform.position = new Vector3(finalPos2D.x, finalPos2D.y, 0f);

                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);
            }
            else if (indicatorType == IndicatorType.PlayerRadius)
            {
                if (playerTarget != null)
                {
                    // 1. 크기를 카메라 줌에 맞춰 조절 (화면상 크기 고정)
                    transform.localScale = initialScale * scaleRatio;

                    Vector2 dirToTarget = (targetPos - playerTarget.position);
                    dirToTarget.Normalize();

                    // 2. 반경(Radius)을 카메라 줌에 맞춰 조절 (화면상 플레이어와의 거리 고정)
                    float currentRadius = basePlayerRadius * scaleRatio;

                    Vector2 finalPos2D = (Vector2)playerTarget.position + (dirToTarget * currentRadius);
                    transform.position = new Vector3(finalPos2D.x, finalPos2D.y, 0f);

                    // 3. 방향 회전
                    float angle = Mathf.Atan2(dirToTarget.y, dirToTarget.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);
                }
            }
        }
        else
        {
            if (visualRoot.activeSelf) visualRoot.SetActive(false);
        }
    }
}