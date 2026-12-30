using UnityEngine;

/// <summary>
/// 적 머리 위에 붙는 SpriteRenderer 기반 체력바 뷰. 자체 Update로 보간/페이드를 처리한다.
/// 외부에서는 OnHealthChanged(ratio)만 호출하면 데미지 애니메이션이 자동 재생된다.
/// Fill은 pivot이 좌측(-0.5)이어야 좌→우로 줄어든다.
/// Draw Mode가 Sliced/Tiled면 SpriteRenderer.size로, Simple이면 transform.localScale로 자동 처리.
/// </summary>
[DisallowMultipleComponent]
public class EnemyHealthBarView : MonoBehaviour
{
    [Tooltip("배경(테두리) 스프라이트.")]
    [SerializeField] private SpriteRenderer background;

    [Tooltip("HP 비율에 따라 X축으로 줄어드는 채움 스프라이트. pivot은 좌측이어야 함.")]
    [SerializeField] private SpriteRenderer fill;

    [Tooltip("채움이 목표 비율로 따라가는 속도(초당 비율 변화량).")]
    [SerializeField] private float fillSpeed = 4f;

    [Tooltip("적이 카메라 화면 상단 N%에 진입하면 체력바를 아래로 뒤집고, 하단 N%에 진입하면 다시 위로 복귀시킨다. 가운데 영역에서는 직전 상태 유지(히스테리시스).")]
    [Range(0f, 50f)]
    [SerializeField] private float flipZonePercent = 25f;

    private Vector3 fillBaseScale = Vector3.one;
    private Vector2 fillBaseSize = Vector2.one;
    private Vector3 worldOffset;
    private Vector3 baseScale = Vector3.one;
    private Camera cachedCamera;
    private bool flipped;

    private float currentRatio = 1f;
    private float targetRatio = 1f;

    private void Awake()
    {
        if (fill != null)
        {
            fillBaseScale = fill.transform.localScale;
            if (fill.drawMode != SpriteDrawMode.Simple)
                fillBaseSize = fill.size;
        }

        // 프리팹의 localPosition을 월드 오프셋으로 사용해 부모 회전의 영향을 받지 않게 한다.
        worldOffset = transform.localPosition;
        baseScale = transform.localScale;

        // 스폰 시점부터 보이도록 알파 1
        ApplyAlpha(1f);
        ApplyRatio(1f);
    }

    private void Update()
    {
        // 채움 보간 → 매 프레임 SetRatio 호출
        currentRatio = Mathf.MoveTowards(currentRatio, targetRatio, fillSpeed * Time.deltaTime);
        ApplyRatio(currentRatio);
    }

    private void LateUpdate()
    {
        // 부모(적) 회전이 위치/회전에 영향을 주지 않도록 월드 기준으로 고정. 스케일은 부모 영향 유지.
        Transform parent = transform.parent;
        if (parent != null)
        {
            // 화면 상단 N%에 들어오면 flip(체력바 아래쪽), 하단 N%에 들어오면 unflip(체력바 위쪽).
            // 가운데 영역은 직전 상태를 유지해 경계 근처에서 깜빡임 방지.
            Camera cam = GetReferenceCamera();
            if (cam != null)
            {
                float zoneFraction = Mathf.Clamp(flipZonePercent, 0f, 50f) / 100f;
                Vector3 viewport = cam.WorldToViewportPoint(parent.position);
                if (viewport.y > 1f - zoneFraction)
                    flipped = true;
                else if (viewport.y < zoneFraction)
                    flipped = false;
            }

            float offsetMagnitudeY = Mathf.Abs(worldOffset.y);
            Vector3 offset = worldOffset;
            offset.y = flipped ? -offsetMagnitudeY : offsetMagnitudeY;
            transform.position = parent.position + offset;

            float scaleMagnitudeY = Mathf.Abs(baseScale.y);
            Vector3 scale = baseScale;
            scale.y = flipped ? -scaleMagnitudeY : scaleMagnitudeY;
            transform.localScale = scale;
        }
        transform.rotation = Quaternion.identity;
    }

    private Camera GetReferenceCamera()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;
        return cachedCamera;
    }

    /// <summary>EnemyController가 데미지 받을 때마다 호출. 새 비율로 보간 시작.</summary>
    public void OnHealthChanged(float ratio01)
    {
        targetRatio = Mathf.Clamp01(ratio01);
    }

    private void ApplyRatio(float r)
    {
        if (fill == null) return;
        r = Mathf.Clamp01(r);

        if (fill.drawMode != SpriteDrawMode.Simple)
        {
            fill.size = new Vector2(fillBaseSize.x * r, fillBaseSize.y);
        }
        else
        {
            Vector3 s = fillBaseScale;
            s.x = fillBaseScale.x * r;
            fill.transform.localScale = s;
        }
    }

    private void ApplyAlpha(float a)
    {
        a = Mathf.Clamp01(a);
        if (background != null)
        {
            Color c = background.color;
            c.a = a;
            background.color = c;
        }
        if (fill != null)
        {
            Color c = fill.color;
            c.a = a;
            fill.color = c;
        }
    }
}
