using UnityEngine;
// ▼ [추가] URP 포스트 프로세싱 제어를 위한 네임스페이스
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections;

public class CameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private GridManager gridManager;
    private Camera cam;

    [Header("Settings")]
    [SerializeField] private float smoothTime = 0.25f;
    [SerializeField] private float zoomPadding = 1.2f;
    [SerializeField] private float mapBoundaryPadding = 5f;
    
    [Header("Charge Zoom Settings")]
    [Tooltip("기를 끝까지(풀차지) 모았을 때 화면이 얼마나 더 멀어질지 (1.15 = 15% 더 넓게 보임)")]
    [SerializeField] private float chargeZoomMultiplier = 1.15f;

    [Header("Look Ahead Settings")]
    [Tooltip("대시 시 전방을 내다보는 비율")]
    [SerializeField] private float lookAheadMultiplier = 0.15f;
    [Tooltip("최대 전방 주시 거리")]
    [SerializeField] private float maxLookAhead = 5f;
    [Tooltip("오프셋 적용 부드러움 시간")]
    [SerializeField] private float lookAheadSmoothTime = 0.15f;

    [Header("Boss Death Cinematic")]
    [Tooltip("보스 처치 시 적용되는 슬로우 모션 timeScale (0.1 ~ 0.3 권장)")]
    [SerializeField] private float bossDeathTimeScale = 0.2f;
    [Tooltip("슬로우 모션 유지 시간 (현실 시간 기준, 초)")]
    [SerializeField] private float bossDeathDuration = 1.2f;
    [Tooltip("연출 종료 후 timeScale을 1로 복귀하는 데 걸리는 보간 시간 (현실 시간, 초)")]
    [SerializeField] private float bossDeathRecoverDuration = 0.35f;
    [Tooltip("연출 동안 카메라 줌 배율 (1보다 작을수록 더 가까이 줌인)")]
    [SerializeField] private float bossDeathZoomMultiplier = 0.7f;
    [Tooltip("연출 시작 시 카메라가 사망 지점으로 향할 때의 SmoothDamp 시간")]
    [SerializeField] private float bossDeathFocusSmoothTime = 0.25f;
         
    private Vector3 currentLookAheadOffset = Vector3.zero;
    private Vector3 lookAheadVelocityRef = Vector3.zero;

    private Vector3 positionVelocity = Vector3.zero;
    private float zoomVelocity = 0f;
    private Vector3 currentSmoothPosition;
    private float shakeTrauma = 0f;
    private float currentShakeDecay = 2.5f; // 추가된 변수
    
    private Volume globalVolume;
    private LensDistortion lensDistortion;
    private ChromaticAberration chromaticAberration;
    private Coroutine rippleCoroutine;
    
    private Coroutine colorTransitionCoroutine;

    private bool isInBossDeathCinematic;
    private Vector3 cinematicFocusPosition;
    private Coroutine bossDeathCinematicCoroutine;

    private PlayerController playerController;

    private void Start()
    {
        cam = GetComponent<Camera>();
        currentSmoothPosition = transform.position;
                 
        if (player != null)
        {
            playerController = player.GetComponent<PlayerController>();
        }
        
        globalVolume = FindFirstObjectByType<Volume>();
        if (globalVolume != null && globalVolume.profile != null)
        {
            globalVolume.profile.TryGet(out lensDistortion);
            globalVolume.profile.TryGet(out chromaticAberration);
        }
    }
    
    public void TriggerDimensionalRipple()
    {
        if (lensDistortion == null || chromaticAberration == null) return;
        
        if (rippleCoroutine != null) StopCoroutine(rippleCoroutine);
        rippleCoroutine = StartCoroutine(RippleRoutine());
    }
    
    private IEnumerator RippleRoutine()
    {
        // 1. 선이 깨지는 순간 렌즈를 확 일그러뜨리고 색을 분리시킴 (히트스탑 중에도 작동하도록 UnscaledTime 사용)
        lensDistortion.intensity.value = -0.5f; // 화면이 오목하게 빨려 들어감
        lensDistortion.scale.value = 0.9f;
        chromaticAberration.intensity.value = 1f; // 빨강/파랑 색수차 최대치

        float t = 0f;
        // 2. 0.2초(현실 시간)에 걸쳐 고무줄처럼 원래대로 스무스하게 복구
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 5f; 
            
            // Mathf.Lerp로 0을 향해 부드럽게 감소
            lensDistortion.intensity.value = Mathf.Lerp(-0.5f, 0f, t);
            lensDistortion.scale.value = Mathf.Lerp(0.9f, 1f, t);
            chromaticAberration.intensity.value = Mathf.Lerp(1f, 0f, t);
            
            yield return null;
        }

        // 초기화
        lensDistortion.intensity.value = 0f;
        lensDistortion.scale.value = 1f;
        chromaticAberration.intensity.value = 0f;
    }

    public void AddShake(float intensity, float duration = 0.5f)
    {
        shakeTrauma = Mathf.Min(shakeTrauma + intensity, 300.0f);
        
        if (duration > 0f)
        {
            // 설정한 시간(duration) 안에 트라우마가 정확히 0이 되도록 깎이는 속도를 수학적으로 계산합니다.
            currentShakeDecay = shakeTrauma / duration; 
        }
    }

    private void LateUpdate()
    {
        if (player == null || gridManager == null) return;

        // 보스 사망 연출 중에는 플레이어가 아닌 사망 지점을 추종한다.
        Vector3 focusPos = isInBossDeathCinematic ? cinematicFocusPosition : player.position;

        CellData currentCell = gridManager.GetCellAtPosition(focusPos);
        if (currentCell != null)
        {
            Vector3 targetPosition;
            float targetZoom;

            // 1. 기본 목표 좌표
            targetPosition = new Vector3(focusPos.x, focusPos.y, -10f);

            // 2. 줌 설정 (Zoom)
            if (currentCell.Depth == 0)
            {
                targetZoom = (gridManager.MapBounds.height / 2f) * zoomPadding;
            }
            else
            {
                targetZoom = (currentCell.ParentBounds.height / 2f) * zoomPadding;
            }

            // 보스 사망 연출 중에는 추가 줌인.
            if (isInBossDeathCinematic)
                targetZoom *= bossDeathZoomMultiplier;

            // 💡 깊이에 따른 줌 변화에 비례해 오프셋/셰이크를 스케일링하기 위한 기준값
            // 깊이 0(루트 맵)일 때의 줌을 1.0 기준으로 삼고, 더 깊은 셀일수록 작은 비율을 갖게 됩니다.
            float referenceZoom = (gridManager.MapBounds.height / 2f) * zoomPadding;
            float zoomScale = (referenceZoom > 0.0001f) ? (targetZoom / referenceZoom) : 1f;

            if (playerController != null && !isInBossDeathCinematic)
            {
                if (playerController.IsCharging)
                {
                    // Lerp를 사용해 1.0(원래 줌)에서 chargeZoomMultiplier(최대 줌아웃)까지 부드럽게 수치를 구합니다.
                    float zoomOutRatio = Mathf.Lerp(1f, chargeZoomMultiplier, playerController.ChargeRatio);
                    targetZoom *= zoomOutRatio;
                }
                
                Vector3 targetOffset = Vector3.zero;
                 
                if (playerController.IsCharging)
                {
                    targetOffset = (Vector3)playerController.InputDirection * (maxLookAhead * 0.8f * zoomScale);
                }
                else if (playerController.IsDashing)
                {
                    targetOffset = (Vector3)playerController.Velocity * lookAheadMultiplier * zoomScale;

                    float scaledMaxLookAhead = maxLookAhead * zoomScale;
                    if (targetOffset.magnitude > scaledMaxLookAhead)
                    {
                        targetOffset = targetOffset.normalized * scaledMaxLookAhead;
                    }
                }

                // ==========================================
                // 💡 시간이 멈춘 상태(Time.timeScale = 0)에서도 부드럽게 카메라가 이동하도록
                // Time.deltaTime 대신 Time.unscaledDeltaTime을 강제 주입합니다.
                // ==========================================
                currentLookAheadOffset = Vector3.SmoothDamp(currentLookAheadOffset, targetOffset, ref lookAheadVelocityRef, lookAheadSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                targetPosition += currentLookAheadOffset;
            }

            Rect mapBounds = gridManager.MapBounds;
            float targetCamHalfHeight = targetZoom;
            float targetCamHalfWidth = targetZoom * cam.aspect;

            float minX = mapBounds.xMin + targetCamHalfWidth - mapBoundaryPadding;
            float maxX = mapBounds.xMax - targetCamHalfWidth + mapBoundaryPadding;
            float minY = mapBounds.yMin + targetCamHalfHeight - mapBoundaryPadding;
            float maxY = mapBounds.yMax - targetCamHalfHeight + mapBoundaryPadding;

            if (minX > maxX) targetPosition.x = mapBounds.center.x;
            else targetPosition.x = Mathf.Clamp(targetPosition.x, minX, maxX);

            if (minY > maxY) targetPosition.y = mapBounds.center.y;
            else targetPosition.y = Mathf.Clamp(targetPosition.y, minY, maxY);

            // 💡 줌 & 위치 스무딩도 현실 시간계(Unscaled Time)로 변경
            float activeSmoothTime = isInBossDeathCinematic ? bossDeathFocusSmoothTime : smoothTime;
            cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, targetZoom, ref zoomVelocity, activeSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            currentSmoothPosition = Vector3.SmoothDamp(currentSmoothPosition, targetPosition, ref positionVelocity, activeSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            Vector3 finalPosition = currentSmoothPosition;

            // ==========================================
            // 💡 화면 흔들림(Camera Shake) 무관계 시간 연산
            // ==========================================
            if (shakeTrauma > 0f)
            {
                float shakePower = shakeTrauma * shakeTrauma;

                // 셰이크 오프셋은 "월드 유닛" 기준으로 더해지므로, 깊은 Depth(작은 orthographicSize)에서는
                // 같은 월드 오프셋이라도 화면 비율상 훨씬 크게 보입니다.
                // orthographicSize는 zoomScale에 선형 비례하므로, zoomScale을 선형(√ 아님)으로 곱해
                // 어느 Depth에서도 "화면에서 보이는 흔들림 크기"가 동일하게 유지되도록 합니다.
                float shakeMagnitude = shakePower * 2.0f * zoomScale;

                float offsetX = Random.Range(-1f, 1f) * shakeMagnitude;
                float offsetY = Random.Range(-1f, 1f) * shakeMagnitude;
                finalPosition += new Vector3(offsetX, offsetY, 0f);

                shakeTrauma -= Time.unscaledDeltaTime * currentShakeDecay;
                
                if (shakeTrauma < 0f) shakeTrauma = 0f;
            }

            transform.position = finalPosition;
        }
    }
    
    /// <summary>
    /// 스테이지 전환 등으로 플레이어를 순간이동시킨 직후 호출합니다.
    /// SmoothDamp가 관리하는 위치/줌을 모두 한 프레임에 목표값으로 맞추고 속도도 0으로 초기화해
    /// 카메라가 서서히 따라가지 않고 스냅되도록 합니다. 위치/줌만 조정하며 배경색 전환은 건드리지 않습니다.
    /// </summary>
    public void SnapToPlayer()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null || player == null || gridManager == null) return;

        CellData currentCell = gridManager.GetCellAtPosition(player.position);

        float targetZoom;
        if (currentCell != null && currentCell.Depth > 0)
            targetZoom = (currentCell.ParentBounds.height / 2f) * zoomPadding;
        else
            targetZoom = (gridManager.MapBounds.height / 2f) * zoomPadding;

        Vector3 targetPosition = new Vector3(player.position.x, player.position.y, -10f);

        // LateUpdate와 동일한 맵 경계 클램프 로직을 맞춰서 스냅 지점이 한 프레임 뒤 SmoothDamp 결과와 일치하게 합니다.
        Rect mapBounds = gridManager.MapBounds;
        float halfH = targetZoom;
        float halfW = targetZoom * cam.aspect;
        float minX = mapBounds.xMin + halfW - mapBoundaryPadding;
        float maxX = mapBounds.xMax - halfW + mapBoundaryPadding;
        float minY = mapBounds.yMin + halfH - mapBoundaryPadding;
        float maxY = mapBounds.yMax - halfH + mapBoundaryPadding;

        if (minX > maxX) targetPosition.x = mapBounds.center.x;
        else targetPosition.x = Mathf.Clamp(targetPosition.x, minX, maxX);
        if (minY > maxY) targetPosition.y = mapBounds.center.y;
        else targetPosition.y = Mathf.Clamp(targetPosition.y, minY, maxY);

        cam.orthographicSize = targetZoom;
        currentSmoothPosition = targetPosition;
        transform.position = targetPosition;

        zoomVelocity = 0f;
        positionVelocity = Vector3.zero;
        currentLookAheadOffset = Vector3.zero;
        lookAheadVelocityRef = Vector3.zero;
    }

    /// <summary>
    /// 보스 처치 시 카메라가 사망 지점으로 이동하면서 슬로우 모션을 재생하는 연출.
    /// 슬로우 모션 동안에도 unscaledTime 기반으로 카메라가 동작하므로 부드럽게 진행된다.
    /// onComplete 콜백은 timeScale 복귀까지 끝난 직후(현실 시간 기준) 호출된다.
    /// </summary>
    public void PlayBossDeathCinematic(Vector3 deathPosition, System.Action onComplete = null)
    {
        if (bossDeathCinematicCoroutine != null) StopCoroutine(bossDeathCinematicCoroutine);
        bossDeathCinematicCoroutine = StartCoroutine(BossDeathCinematicRoutine(deathPosition, onComplete));
    }

    private IEnumerator BossDeathCinematicRoutine(Vector3 deathPosition, System.Action onComplete)
    {
        cinematicFocusPosition = deathPosition;
        isInBossDeathCinematic = true;
        // 연출 시작 시 룩어헤드 오프셋이 남아 있으면 사망 지점이 아닌 곳을 비추므로 즉시 0으로 초기화.
        currentLookAheadOffset = Vector3.zero;
        lookAheadVelocityRef = Vector3.zero;
        Time.timeScale = bossDeathTimeScale;

        // 연출 동안 플레이어 조작과 일시정지 토글을 차단.
        if (GameManager.Instance != null) GameManager.Instance.SetCinematicLock(true);

        try
        {
            yield return new WaitForSecondsRealtime(bossDeathDuration);

            // timeScale을 부드럽게 1로 복귀.
            float elapsed = 0f;
            float startScale = Time.timeScale;
            float recoverDuration = Mathf.Max(0.0001f, bossDeathRecoverDuration);
            while (elapsed < recoverDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                Time.timeScale = Mathf.Lerp(startScale, 1f, elapsed / recoverDuration);
                yield return null;
            }
            Time.timeScale = 1f;
        }
        finally
        {
            isInBossDeathCinematic = false;
            bossDeathCinematicCoroutine = null;
            if (GameManager.Instance != null) GameManager.Instance.SetCinematicLock(false);
        }

        onComplete?.Invoke();
    }

    /// <summary>
    /// 카메라의 배경색(솔리드 컬러)을 지정된 시간에 걸쳐 부드럽게 변경합니다.
    /// </summary>
    public void TransitionBackgroundColor(Color targetColor, float duration = 2.0f)
    {
        if (cam == null) cam = GetComponent<Camera>();
        
        // 기존에 진행 중인 색상 변경 연출이 있다면 멈춤 (꼬임 방지)
        if (colorTransitionCoroutine != null) StopCoroutine(colorTransitionCoroutine);
        
        colorTransitionCoroutine = StartCoroutine(ColorTransitionRoutine(targetColor, duration));
    }

    private IEnumerator ColorTransitionRoutine(Color targetColor, float duration)
    {
        Color startColor = cam.backgroundColor;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime; // 히트스탑 중에도 색이 변하도록 unscaledTime 사용
            cam.backgroundColor = Color.Lerp(startColor, targetColor, elapsed / duration);
            yield return null;
        }

        cam.backgroundColor = targetColor;
        colorTransitionCoroutine = null;
    }
}