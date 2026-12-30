using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ProgressMapUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RunOrchestrator orchestrator;
    [SerializeField] private RunFlowController flowController; 
    [SerializeField] private GameObject uiPanel; 

    [Header("Stage Settings (직접 설정)")]
    [Tooltip("각 스테이지별 총 방 개수 (잡몹 방 + 보스 방). 예: 1스테이지가 4방이면 4 입력")]
    [SerializeField] private int[] floorsPerStage = new int[] { 4, 4, 4 };
    
    [Header("Spacing")]
    [SerializeField] private float nodeSpacing = 60f;
    [Tooltip("스테이지(보스)를 클리어한 뒤 다음 스테이지 시작 전 띄워줄 추가 간격")]
    [SerializeField] private float stageSpacingOffset = 40f; 

    [Header("Icons")]
    [SerializeField] private Sprite normalNodeSprite;
    [Tooltip("각 스테이지별 보스 아이콘을 순서대로 넣으세요! (요소가 3개면 스테이지 1, 2, 3의 보스)")]
    [SerializeField] private Sprite[] bossNodeSprites;

    [Header("UI Elements")]
    [SerializeField] private Transform nodesParent;
    [SerializeField] private GameObject nodePrefab;

    [Header("Colors")]
    [SerializeField] private Color clearColor = new Color(0.5f, 0f, 0f, 1f); // 어두운 빨강
    [SerializeField] private Color currentColor = Color.red; // 현재 방
    [SerializeField] private Color upcomingColor = Color.white; // 남은 방

    private List<GameObject> spawnedNodes = new List<GameObject>();

    private void Awake()
    {
        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented += ShowProgress;
            orchestrator.OnFractalChoiceEntered += HideProgress;
        }
    }

    private void Start()
    {
        if (uiPanel != null) uiPanel.SetActive(false);
    }

    private void ShowProgress(IReadOnlyList<Rect> choices)
    {
        if (uiPanel != null) uiPanel.SetActive(true);
        UpdateNodes();
    }

    private void HideProgress(Rect chosenRect)
    {
        if (uiPanel != null) uiPanel.SetActive(false);
    }

    private void UpdateNodes()
    {
        foreach (var node in spawnedNodes) if (node != null) Destroy(node);
        spawnedNodes.Clear();

        // 현재 진행 정보 가져오기[cite: 1]
        int currentStageIndex = flowController != null ? flowController.CurrentStageIndex : 0;
        int currentFloor = orchestrator.DungeonFloor;

        // 전체 노드 개수 계산
        int totalNodes = 0;
        for (int i = 0; i < floorsPerStage.Length; i++) totalNodes += floorsPerStage[i];
        
        // 정중앙 정렬을 위한 전체 너비 및 시작 X 좌표 계산
        float totalWidth = ((totalNodes - 1) * nodeSpacing) + ((floorsPerStage.Length - 1) * stageSpacingOffset);
        float currentX = -totalWidth / 2f;

        // 전체 스테이지를 순회
        for (int stageIdx = 0; stageIdx < floorsPerStage.Length; stageIdx++)
        {
            int floorsInThisStage = floorsPerStage[stageIdx];
            
            // 각 스테이지 내부의 방(Floor)들을 순회
            for (int floor = 1; floor <= floorsInThisStage; floor++)
            {
                GameObject nodeObj = Instantiate(nodePrefab, nodesParent);
                RectTransform rectTransform = nodeObj.GetComponent<RectTransform>();
                Image nodeImage = nodeObj.GetComponent<Image>();

                rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rectTransform.pivot = new Vector2(0.5f, 0.5f);

                rectTransform.anchoredPosition = new Vector2(currentX, 0);

                bool isBossFloor = (floor == floorsInThisStage);

                // 아이콘 및 크기 설정
                if (isBossFloor)
                {
                    int bossSpriteIdx = Mathf.Min(stageIdx, bossNodeSprites.Length > 0 ? bossNodeSprites.Length - 1 : 0);
                    if (bossNodeSprites != null && bossNodeSprites.Length > 0)
                    {
                        nodeImage.sprite = bossNodeSprites[bossSpriteIdx];
                    }
                    else
                    {
                        nodeImage.sprite = normalNodeSprite; 
                    }
                    
                    // 💡 핵심 추가: 원본 이미지의 가로세로 비율을 무조건 유지합니다!
                    nodeImage.preserveAspect = true; 
                    
                    // 보스 이미지가 가로로 기니까, 담는 상자의 가로(Width)를 좀 더 넉넉하게 120 정도로 늘려줍니다.
                    // (비율 유지를 켰기 때문에 찌그러지지 않고 원본 모양 그대로 예쁘게 커집니다)
                    rectTransform.sizeDelta = new Vector2(120, 80); 
                }
                else
                {
                    nodeImage.sprite = normalNodeSprite;
                    
                    // 일반 점도 혹시 모르니 비율 유지를 켜줍니다.
                    nodeImage.preserveAspect = true; 
                    rectTransform.sizeDelta = new Vector2(40, 40); 
                }

                // 글로벌 진행도(색상) 판별
                if (stageIdx < currentStageIndex) 
                {
                    nodeImage.color = clearColor; // 이전 스테이지는 모두 클리어 색상
                }
                else if (stageIdx == currentStageIndex)
                {
                    if (floor < currentFloor) nodeImage.color = clearColor;
                    else if (floor == currentFloor) nodeImage.color = currentColor;
                    else nodeImage.color = upcomingColor;
                }
                else 
                {
                    nodeImage.color = upcomingColor; // 다음 스테이지는 모두 예정 색상
                }

                spawnedNodes.Add(nodeObj);
                
                // 다음 노드를 위한 X 좌표 이동
                currentX += nodeSpacing;
                // 보스를 찍은 후, 마지막 스테이지가 아니라면 보스-다음스테이지 사이의 추가 간격(stageSpacingOffset) 부여
                if (isBossFloor && stageIdx < floorsPerStage.Length - 1)
                {
                    currentX += stageSpacingOffset;
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (orchestrator != null)
        {
            orchestrator.OnFractalChoicePresented -= ShowProgress;
            orchestrator.OnFractalChoiceEntered -= HideProgress;
        }
    }
}