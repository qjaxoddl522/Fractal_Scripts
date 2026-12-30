using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 획득한 핵심 증강(Core Augment)을 <see cref="AugmentInfo"/> 프리팹으로 나열하는 매니저 패널.
/// 증강 선택 시 설명을 슬라이드 인, 스테이지 진입 시 슬라이드 아웃한다.
/// </summary>
[DisallowMultipleComponent]
public class AugmentPanel : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private CoreAugmentRunner coreAugmentRunner;
    [SerializeField] private RunOrchestrator orchestrator;

    [Header("슬롯")]
    [Tooltip("AugmentInfo 컴포넌트가 부착된 프리팹. 아이콘 크기·설명 레이아웃은 프리팹 자체에서 설정.")]
    [SerializeField] private AugmentInfo augmentInfoPrefab;
    [Tooltip("슬롯이 배치될 부모(HorizontalLayoutGroup 권장).")]
    [SerializeField] private Transform slotParent;

    [Header("획득 연출")]
    [SerializeField] private float popInDuration = 0.3f;
    [SerializeField] private float popOvershoot = 1.3f;
    [SerializeField] private Color acquireFlashColor = new Color(1f, 0.9f, 0.3f, 1f);
    [SerializeField] private float flashDuration = 0.25f;

    private readonly List<AugmentInfo> slots = new List<AugmentInfo>();

    private void OnEnable()
    {
        AugmentManager.OnCoreAugmentChosen += HandleCoreAugmentChosen;

        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented += HandleChoicePresented;
            orchestrator.OnPostBossFractalPresented += HandleChoicePresented;
            orchestrator.OnFractalChoiceEntered += HandleStageEntered;
        }

        SyncWithRunner();
    }

    private void OnDisable()
    {
        AugmentManager.OnCoreAugmentChosen -= HandleCoreAugmentChosen;

        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented -= HandleChoicePresented;
            orchestrator.OnPostBossFractalPresented -= HandleChoicePresented;
            orchestrator.OnFractalChoiceEntered -= HandleStageEntered;
        }
    }

    private void SyncWithRunner()
    {
        if (coreAugmentRunner == null) return;

        for (int i = 0; i < coreAugmentRunner.ActiveCount; i++)
        {
            CoreAugmentDefinition def = coreAugmentRunner.GetActiveDefinitionAt(i);
            if (def == null) continue;

            bool alreadyTracked = false;
            for (int j = 0; j < slots.Count; j++)
            {
                if (slots[j].Definition == def) { alreadyTracked = true; break; }
            }

            if (!alreadyTracked)
                CreateSlot(def, animate: false);
        }
    }

    private void HandleCoreAugmentChosen(CoreAugmentType type, string label, IReadOnlyList<string> offered)
    {
        if (coreAugmentRunner == null) return;

        CoreAugmentDefinition def = coreAugmentRunner.ActiveDefinition;
        if (def == null || def.Type != type) return;

        CreateSlot(def, animate: true);
    }

    /// <summary>증강 선택 화면이 열리면 모든 슬롯의 설명을 슬라이드 인한다.</summary>
    private void HandleChoicePresented(IReadOnlyList<Rect> rects)
    {
        for (int i = 0; i < slots.Count; i++)
            slots[i].SlideIn();
    }

    /// <summary>스테이지에 진입하면 모든 슬롯의 설명을 슬라이드 아웃한다.</summary>
    private void HandleStageEntered(Rect entered)
    {
        for (int i = 0; i < slots.Count; i++)
            slots[i].SlideOut();
    }

    private void CreateSlot(CoreAugmentDefinition def, bool animate)
    {
        if (augmentInfoPrefab == null || slotParent == null || def == null) return;

        AugmentInfo info = Instantiate(augmentInfoPrefab, slotParent);
        info.Initialize(def);
        slots.Add(info);

        if (animate)
        {
            Image img = info.GetComponentInChildren<Image>();
            StartCoroutine(PopInThenSlideDescription(info, img));
        }
    }

    /// <summary>아이콘 Pop-in 연출이 끝난 뒤 설명 패널을 슬라이드 인한다.</summary>
    private IEnumerator PopInThenSlideDescription(AugmentInfo info, Image img)
    {
        RectTransform rt = info.GetComponent<RectTransform>();
        if (rt == null) yield break;

        Vector3 targetScale = rt.localScale;
        Color originalColor = img != null ? img.color : Color.white;

        rt.localScale = Vector3.zero;
        float t = 0f;
        while (t < popInDuration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / popInDuration);
            rt.localScale = targetScale * BounceEaseOut(u, popOvershoot);
            yield return null;
        }
        rt.localScale = targetScale;

        if (img != null)
        {
            img.color = acquireFlashColor;
            t = 0f;
            while (t < flashDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / flashDuration);
                img.color = Color.Lerp(acquireFlashColor, originalColor, u);
                yield return null;
            }
            img.color = originalColor;
        }

        info.SlideIn();
    }

    private static float BounceEaseOut(float t, float overshoot)
    {
        if (t < 0.5f)
            return Mathf.Lerp(0f, overshoot, t / 0.5f);
        float u = (t - 0.5f) / 0.5f;
        return Mathf.Lerp(overshoot, 1f, u * u);
    }
}
