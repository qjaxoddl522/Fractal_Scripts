using UnityEngine;

public class BossMiniCamIndicator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject visualRoot;

    [Header("Screen Edge Settings")]
    [SerializeField] private float rotationOffset = -90f;
    [SerializeField] private float baseOrthographicSize = 10f;
    [SerializeField] private float baseEdgePadding = 2f;

    [Header("Visibility Settings")]
    [Tooltip("뷰포트 밖으로 나갈 때만 표시(여유). 0: 가장자리, 0.15: 화면의 15% 밖이면 off-screen")]
    [Range(0f, 1f)]
    [SerializeField] private float offScreenMargin = 0.15f;

    [Header("Mini-Cam Settings")]
    [Tooltip("Render Texture를 출력할 Quad (MeshRenderer)")]
    [SerializeField] private MeshRenderer miniCamScreen;

    [SerializeField] private bool keepScreenUpright = true;
    [SerializeField] private float miniCamZoomSize = 3f;

    [Tooltip("미니 카메라에 찍힐 레이어(보스/적만 켜도 됨)")]
    [SerializeField] private LayerMask miniCamLayerMask = -1;

    private Transform target;
    private FractalScaler targetFractal;
    private Camera mainCam;
    private Vector3 initialScale;

    // 인스펙터에 두지 않고 코드에서 런타임에 만든 보조 카메라
    private Camera miniCam;
    private RenderTexture renderTexture;

    private void Awake()
    {
        mainCam = Camera.main;
        initialScale = transform.localScale;

        if (visualRoot != null) visualRoot.SetActive(false);
    }

    public void Initialize(Transform bossTarget)
    {
        target = bossTarget;

        if (target != null)
        {
            targetFractal = target.GetComponent<FractalScaler>();
        }

        if (miniCamScreen != null)
        {
            CreateMiniCam();
        }
    }

    private void CreateMiniCam()
    {
        // 1. RenderTexture 생성
        renderTexture = new RenderTexture(256, 256, 16);
        renderTexture.filterMode = FilterMode.Bilinear;
        renderTexture.Create();

        // 2. 미니 뷰용 카메라를 코드로 생성
        GameObject camObj = new GameObject($"MiniCam_{target.name}");
        miniCam = camObj.AddComponent<Camera>();
        miniCam.orthographic = true;
        miniCam.orthographicSize = miniCamZoomSize;
        miniCam.cullingMask = miniCamLayerMask;
        miniCam.targetTexture = renderTexture;
        miniCam.clearFlags = CameraClearFlags.SolidColor;
        miniCam.backgroundColor = new Color(0, 0, 0, 0.8f);

        // 3. 머티리얼에 RT 적용
        Material mat = new Material(Shader.Find("Sprites/Default"));
        mat.mainTexture = renderTexture;
        miniCamScreen.material = mat;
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

        // offScreenMargin: 뷰포트에서 화면 밖으로 얼마나 벗어나야 "화면 밖"으로 볼지
        bool isOffScreen = viewportPos.x <= -offScreenMargin || viewportPos.x >= 1 + offScreenMargin ||
                           viewportPos.y <= -offScreenMargin || viewportPos.y >= 1 + offScreenMargin ||
                           viewportPos.z < 0;

        if (isOffScreen)
        {
            if (!visualRoot.activeSelf) visualRoot.SetActive(true);

            float scaleRatio = mainCam.orthographicSize / baseOrthographicSize;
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

            if (miniCam != null)
            {
                float targetMultiplier = targetFractal != null ? targetFractal.CurrentMultiplier : 1f;
                miniCam.orthographicSize = miniCamZoomSize * targetMultiplier;
                miniCam.transform.position = new Vector3(targetPos.x, targetPos.y, -10f);

                if (keepScreenUpright && miniCamScreen != null)
                {
                    miniCamScreen.transform.rotation = Quaternion.identity;
                }
            }
        }
        else
        {
            if (visualRoot.activeSelf) visualRoot.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        // 런타임에 만든 보조 카메라도 정리
        if (miniCam != null) Destroy(miniCam.gameObject);

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
