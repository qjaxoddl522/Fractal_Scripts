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

    [Header("참조")]
    [SerializeField] private RunOrchestrator orchestrator;
    [SerializeField] private RunFlowController runFlow;
    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerFractalHealth playerHealth;
    [SerializeField] private PlayerFragmentCritSettings playerCritSettings;

    [Header("테마별 증강 풀")]
    [SerializeField] private List<AugmentDefinition> attackPool = new List<AugmentDefinition>();
    [SerializeField] private List<AugmentDefinition> utilityPool = new List<AugmentDefinition>();
    [SerializeField] private List<AugmentDefinition> defensePool = new List<AugmentDefinition>();

    [Header("표시")]
    [SerializeField] private GameObject augmentLabelPrefab;
    [SerializeField] private Transform labelParent;
    [SerializeField] private float labelScalePerRectWidth = 0.08f;

    [Header("보스 처치 후 보상 및 클리어 방")]
    [Tooltip("보스 처치 후 등장하는 프랙탈에 표시되는 고정 보상 라벨.")]
    [SerializeField] private string postBossRewardLabel = "체력 회복\n+ 랜덤 증강";
    
    [Tooltip("마지막 스테이지 보스를 잡고 열리는 최종 클리어 방에 표시할 텍스트")]
    [SerializeField] private string finalClearRoomLabel = "해방";

    [Tooltip("보스 처치 후 랜덤 1개를 뽑을 별도 풀. 체력 전체 회복은 항상 함께 지급됩니다.")]
    [SerializeField] private List<AugmentDefinition> bossRewardPool = new List<AugmentDefinition>();

    [Header("보스 보상 플로팅 텍스트")]
    [Tooltip("플로팅 텍스트 기본 크기 (셀 크기 대비).")]
    [SerializeField] private float floatingBaseScale = 0.6f;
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

    private void Reset()
    {
        orchestrator = FindFirstObjectByType<RunOrchestrator>();
        runFlow = FindFirstObjectByType<RunFlowController>();
        player = FindFirstObjectByType<PlayerController>();
        playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
        playerCritSettings = FindFirstObjectByType<PlayerFragmentCritSettings>();
    }

    private void OnEnable()
    {
        if (orchestrator == null) orchestrator = FindFirstObjectByType<RunOrchestrator>();
        if (runFlow == null) runFlow = FindFirstObjectByType<RunFlowController>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
        if (playerCritSettings == null) playerCritSettings = FindFirstObjectByType<PlayerFragmentCritSettings>();

        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented += HandlePresented;
            orchestrator.OnFractalChoiceEntered += HandleEntered;
            orchestrator.OnPostBossFractalPresented += HandlePostBossPresented;
            orchestrator.OnPostBossFractalEntered += HandlePostBossEntered;

            orchestrator.OverrideChoiceCount = ThemeCount;
        }
    }

    private void OnDisable()
    {
        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented -= HandlePresented;
            orchestrator.OnFractalChoiceEntered -= HandleEntered;
            orchestrator.OnPostBossFractalPresented -= HandlePostBossPresented;
            orchestrator.OnPostBossFractalEntered -= HandlePostBossEntered;

            orchestrator.OverrideChoiceCount = 0;
        }
        DestroyChoiceLabels();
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

    private GameObject CreateLabelText(Rect rect, string labelText)
    {
        if (augmentLabelPrefab == null) return null;

        Transform parent = labelParent != null ? labelParent : transform;
        Vector3 pos = new Vector3(rect.center.x, rect.center.y, 0f);
        GameObject go = Instantiate(augmentLabelPrefab, pos, Quaternion.identity, parent);

        float scale = Mathf.Max(0.01f, rect.width * labelScalePerRectWidth);
        go.transform.localScale = Vector3.one * scale;

        TMP_Text text = go.GetComponentInChildren<TMP_Text>();
        if (text != null) text.text = labelText;

        return go;
    }

    private void HandlePostBossPresented(Rect rect)
    {
        DestroyLabel(ref labelPostBoss);
        postBossRewardRect = rect;

        if (!FractalChoiceEntryGate.IsValidRect(rect)) return;

        if (!HasNextStageAfterCurrent())
            labelPostBoss = CreateLabelText(rect, finalClearRoomLabel);
        else
            labelPostBoss = CreateLabelText(rect, postBossRewardLabel);
    }

    private void HandlePostBossEntered(Rect rect)
    {
        DestroyLabel(ref labelPostBoss);

        if (!HasNextStageAfterCurrent()) return;
        
        ApplyPostBossFixedReward();
    }

    private bool HasNextStageAfterCurrent()
    {
        if (runFlow == null) return false;
        return runFlow.CurrentStageIndex + 1 < runFlow.StageCount;
    }

    private void ApplyPostBossFixedReward()
    {
        if (playerHealth != null) playerHealth.Refill();

        AugmentDefinition picked = PickRandomValid(bossRewardPool);
        if (picked != null)
        {
            Apply(picked);
            SpawnBossRewardFloatingText(picked.DisplayLabel);
            Debug.Log($"[Augment] 보스 처치 후 보상: 풀회복 + {picked.DisplayLabel}");
        }
        else
        {
            Debug.Log("[Augment] 보스 처치 후 보상: 풀회복 (보스 보상 풀이 비어 있어 증강 없음)");
        }
    }

    private void SpawnBossRewardFloatingText(string message)
    {
        if (augmentLabelPrefab == null || player == null) return;

        FractalScaler playerScaler = player.GetComponent<FractalScaler>();
        float cellWidth = 1f;
        if (playerScaler != null && playerScaler.CurrentCell != null)
            cellWidth = playerScaler.CurrentCell.Bounds.width;

        Vector3 startPos = player.transform.position;
        Transform parent = labelParent != null ? labelParent : transform;
        GameObject go = Instantiate(augmentLabelPrefab, startPos, Quaternion.identity, parent);

        float startScale = Mathf.Max(0.01f, cellWidth * floatingBaseScale);
        go.transform.localScale = Vector3.one * startScale;

        TMP_Text text = go.GetComponentInChildren<TMP_Text>();
        if (text != null) text.text = message;

        StartCoroutine(HoldThenShrinkToPlayer(go, text, startScale));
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
