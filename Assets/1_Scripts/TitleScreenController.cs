using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class TitleScreenController : MonoBehaviour
{
    [System.Serializable]
    public struct ObjectPlacement
    {
        public enum Side { Start_Left, Exit_Right, Bottom_Center }
        [Tooltip("DN1_Base_Grid 레이어에서는 이 설정이 무시됩니다.")]
        public Side targetSide;

        public enum Layer
        {
            DN1_Base_Grid,    // 전체 3x3 기본 맵 (Depth 0)
            D0_Outer_Area,    // 좌/우측 타일을 분할한 외곽 구역 (Depth 1)
            D1_Inner_Button,  // 버튼 구역을 분할한 내부 코어 구역 (Depth 2)
            D0_Bottom_Area    // 하단 중앙 타일을 분할한 구역 (Depth 1)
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

    [Tooltip("맵 중앙(gridManager.MapBounds.center) 기준 플레이어 XY 위치 보정")]
    [SerializeField] private Vector2 playerStartOffset = Vector2.zero;

    [Header("Settings")]
    [SerializeField] private string mainSceneName = "MainGameScene";
    [SerializeField] private float transitionDuration = 2.0f;
    [SerializeField] private float finalExaggeratedZoom = 0.01f;

    [Header("Title Dummy")]
    [Tooltip("TitleDummyEnemy(PF_Enemy_Dummy 등) 처치 후 다시 뜨기까지 대기(초)")]
    [SerializeField] private float titleDummyRespawnDelay = 2f;

    [Header("Custom Placements")]
    [SerializeField] private List<ObjectPlacement> placements = new List<ObjectPlacement>();

    private Rect startTargetRect;
    private Rect exitTargetRect;
    private bool isTransitioning = false;

    private List<LineRenderer> startLines = new List<LineRenderer>();
    private List<LineRenderer> exitLines = new List<LineRenderer>();
    private SpriteRenderer startFace;
    private SpriteRenderer exitFace;
    private float originalLineWidth = 0.01f;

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
            // 플레이어를 전체 맵 중앙(+ 인스펙터 오프셋)에 배치
            Vector2 mapCenter = gridManager.MapBounds.center;
            float playerZ = player.transform.position.z;
            player.transform.position = new Vector3(mapCenter.x + playerStartOffset.x, mapCenter.y + playerStartOffset.y, playerZ);

            // 2. D0 계층 생성 (좌/우측 날개 분할)
            var leftD1Cells = gridManager.SubdivideTargetCellData(leftD0);
            var rightD1Cells = gridManager.SubdivideTargetCellData(rightD0);

            CellData startButtonCell = leftD1Cells[4];
            CellData exitButtonCell = rightD1Cells[4];

            startTargetRect = startButtonCell.Bounds;
            exitTargetRect = exitButtonCell.Bounds;

            SetupVisualComponents(startButtonCell, startLines, out startFace);
            SetupVisualComponents(exitButtonCell, exitLines, out exitFace);

            // 3. D1 계층 생성 (버튼 코어 구역 분할)
            var leftD2Cells = gridManager.SubdivideTargetCellData(startButtonCell);
            var rightD2Cells = gridManager.SubdivideTargetCellData(exitButtonCell);

            // 4. 하단 중앙(index 1) 분할
            CellData bottomD0 = baseCells.Count == 9 ? baseCells[1] : null;
            List<CellData> bottomD1Cells = null;
            if (bottomD0 != null)
            {
                bottomD1Cells = gridManager.SubdivideTargetCellData(bottomD0);
            }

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
                else if (p.layer == ObjectPlacement.Layer.D0_Bottom_Area)
                {
                    if (bottomD1Cells != null && p.index >= 0 && p.index < bottomD1Cells.Count)
                        targetCell = bottomD1Cells[p.index];
                }
                // D0 또는 D1 레이어일 경우 Start/Exit 설정에 따라 좌/우를 나눠서 배치
                else if (p.targetSide == ObjectPlacement.Side.Start_Left)
                {
                    if (p.layer == ObjectPlacement.Layer.D0_Outer_Area) targetCell = leftD1Cells[p.index];
                    else if (p.layer == ObjectPlacement.Layer.D1_Inner_Button) targetCell = leftD2Cells[p.index];
                }
                else if (p.targetSide == ObjectPlacement.Side.Exit_Right)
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
                            RegisterTitleDummyRespawn(dummy, targetCell, p.prefab, p.offset);
                    }
                }
            }
        }
    }

    private void RegisterTitleDummyRespawn(TitleDummyEnemy dummy, CellData cell, GameObject prefab, Vector2 offset)
    {
        if (dummy == null || cell == null) return;
        void Handler(TitleDummyEnemy _)
        {
            dummy.OnDefeated -= Handler;
            StartCoroutine(TitleDummyRespawnRoutine(cell, prefab, offset));
        }
        dummy.OnDefeated += Handler;
    }

    private IEnumerator TitleDummyRespawnRoutine(CellData cell, GameObject prefab, Vector2 offset)
    {
        float delay = Mathf.Max(0f, titleDummyRespawnDelay);
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        if (!isActiveAndEnabled || gridManager == null) yield break;

        GameObject go = SpawnFractalObject(cell, prefab, offset);
        if (go == null) yield break;

        TitleDummyEnemy next = go.GetComponent<TitleDummyEnemy>();
        if (next != null)
            RegisterTitleDummyRespawn(next, cell, prefab, offset);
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

        UpdateCellVisuals(startLines, startFace, hColor, gv);
        UpdateCellVisuals(exitLines, exitFace, hColor, gv);
    }

    private void UpdateCellVisuals(List<LineRenderer> lines, SpriteRenderer face, Color hColor, GridVisual gv)
    {
        if (lines.Count == 0) return;
        float parentMult = gv != null ? gv.ParentBoundaryMultiplier : 2.5f;
        float currentWidth = Camera.main.orthographicSize * originalLineWidth * parentMult * 1.6f;

        foreach (var line in lines)
        {
            if (line == null) continue;
            line.startColor = hColor; line.endColor = hColor;
            line.startWidth = currentWidth; line.endWidth = currentWidth;
            line.sortingOrder = 120;
            line.transform.localPosition = new Vector3(0, 0, -0.25f);
        }

        if (face != null && gv != null)
        {
            face.color = new Color(0f, 0f, 0f, gv.BaseFaceAlpha);
        }
    }

    [Header("Entry Glide")]
    [Tooltip("대시로 Start/Exit에 진입한 뒤 셀 중앙까지 자동 이동하는 시간(초)")]
    [SerializeField] private float entryGlideDuration = 0.4f;

    private void LateUpdate()
    {
        if (isTransitioning) return;
        Vector3 pos = player.transform.position;

        if (player.IsDashing)
        {
            if (Expand(startTargetRect, 0.3f).Contains(pos))
                StartCoroutine(GlideAndTransition(startTargetRect.center, true));
            else if (Expand(exitTargetRect, 0.3f).Contains(pos))
                StartCoroutine(GlideAndTransition(exitTargetRect.center, false));
        }
        else
        {
            player.transform.position = FractalChoiceEntryGate.PushOutsideBlockingRects(pos, startTargetRect, exitTargetRect, 0.1f);
        }
    }

    private IEnumerator GlideAndTransition(Vector2 targetCenter, bool isStart)
    {
        isTransitioning = true;

        if (SoundManager.soundManager != null)
            SoundManager.soundManager.PlaySFX(SoundManager.SFX.TitleSelect);

        player.TriggerChoiceEntryShatter(isStart ? Color.cyan : new Color(1f, 0.3f, 0.3f));
        player.CancelActiveMotion();
        player.SetScriptedMotion(true);

        Vector3 start = player.transform.position;
        Vector3 end = new Vector3(targetCenter.x, targetCenter.y, start.z);
        float duration = Mathf.Max(0.01f, entryGlideDuration);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            float e = 1f - Mathf.Pow(1f - u, 3f);
            player.transform.position = Vector3.Lerp(start, end, e);
            yield return null;
        }
        player.transform.position = end;

        player.SetScriptedMotion(false);
        yield return StartCoroutine(TransitionRoutine(isStart));
    }

    private Rect Expand(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + m * 2, r.height + m * 2);

    private IEnumerator TransitionRoutine(bool isStart)
    {
        isTransitioning = true;
        player.GetComponent<PlayerInput>().enabled = false;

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