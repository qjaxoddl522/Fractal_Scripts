using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using TMPro;

public class TitleScreenController : MonoBehaviour
{
    [System.Serializable]
    public struct ObjectPlacement
    {
        public enum Side { Start_Left, Exit_Right }
        [Tooltip("DN1_Base_Grid 레이어에서는 이 설정이 무시됩니다.")]
        public Side targetSide;

        public enum Layer
        {
            DN1_Base_Grid,    // 전체 3x3 기본 맵 (Depth 0)
            D0_Outer_Area,    // 좌/우측 타일을 분할한 외곽 구역 (Depth 1)
            D1_Inner_Button   // 버튼 구역을 분할한 내부 코어 구역 (Depth 2)
        }

        public Layer layer;
        [Range(0, 8)] public int index;
        public GameObject prefab;
        public Vector2 offset;
    }

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private PlayerController player;
    [SerializeField] private CameraController camController;
    [SerializeField] private Image fadeImage;

    [Header("Settings")]
    [SerializeField] private string mainSceneName = "MainGameScene";
    [SerializeField] private float transitionDuration = 2.0f;
    [SerializeField] private float finalExaggeratedZoom = 0.01f;

    [Header("Custom Placements")]
    [SerializeField] private List<ObjectPlacement> placements = new List<ObjectPlacement>();

    [Header("Start Unlock Condition")]
    [Tooltip("시작하기 버튼이 활성화되려면 처치해야 하는 더미(TitleDummyEnemy) 수")]
    [SerializeField] private int requiredKillsToUnlockStart = 1;
    [Tooltip("잠금 상태일 때 Start 셀의 라인 색상")]
    [SerializeField] private Color lockedStartLineColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    [Tooltip("잠금 상태일 때 Start 셀 전체를 덮는 오버레이 색상 (알파로 어둠 강도 조절)")]
    [SerializeField] private Color lockedStartOverlayColor = new Color(0f, 0f, 0f, 0.75f);
    [Tooltip("오버레이 스프라이트의 sortingOrder. Start 라인(110)보다 낮고 내부 셀들(≤10)보다 높게.")]
    [SerializeField] private int lockedOverlaySortingOrder = 50;
    [Tooltip("잠금 상태일 때 스폰할 힌트 텍스트 프리팹 (루트에 TMP_Text 포함). Start 셀 기준으로 배치됨. 비워두면 힌트 없음.")]
    [SerializeField] private GameObject lockedHintPrefab;
    [Tooltip("Start 셀 중심으로부터 힌트 텍스트의 상대 위치 (월드 단위)")]
    [SerializeField] private Vector2 lockedHintOffset = new Vector2(0f, 0f);
    [Tooltip("힌트 텍스트가 Start 셀 크기의 몇 배 크기로 표시될지 (1 = 셀 크기와 동일)")]
    [SerializeField] private float lockedHintScaleRelativeToCell = 1f;
    [Tooltip("잠금 해제 시 힌트 텍스트가 사라지는 데 걸리는 시간(초)")]
    [SerializeField] private float lockedHintFadeDuration = 0.5f;

    private Rect startTargetRect;
    private Rect exitTargetRect;
    private bool isTransitioning = false;

    private List<LineRenderer> startLines = new List<LineRenderer>();
    private List<LineRenderer> exitLines = new List<LineRenderer>();
    private SpriteRenderer startFace;
    private SpriteRenderer exitFace;
    private float originalLineWidth = 0.01f;

    private int killedDummyCount = 0;
    private int totalDummyCount = 0;
    private bool IsStartUnlocked => killedDummyCount >= requiredKillsToUnlockStart;

    private SpriteRenderer lockedStartOverlay;
    private TMP_Text lockedHintText;
    private GameObject lockedHintInstance;
    private bool lockedHintFaded = false;
    private Coroutine lockedHintFadeCoroutine;

    private void Start()
    {
        if (gridManager == null) return;

        if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
            fadeImage.gameObject.SetActive(true);
        }

        gridManager.GenerateInitialMap();

        if (gridManager.AllCells == null || gridManager.AllCells.Count == 0) return;

        // 1. DN1 계층(Depth 0)의 모든 셀을 수집하고, 인덱스 0~8에 맞게 정렬합니다.
        List<CellData> baseCells = new List<CellData>();
        foreach (var cell in gridManager.AllCells)
        {
            if (cell.Depth == 0) baseCells.Add(cell);
        }

        // Bottom -> Top, Left -> Right 순서로 정렬하여 0~8 인덱스를 직관적으로 맞춥니다.
        baseCells.Sort((a, b) => {
            if (Mathf.Abs(a.Bounds.center.y - b.Bounds.center.y) > 0.01f)
                return a.Bounds.center.y.CompareTo(b.Bounds.center.y);
            return a.Bounds.center.x.CompareTo(b.Bounds.center.x);
        });

        CellData leftD0 = null;
        CellData rightD0 = null;

        // 3x3 맵(총 9칸)인 경우, 3번(좌측 중앙)과 5번(우측 중앙)을 타겟으로 잡습니다.
        if (baseCells.Count == 9)
        {
            leftD0 = baseCells[3];
            rightD0 = baseCells[5];
        }
        else if (baseCells.Count > 0)
        {
            // 예외 처리: 3x3이 아닐 경우 가장 왼쪽, 가장 오른쪽 셀을 찾습니다.
            float minX = float.MaxValue; float maxX = float.MinValue;
            foreach (var c in baseCells)
            {
                if (c.Bounds.center.x < minX) { minX = c.Bounds.center.x; leftD0 = c; }
                if (c.Bounds.center.x > maxX) { maxX = c.Bounds.center.x; rightD0 = c; }
            }
        }

        if (leftD0 != null && rightD0 != null)
        {
            // 플레이어를 전체 맵 중앙에 배치
            player.transform.position = gridManager.MapBounds.center;

            // 2. D0 계층 생성 (좌/우측 날개 분할)
            var leftD1Cells = gridManager.SubdivideTargetCellData(leftD0);
            var rightD1Cells = gridManager.SubdivideTargetCellData(rightD0);

            CellData startButtonCell = leftD1Cells[4];
            CellData exitButtonCell = rightD1Cells[4];

            startTargetRect = startButtonCell.Bounds;
            exitTargetRect = exitButtonCell.Bounds;

            SetupVisualComponents(startButtonCell, startLines, out startFace);
            SetupVisualComponents(exitButtonCell, exitLines, out exitFace);

            CreateLockedStartOverlay(startTargetRect);
            SpawnLockedHintText(startTargetRect);

            // 3. D1 계층 생성 (버튼 코어 구역 분할)
            var leftD2Cells = gridManager.SubdivideTargetCellData(startButtonCell);
            var rightD2Cells = gridManager.SubdivideTargetCellData(exitButtonCell);

            // ========================================================
            // 💡 오브젝트 배치 처리
            // ========================================================
            foreach (var p in placements)
            {
                if (p.prefab == null) continue;

                CellData targetCell = null;

                // DN1 레이어일 경우 Start/Exit 설정(targetSide)을 완전히 무시하고 전체 맵을 기준으로 배치
                if (p.layer == ObjectPlacement.Layer.DN1_Base_Grid)
                {
                    if (p.index >= 0 && p.index < baseCells.Count)
                    {
                        targetCell = baseCells[p.index];
                    }
                }
                // D0 또는 D1 레이어일 경우 Start/Exit 설정에 따라 좌/우를 나눠서 배치
                else if (p.targetSide == ObjectPlacement.Side.Start_Left)
                {
                    if (p.layer == ObjectPlacement.Layer.D0_Outer_Area) targetCell = leftD1Cells[p.index];
                    else if (p.layer == ObjectPlacement.Layer.D1_Inner_Button) targetCell = leftD2Cells[p.index];
                }
                else // Exit_Right
                {
                    if (p.layer == ObjectPlacement.Layer.D0_Outer_Area) targetCell = rightD1Cells[p.index];
                    else if (p.layer == ObjectPlacement.Layer.D1_Inner_Button) targetCell = rightD2Cells[p.index];
                }

                // 타겟 셀이 결정되면 스폰
                if (targetCell != null)
                {
                    GameObject spawned = SpawnFractalObject(targetCell, p.prefab, p.offset);
                    if (spawned != null)
                    {
                        TitleDummyEnemy dummy = spawned.GetComponent<TitleDummyEnemy>();
                        if (dummy != null)
                        {
                            totalDummyCount++;
                            dummy.OnDefeated += HandleDummyDefeated;
                        }
                    }
                }
            }
        }
    }

    private void HandleDummyDefeated(TitleDummyEnemy dummy)
    {
        if (dummy != null) dummy.OnDefeated -= HandleDummyDefeated;
        killedDummyCount++;
    }

    private GameObject SpawnFractalObject(CellData cell, GameObject prefab, Vector2 offset)
    {
        if (cell == null || prefab == null) return null;

        Vector3 spawnPos = new Vector3(
            cell.Bounds.center.x + offset.x,
            cell.Bounds.center.y + offset.y,
            -1f
        );

        GameObject obj = Instantiate(prefab, spawnPos, Quaternion.identity, this.transform);

        FractalScaler entity = obj.GetComponent<FractalScaler>();
        if (entity != null)
        {
            // FractalScaler는 GridManager를 인자로 받아 초기화
            entity.Initialize(gridManager);
        }

        return obj;
    }

    private void SetupVisualComponents(CellData cell, List<LineRenderer> lineList, out SpriteRenderer face)
    {
        face = null;
        Transform visualObj = gridManager.transform.Find(cell.CellID);
        if (visualObj == null) return;

        CellVisual visual = visualObj.GetComponent<CellVisual>();
        if (visual != null) visual.enabled = false;

        LineRenderer[] renderers = visualObj.GetComponentsInChildren<LineRenderer>();
        lineList.AddRange(renderers);
        if (renderers.Length > 0) originalLineWidth = renderers[0].startWidth;

        face = visualObj.GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (isTransitioning) return;
        GridVisual gv = gridManager.GetComponent<GridVisual>();
        Color hColor = (gv != null) ? gv.ChoiceHighlightColor : Color.cyan;

        // Start 셀 라인 색: 잠금 상태면 어둡게, 해제 시 기본 하이라이트
        Color startLineColor = IsStartUnlocked ? hColor : lockedStartLineColor;
        UpdateCellVisuals(startLines, startFace, startLineColor, gv);
        UpdateCellVisuals(exitLines, exitFace, hColor, gv);

        // 잠금 해제 여부에 따라 오버레이 스프라이트 토글
        if (lockedStartOverlay != null)
        {
            bool show = !IsStartUnlocked;
            if (lockedStartOverlay.enabled != show) lockedStartOverlay.enabled = show;
            if (show) lockedStartOverlay.color = lockedStartOverlayColor;
        }

        // 잠금 해제 순간에 힌트 텍스트 페이드 아웃
        if (IsStartUnlocked && !lockedHintFaded && lockedHintText != null && lockedHintFadeCoroutine == null)
        {
            lockedHintFadeCoroutine = StartCoroutine(FadeOutLockedHintRoutine());
        }
    }

    private void SpawnLockedHintText(Rect startRect)
    {
        if (lockedHintPrefab == null) return;

        Vector3 spawnPos = new Vector3(
            startRect.center.x + lockedHintOffset.x,
            startRect.center.y + lockedHintOffset.y,
            -1f
        );

        GameObject obj = Instantiate(lockedHintPrefab, spawnPos, Quaternion.identity, this.transform);
        lockedHintInstance = obj;

        // Start 셀 크기에 비례해 힌트 크기를 자동 조정 (프리팹 원본 스케일 * 셀 크기 * 비율)
        float baseCellSize = Mathf.Max(startRect.width, startRect.height);
        if (baseCellSize > 0f && lockedHintScaleRelativeToCell > 0f)
        {
            obj.transform.localScale = lockedHintPrefab.transform.localScale
                * baseCellSize * lockedHintScaleRelativeToCell;
        }

        lockedHintText = obj.GetComponentInChildren<TMP_Text>();
        if (lockedHintText != null)
        {
            Color c = lockedHintText.color;
            c.a = 1f;
            lockedHintText.color = c;
        }
    }

    private IEnumerator FadeOutLockedHintRoutine()
    {
        if (lockedHintText == null) yield break;

        float elapsed = 0f;
        Color startColor = lockedHintText.color;
        float startA = startColor.a;
        float duration = Mathf.Max(0.0001f, lockedHintFadeDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Color c = startColor;
            c.a = Mathf.Lerp(startA, 0f, t);
            lockedHintText.color = c;
            yield return null;
        }

        if (lockedHintInstance != null) lockedHintInstance.SetActive(false);
        lockedHintFaded = true;
        lockedHintFadeCoroutine = null;
    }

    private void UpdateCellVisuals(List<LineRenderer> lines, SpriteRenderer face, Color hColor, GridVisual gv)
    {
        if (lines.Count == 0) return;
        float currentWidth = Camera.main.orthographicSize * originalLineWidth * 1.8f;

        foreach (var line in lines)
        {
            if (line == null) continue;
            line.startColor = hColor; line.endColor = hColor;
            line.startWidth = currentWidth; line.endWidth = currentWidth;
            line.sortingOrder = 110;
        }

        if (face != null && gv != null)
        {
            face.color = new Color(0f, 0f, 0f, gv.BaseFaceAlpha);
        }
    }

    private void CreateLockedStartOverlay(Rect rect)
    {
        if (lockedStartOverlay != null) return;

        GameObject overlay = new GameObject("LockedStartOverlay");
        overlay.transform.SetParent(this.transform, false);
        overlay.transform.position = new Vector3(rect.center.x, rect.center.y, -0.5f);
        overlay.transform.localScale = new Vector3(rect.width, rect.height, 1f);

        SpriteRenderer sr = overlay.AddComponent<SpriteRenderer>();
        Texture2D tex = Texture2D.whiteTexture;
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        sr.color = lockedStartOverlayColor;
        sr.sortingOrder = lockedOverlaySortingOrder;

        lockedStartOverlay = sr;
    }

    private void LateUpdate()
    {
        if (isTransitioning) return;
        Vector3 pos = player.transform.position;
        if (player.IsDashing)
        {
            if (IsStartUnlocked && Expand(startTargetRect, 0.3f).Contains(pos)) StartCoroutine(TransitionRoutine(true));
            else if (Expand(exitTargetRect, 0.3f).Contains(pos)) StartCoroutine(TransitionRoutine(false));
        }
        else
        {
            player.transform.position = FractalChoiceEntryGate.PushOutsideBlockingRects(pos, startTargetRect, exitTargetRect, 0.1f);
        }
    }

    private Rect Expand(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + m * 2, r.height + m * 2);

    private IEnumerator TransitionRoutine(bool isStart)
    {
        isTransitioning = true;
        player.GetComponent<PlayerInput>().enabled = false;

        player.TriggerChoiceEntryShatter(isStart ? Color.cyan : new Color(1f, 0.3f, 0.3f));

        if (camController != null) camController.enabled = false;

        Camera mainCam = Camera.main;
        float startZoom = mainCam.orthographicSize;
        Vector3 startCamPos = mainCam.transform.position;

        float elapsed = 0;
        while (elapsed <= transitionDuration)
        {
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float zoomT = t * t * t;

            mainCam.orthographicSize = Mathf.Lerp(startZoom, finalExaggeratedZoom, zoomT);
            Vector3 targetPos = new Vector3(player.transform.position.x, player.transform.position.y, -10f);
            mainCam.transform.position = Vector3.Lerp(startCamPos, targetPos, t);

            if (fadeImage != null)
            {
                Color c = fadeImage.color;
                c.a = t * t;
                fadeImage.color = c;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (fadeImage != null) { Color c = fadeImage.color; c.a = 1f; fadeImage.color = c; }
        yield return new WaitForSecondsRealtime(0.5f);

        if (isStart)
        {
            SceneManager.LoadScene(mainSceneName);
        }
        else
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}