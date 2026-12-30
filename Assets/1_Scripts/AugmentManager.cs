using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class AugmentManager : MonoBehaviour
{
    /// <summary>증강 선택 시 발생. (chosenType, displayLabel, offeredTypes)</summary>
    public static event Action<AugmentType, string, IReadOnlyList<string>> OnAugmentChosen;

    /// <summary>핵심 증강 선택 시 발생. (chosenType, displayLabel, offeredTypes)</summary>
    public static event Action<CoreAugmentType, string, IReadOnlyList<string>> OnCoreAugmentChosen;

    [Header("참조")]
    [SerializeField] private RunOrchestrator orchestrator;
    [SerializeField] private RunFlowController runFlow;
    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerFractalHealth playerHealth;
    [SerializeField] private PlayerFragmentCritSettings playerCritSettings;
    [SerializeField] private CoreAugmentRunner coreAugmentRunner;

    [Header("테마별 증강 풀")]
    [SerializeField] private List<AugmentDefinition> attackPool = new List<AugmentDefinition>();
    [SerializeField] private List<AugmentDefinition> utilityPool = new List<AugmentDefinition>();
    [SerializeField] private List<AugmentDefinition> defensePool = new List<AugmentDefinition>();

    [Header("표시")]
    [SerializeField] private GameObject augmentLabelPrefab;
    [SerializeField] private Transform labelParent;
    [SerializeField] private float labelScalePerRectWidth = 0.08f;
    [Tooltip("핵심 증강 라벨에서 description을 displayLabel 대비 어느 비율로 표시할지(%). 60 = 60% 크기")]
    [Range(20f, 100f)]
    [SerializeField] private float descriptionSizePercent = 60f;

    [Header("보스 처치 후 보상 및 클리어 방")]
    [Tooltip("핵심 증강이 제시되지 않는 회차의 보스 처치 후 프랙탈에 표시되는 라벨.")]
    [SerializeField] private string postBossRewardLabel = "체력 회복";
    
    [Tooltip("마지막 스테이지 보스를 잡고 열리는 최종 클리어 방에 표시할 텍스트")]
    [SerializeField] private string finalClearRoomLabel = "해방";

    [Header("핵심 증강 (Core Augment) — 1스테이지 클리어 후")]
    [Tooltip("1스테이지 보스 처치 후 제시할 핵심 증강 풀 (4개 등록, 그 중 3개가 랜덤 제시됨).")]
    [SerializeField] private List<CoreAugmentDefinition> coreAugmentPool = new List<CoreAugmentDefinition>();

    [Header("핵심 증강 (Core Augment) — 2스테이지 클리어 후")]
    [Tooltip("2스테이지 보스 처치 후 제시할 핵심 증강 풀 (4개 등록, 그 중 3개가 랜덤 제시됨).")]
    [SerializeField] private List<CoreAugmentDefinition> coreAugmentPool2 = new List<CoreAugmentDefinition>();

    [Header("보스 보상 플로팅 텍스트")]
    [Tooltip("생성 후 제자리에 머무르는 시간(초).")]
    [SerializeField] private float floatingHoldDuration = 0.6f;
    [Tooltip("홀드 후 플레이어에게 빨려 들어가는 시간(초).")]
    [SerializeField] private float floatingShrinkDuration = 0.6f;

    private readonly List<Rect> currentChoiceRects = new List<Rect>();
    private readonly List<AugmentDefinition> rectOffers = new List<AugmentDefinition>();
    private readonly List<GameObject> choiceLabels = new List<GameObject>();

    private const int ThemeCount = 3;

    private GameObject labelPostBoss;
    private Rect postBossRewardRect;

    private readonly List<Rect> postBossChoiceRects = new List<Rect>();
    private readonly List<CoreAugmentDefinition> postBossCoreOffers = new List<CoreAugmentDefinition>();
    private readonly List<GameObject> postBossLabels = new List<GameObject>();
    private bool useCoreAugmentFlow;
    private bool useCoreAugmentFlow2;

    private void Reset()
    {
        orchestrator = FindFirstObjectByType<RunOrchestrator>();
        runFlow = FindFirstObjectByType<RunFlowController>();
        player = FindFirstObjectByType<PlayerController>();
        playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
        playerCritSettings = FindFirstObjectByType<PlayerFragmentCritSettings>();
        coreAugmentRunner = FindFirstObjectByType<CoreAugmentRunner>();
    }

    private void OnEnable()
    {
        if (orchestrator == null) orchestrator = FindFirstObjectByType<RunOrchestrator>();
        if (runFlow == null) runFlow = FindFirstObjectByType<RunFlowController>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
        if (playerCritSettings == null) playerCritSettings = FindFirstObjectByType<PlayerFragmentCritSettings>();

        useCoreAugmentFlow = coreAugmentPool != null && coreAugmentPool.Count > 0;
        useCoreAugmentFlow2 = coreAugmentPool2 != null && coreAugmentPool2.Count > 0;

        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented += HandlePresented;
            orchestrator.OnFractalChoiceEntered += HandleEntered;
            orchestrator.OnPostBossFractalPresented += HandlePostBossPresented;
            orchestrator.OnPostBossFractalEntered += HandlePostBossEntered;
            orchestrator.OnBossDefeated += HandleBossDefeated;

            orchestrator.OverrideChoiceCount = ThemeCount;

            if (useCoreAugmentFlow)
                orchestrator.PostBossChoiceCount = ThemeCount;
        }

        if (coreAugmentRunner == null && player != null)
            coreAugmentRunner = player.GetComponent<CoreAugmentRunner>();
    }

    private void OnDisable()
    {
        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented -= HandlePresented;
            orchestrator.OnFractalChoiceEntered -= HandleEntered;
            orchestrator.OnPostBossFractalPresented -= HandlePostBossPresented;
            orchestrator.OnPostBossFractalEntered -= HandlePostBossEntered;
            orchestrator.OnBossDefeated -= HandleBossDefeated;

            orchestrator.OverrideChoiceCount = 0;
            orchestrator.PostBossChoiceCount = 1;
        }
        DestroyChoiceLabels();
        DestroyPostBossLabels();
        DestroyLabel(ref labelPostBoss);
    }

    private void HandlePresented(IReadOnlyList<Rect> rects)
    {
        DestroyChoiceLabels();

        currentChoiceRects.Clear();
        rectOffers.Clear();
        for (int i = 0; i < rects.Count; i++)
            currentChoiceRects.Add(rects[i]);

        AssignThemedOffers(rects);
    }

    private void AssignThemedOffers(IReadOnlyList<Rect> rects)
    {
        for (int r = 0; r < rects.Count; r++)
        {
            List<AugmentDefinition> themePool = GetThemePool(r);
            AugmentDefinition def = PickRandomValid(themePool);
            rectOffers.Add(def);

            GameObject lbl = null;
            if (def != null && FractalChoiceEntryGate.IsValidRect(rects[r]))
                lbl = CreateLabelText(rects[r], def.DisplayLabel);
            choiceLabels.Add(lbl);
        }
    }

    private List<AugmentDefinition> GetThemePool(int themeIndex)
    {
        switch (themeIndex % ThemeCount)
        {
            case 0: return attackPool;
            case 1: return utilityPool;
            case 2: return defensePool;
            default: return attackPool;
        }
    }

    private static AugmentDefinition PickRandomValid(List<AugmentDefinition> pool)
    {
        if (pool == null || pool.Count == 0) return null;
        List<AugmentDefinition> valid = new List<AugmentDefinition>();
        for (int i = 0; i < pool.Count; i++)
            if (pool[i] != null) valid.Add(pool[i]);
        if (valid.Count == 0) return null;
        return valid[UnityEngine.Random.Range(0, valid.Count)];
    }

    private void HandleEntered(Rect entered)
    {
        int chosenIndex = -1;
        AugmentDefinition chosen = null;
        for (int i = 0; i < currentChoiceRects.Count && i < rectOffers.Count; i++)
        {
            if (RectsMatchApprox(entered, currentChoiceRects[i]))
            {
                chosenIndex = i;
                chosen = rectOffers[i];
                break;
            }
        }

        for (int i = 0; i < choiceLabels.Count; i++)
        {
            if (choiceLabels[i] == null) continue;

            if (i == chosenIndex)
            {
                TMP_Text text = choiceLabels[i].GetComponentInChildren<TMP_Text>();
                float startScale = choiceLabels[i].transform.localScale.x;
                StartCoroutine(HoldThenShrinkToPlayer(choiceLabels[i], text, startScale));
            }
            else
            {
                Destroy(choiceLabels[i]);
            }
        }
        choiceLabels.Clear();

        if (chosen != null)
        {
            List<string> offered = new List<string>();
            for (int i = 0; i < rectOffers.Count; i++)
                offered.Add(rectOffers[i] != null ? rectOffers[i].Type.ToString() : "None");
            OnAugmentChosen?.Invoke(chosen.Type, chosen.DisplayLabel, offered);
            Apply(chosen);
        }
    }

    private void Apply(AugmentDefinition d)
    {
        if (d == null) return;

        if (SoundManager.soundManager != null)
            SoundManager.soundManager.PlaySFX(SoundManager.SFX.PickSkill);

        switch (d.Type)
        {
            case AugmentType.MoveSpeed:
                if (player != null) player.AddMoveSpeed(d.Amount);
                break;
            case AugmentType.BulletCount:
                if (player != null) player.AddWaveBulletCount(Mathf.RoundToInt(d.Amount));
                break;
            case AugmentType.BulletDamage:
                if (player != null) player.AddWaveBulletDamage(Mathf.RoundToInt(d.Amount));
                break;
            case AugmentType.MaxHealth:
                if (playerHealth != null)
                {
                    int add = Mathf.RoundToInt(d.Amount);
                    playerHealth.SetMaxHearts(playerHealth.MaxHearts + add, refillToMax: false);
                    if (add > 0) playerHealth.RestoreHearts(add);
                }
                break;
            case AugmentType.FullHeal:
                if (playerHealth != null) playerHealth.Refill();
                break;
            case AugmentType.CritChance:
                if (playerCritSettings != null) playerCritSettings.AddCritChance(d.Amount);
                break;
            case AugmentType.CritDamageMultiplier:
                if (playerCritSettings != null) playerCritSettings.AddCritDamageMultiplier(d.Amount);
                break;
            case AugmentType.BulletSpeed:
                if (player != null) player.AddWaveBulletSpeed(d.Amount);
                break;
            case AugmentType.BulletScale:
                if (player != null) player.AddWaveBulletScale(d.Amount);
                break;
        }

        Debug.Log($"[Augment] 지급: {d.DisplayLabel} (type={d.Type}, amount={d.Amount})");
    }

    private void DestroyChoiceLabels()
    {
        for (int i = 0; i < choiceLabels.Count; i++)
            if (choiceLabels[i] != null) Destroy(choiceLabels[i]);
        choiceLabels.Clear();
    }

    private void DestroyPostBossLabels()
    {
        for (int i = 0; i < postBossLabels.Count; i++)
            if (postBossLabels[i] != null) Destroy(postBossLabels[i]);
        postBossLabels.Clear();
    }

    private GameObject CreateLabelText(Rect rect, string labelText, string description = null)
    {
        if (augmentLabelPrefab == null) return null;

        Transform parent = labelParent != null ? labelParent : transform;
        Vector3 pos = new Vector3(rect.center.x, rect.center.y, 0f);
        GameObject go = Instantiate(augmentLabelPrefab, pos, Quaternion.identity, parent);

        float scale = Mathf.Max(0.01f, rect.width * labelScalePerRectWidth);
        go.transform.localScale = Vector3.one * scale;

        TMP_Text text = go.GetComponentInChildren<TMP_Text>();
        if (text != null)
        {
            if (!string.IsNullOrEmpty(description))
            {
                // TMP rich text size 태그로 설명을 작은 크기로 두 번째 줄에 표시.
                text.text = $"{labelText}\n<size={descriptionSizePercent:0}%>{description}</size>";
                text.richText = true;
            }
            else
            {
                text.text = labelText;
            }
        }

        return go;
    }

    private void HandlePostBossPresented(IReadOnlyList<Rect> rects)
    {
        DestroyLabel(ref labelPostBoss);
        DestroyPostBossLabels();
        postBossChoiceRects.Clear();
        postBossCoreOffers.Clear();

        if (rects == null || rects.Count == 0) return;

        if (!HasNextStageAfterCurrent())
        {
            if (FractalChoiceEntryGate.IsValidRect(rects[0]))
                labelPostBoss = CreateLabelText(rects[0], finalClearRoomLabel);
            return;
        }

        List<CoreAugmentDefinition> activePool = GetActiveCorePool();
        if (activePool != null && activePool.Count > 0 && rects.Count >= 2)
        {
            List<CoreAugmentDefinition> picked = PickRandomCoreAugments(activePool, ThemeCount);
            for (int i = 0; i < rects.Count && i < picked.Count; i++)
            {
                postBossChoiceRects.Add(rects[i]);
                postBossCoreOffers.Add(picked[i]);

                GameObject lbl = null;
                if (FractalChoiceEntryGate.IsValidRect(rects[i]))
                    lbl = CreateLabelText(rects[i], picked[i].DisplayLabel, picked[i].Description);
                postBossLabels.Add(lbl);
            }
        }
        else
        {
            postBossRewardRect = rects[0];
            if (FractalChoiceEntryGate.IsValidRect(rects[0]))
                labelPostBoss = CreateLabelText(rects[0], postBossRewardLabel);
        }
    }

    /// <summary>
    /// 첫 번째 스테이지를 막 클리어한 시점인지 여부.
    /// HandlePostBossPresented가 호출될 때 <see cref="RunFlowController.CurrentStageIndex"/>는
    /// 아직 증가 전(=방금 클리어한 스테이지 인덱스)이므로 0이면 첫 클리어.
    /// </summary>
    private bool IsFirstStageClear()
    {
        return runFlow != null && runFlow.CurrentStageIndex == 0;
    }

    /// <summary>두 번째 스테이지(currentStageIndex == 1)를 막 클리어한 시점인지 여부.</summary>
    private bool IsSecondStageClear()
    {
        return runFlow != null && runFlow.CurrentStageIndex == 1;
    }

    /// <summary>현재 클리어한 스테이지에 맞는 핵심 증강 풀을 반환. 해당 없으면 null.</summary>
    private List<CoreAugmentDefinition> GetActiveCorePool()
    {
        if (useCoreAugmentFlow && IsFirstStageClear())
            return coreAugmentPool;
        if (useCoreAugmentFlow2 && IsSecondStageClear())
            return coreAugmentPool2;
        return null;
    }

    private void HandlePostBossEntered(Rect rect, int chosenIndex)
    {
        DestroyLabel(ref labelPostBoss);

        if (!HasNextStageAfterCurrent())
        {
            DestroyPostBossLabels();
            return;
        }

        if (postBossCoreOffers.Count > 0)
        {
            ApplyCoreAugmentChoice(chosenIndex);
        }
        else
        {
            DestroyPostBossLabels();
            ApplyPostBossFixedReward();
        }

        // 다음 보스 처치 시점에 핵심 증강 풀이 남아 있으면 복수 선택지를 유지,
        // 없으면 단일 회복 보상으로 떨어뜨린다.
        bool nextBossNeedsCorePool = useCoreAugmentFlow2 && IsFirstStageClear();
        if (orchestrator != null)
            orchestrator.PostBossChoiceCount = nextBossNeedsCorePool ? ThemeCount : 1;
    }

    private void HandleBossDefeated()
    {
        if (playerHealth != null) playerHealth.Refill();
    }

    private void ApplyCoreAugmentChoice(int chosenIndex)
    {
        CoreAugmentDefinition chosen = null;
        if (chosenIndex >= 0 && chosenIndex < postBossCoreOffers.Count)
            chosen = postBossCoreOffers[chosenIndex];

        for (int i = 0; i < postBossLabels.Count; i++)
        {
            if (postBossLabels[i] == null) continue;
            if (i == chosenIndex)
            {
                TMP_Text text = postBossLabels[i].GetComponentInChildren<TMP_Text>();
                float startScale = postBossLabels[i].transform.localScale.x;
                StartCoroutine(HoldThenShrinkToPlayer(postBossLabels[i], text, startScale));
            }
            else
            {
                Destroy(postBossLabels[i]);
            }
        }
        postBossLabels.Clear();

        if (chosen != null && coreAugmentRunner != null)
        {
            coreAugmentRunner.ActivateAugment(chosen);
            if (SoundManager.soundManager != null)
                SoundManager.soundManager.PlaySFX(SoundManager.SFX.PickSkill);
            Debug.Log($"[Augment] 핵심 증강 선택: {chosen.DisplayLabel} ({chosen.Type})");

            List<string> offered = new List<string>();
            for (int i = 0; i < postBossCoreOffers.Count; i++)
                offered.Add(postBossCoreOffers[i] != null ? postBossCoreOffers[i].Type.ToString() : "None");
            OnCoreAugmentChosen?.Invoke(chosen.Type, chosen.DisplayLabel, offered);
        }
        else
        {
            Debug.Log("[Augment] 보스 처치 후 보상: 풀회복 (핵심 증강 적용 실패)");
        }

        postBossChoiceRects.Clear();
        postBossCoreOffers.Clear();
    }

    private List<CoreAugmentDefinition> PickRandomCoreAugments(List<CoreAugmentDefinition> pool, int count)
    {
        List<CoreAugmentDefinition> valid = new List<CoreAugmentDefinition>();
        for (int i = 0; i < pool.Count; i++)
            if (pool[i] != null) valid.Add(pool[i]);

        for (int i = valid.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            CoreAugmentDefinition tmp = valid[i];
            valid[i] = valid[j];
            valid[j] = tmp;
        }

        int take = Mathf.Min(count, valid.Count);
        return valid.GetRange(0, take);
    }

    private bool HasNextStageAfterCurrent()
    {
        if (runFlow == null) return false;
        return runFlow.CurrentStageIndex + 1 < runFlow.StageCount;
    }

    private void ApplyPostBossFixedReward()
    {
        // 풀회복은 보스 처치 시점(HandleBossDefeated)으로 옮겨졌음. 여기는 별도 처리 없음.
    }

    private IEnumerator HoldThenShrinkToPlayer(GameObject go, TMP_Text text, float startScale)
    {
        Color startColor = text != null ? text.color : Color.white;

        float holdElapsed = 0f;
        while (holdElapsed < floatingHoldDuration)
        {
            holdElapsed += Time.deltaTime;
            yield return null;
        }

        Vector3 origin = go.transform.position;
        float shrinkElapsed = 0f;

        while (shrinkElapsed < floatingShrinkDuration)
        {
            shrinkElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(shrinkElapsed / floatingShrinkDuration);
            float eased = t * t;

            Vector3 target = player != null ? player.transform.position : origin;
            go.transform.position = Vector3.Lerp(origin, target, eased);
            go.transform.localScale = Vector3.one * Mathf.Lerp(startScale, 0f, eased);

            if (text != null)
            {
                Color c = startColor;
                c.a = 1f - eased;
                text.color = c;
            }

            yield return null;
        }

        Destroy(go);
    }

    private static void DestroyLabel(ref GameObject label)
    {
        if (label != null) Destroy(label);
        label = null;
    }

    private static bool RectsMatchApprox(Rect a, Rect b)
    {
        const float eps = 1e-3f;
        return Mathf.Abs(a.xMin - b.xMin) < eps && Mathf.Abs(a.yMin - b.yMin) < eps && 
               Mathf.Abs(a.width - b.width) < eps && Mathf.Abs(a.height - b.height) < eps;
    }
}
