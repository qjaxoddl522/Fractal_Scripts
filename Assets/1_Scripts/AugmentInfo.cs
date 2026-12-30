using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// AugmentInfo 프리팹에 부착하는 컴포넌트.
/// 아이콘 이미지를 표시하고, 설명 패널을 슬라이드 애니메이션으로 열고 닫는다.
/// <para>
/// 프리팹 권장 구조:
/// <code>
/// AugmentInfo (root — Image + 이 스크립트)
///   ├─ IconImage          (Image — 증강 아이콘)
///   └─ DescriptionPanel   (기본 비활성, 아이콘 좌측에 앵커)
///        └─ BodyText      (TMP_Text)
/// </code>
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class AugmentInfo : MonoBehaviour
{
    [Header("자식 참조 (프리팹 내부)")]
    [SerializeField] private Image iconImage;
    [SerializeField] private GameObject descriptionPanel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;

    [Header("슬라이드 설정")]
    [Tooltip("슬라이드 애니메이션 시간(초).")]
    [SerializeField] private float slideDuration = 0.3f;

    private CoreAugmentDefinition def;
    private bool isDescriptionVisible;

    private RectTransform descriptionRT;
    private Vector2 restPosition;
    private Vector2 hiddenPosition;
    private Coroutine slideCoroutine;

    public CoreAugmentDefinition Definition => def;

    /// <summary>
    /// 패널이 인스턴스 생성 직후 호출. 아이콘·텍스트를 세팅하고 설명 패널을 숨긴다.
    /// </summary>
    public void Initialize(CoreAugmentDefinition definition)
    {
        def = definition;

        if (iconImage != null && def.Icon != null)
        {
            iconImage.sprite = def.Icon;
            iconImage.preserveAspect = true;
        }

        if (titleText != null) titleText.text = def.DisplayLabel;
        if (bodyText != null) bodyText.text = def.Description;

        CacheDescriptionLayout();
        HideDescription();
    }

    private void CacheDescriptionLayout()
    {
        if (descriptionPanel == null) return;

        descriptionRT = descriptionPanel.GetComponent<RectTransform>();
        if (descriptionRT == null) return;

        WrapWithMask();

        restPosition = Vector2.zero;
        hiddenPosition = Vector2.right * descriptionRT.rect.width;
    }

    /// <summary>
    /// DescriptionPanel을 RectMask2D 래퍼로 감싸서 슬라이드 시 텍스트가 밖으로 삐져나오지 않게 한다.
    /// 래퍼가 원래 DescriptionPanel 위치에 고정되고, DescriptionPanel은 래퍼 안에서 이동한다.
    /// </summary>
    private void WrapWithMask()
    {
        Transform originalParent = descriptionRT.parent;
        int siblingIndex = descriptionRT.GetSiblingIndex();

        GameObject maskObj = new GameObject("DescriptionMask",
            typeof(RectTransform), typeof(RectMask2D));
        RectTransform maskRT = maskObj.GetComponent<RectTransform>();

        maskRT.SetParent(originalParent, false);
        maskRT.SetSiblingIndex(siblingIndex);

        maskRT.anchorMin = descriptionRT.anchorMin;
        maskRT.anchorMax = descriptionRT.anchorMax;
        maskRT.pivot = descriptionRT.pivot;
        maskRT.anchoredPosition = descriptionRT.anchoredPosition;
        maskRT.sizeDelta = descriptionRT.sizeDelta;

        descriptionRT.SetParent(maskRT, false);
        descriptionRT.anchorMin = Vector2.zero;
        descriptionRT.anchorMax = Vector2.one;
        descriptionRT.pivot = new Vector2(0.5f, 0.5f);
        descriptionRT.anchoredPosition = Vector2.zero;
        descriptionRT.sizeDelta = Vector2.zero;
    }

    // ─── 즉시 표시/숨김 ───

    public void ShowDescription()
    {
        StopSlide();
        isDescriptionVisible = true;
        if (descriptionPanel != null)
            descriptionPanel.SetActive(true);
        if (descriptionRT != null)
            descriptionRT.anchoredPosition = restPosition;
    }

    public void HideDescription()
    {
        StopSlide();
        isDescriptionVisible = false;
        if (descriptionPanel != null)
            descriptionPanel.SetActive(false);
        if (descriptionRT != null)
            descriptionRT.anchoredPosition = hiddenPosition;
    }

    // ─── 슬라이드 애니메이션 (증강 획득 / 스테이지 진입용) ───

    /// <summary>설명 패널을 오른쪽에서 프리팹상 위치까지 슬라이드 인.</summary>
    public void SlideIn()
    {
        if (descriptionRT == null || isDescriptionVisible) return;
        StopSlide();
        descriptionPanel.SetActive(true);
        isDescriptionVisible = true;
        descriptionRT.anchoredPosition = hiddenPosition;
        slideCoroutine = StartCoroutine(SlideRoutine(hiddenPosition, restPosition, false));
    }

    /// <summary>설명 패널을 프리팹상 위치에서 오른쪽으로 슬라이드 아웃 후 비활성화.</summary>
    public void SlideOut()
    {
        if (descriptionRT == null || !isDescriptionVisible) return;
        StopSlide();
        slideCoroutine = StartCoroutine(SlideRoutine(restPosition, hiddenPosition, true));
    }

    private IEnumerator SlideRoutine(Vector2 from, Vector2 to, bool deactivateOnComplete)
    {
        float t = 0f;
        while (t < slideDuration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / slideDuration);
            float eased = 1f - (1f - u) * (1f - u);
            descriptionRT.anchoredPosition = Vector2.Lerp(from, to, eased);
            yield return null;
        }

        descriptionRT.anchoredPosition = to;

        if (deactivateOnComplete)
        {
            isDescriptionVisible = false;
            descriptionPanel.SetActive(false);
        }

        slideCoroutine = null;
    }

    private void StopSlide()
    {
        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }
    }
}
