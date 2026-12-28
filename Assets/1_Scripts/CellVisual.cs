using UnityEngine;
using System.Collections;

public class CellVisual : MonoBehaviour
{
    public CellData Data { get; private set; }
    private LineRenderer[] lines;
    private SpriteRenderer faceRenderer;
    private Camera cachedCamera;
    private float baseLineWidth;
    private bool isSubdivided = false;
    private GridVisual visualSettings;
    private RunOrchestrator runOrchestrator;
    private Color[] currentLineColors = new Color[4];
    private float[] currentLineWidths = new float[4];
    private Coroutine wobbleCoroutine;
    private Color currentFaceColor = new Color(0f, 0f, 0f, 0.05f);

    // 맵 경계선 판별을 위해 GridManager를 참조합니다.
    private GridManager gridManager;

    // 이 셀이 생성된 직후 첫 LateUpdate에서는 Color.Lerp 보간을 건너뛰고 즉시 목표 값으로 스냅합니다.
    // 그래야 새 스테이지가 만들어진 직후 첫 프레임부터 모든 선이 최종 색/굵기로 바로 보여,
    // "어두운 기본색에서 목표 색으로 서서히 켜지는" 부자연스러운 전환 연출이 사라집니다.
    private bool needsInitialColorSnap = true;

    public void Initialize(CellData cellData, GridVisual settings, GridManager manager)
    {
        Data = cellData;
        visualSettings = settings;
        gridManager = manager;
        
        runOrchestrator = FindFirstObjectByType<RunOrchestrator>();

        lines = GetComponentsInChildren<LineRenderer>();
        if (lines.Length > 0) baseLineWidth = lines[0].startWidth;

        faceRenderer = gameObject.AddComponent<SpriteRenderer>();
        Texture2D tex = Texture2D.whiteTexture;
        faceRenderer.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        faceRenderer.sortingOrder = 0;

        foreach (var line in lines) line.sortingOrder = 10 - Data.Depth;
        
        Color startColor = visualSettings != null ? visualSettings.OutlineBaseColor : Color.black;
        for (int i = 0; i < 4; i++) 
        {
            currentLineColors[i] = startColor;
            // ▼ [추가] 생성될 때 기본 굵기로 초기화
            currentLineWidths[i] = baseLineWidth; 
        }
    }

    public void BreakWall(WallDirection dir) { }
    public void RestoreWalls() { }

    public void SetSubdividedState(bool isSplit)
    {
        isSubdivided = isSplit;
        if (faceRenderer != null) faceRenderer.enabled = !isSubdivided;
    }

    private void LateUpdate()
    {
        if (lines == null || lines.Length == 0) return; 
        if (cachedCamera == null) { cachedCamera = Camera.main; if (cachedCamera == null) return; }
        
        Color baseColor = visualSettings != null ? visualSettings.OutlineBaseColor : Color.black;
        Color exitHighlightColor = visualSettings != null ? visualSettings.ExitHighlightColor : new Color(1f, 0.5f, 0f);
        Color enterHighlightColor = visualSettings != null ? visualSettings.EnterHighlightColor : new Color(1f, 0.5f, 0f);
        Color bossEdgeColor = visualSettings != null ? visualSettings.BossBoundaryColor : Color.red;

        // 💡 모든 선(4면)을 순회하며 상태를 결정합니다.
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] == null || i >= Data.Walls.Length) continue;

            if (isSubdivided)
            {
                lines[i].gameObject.SetActive(false);
                continue; 
            }
            lines[i].gameObject.SetActive(true);

            bool isBroken = Data.Walls[i].IsShattered || Data.Walls[i].RecoveryTimer > 0f;
            float depthMultiplier = visualSettings != null ? visualSettings.InnerCellMultiplier : 1f;
            WallDirection dir = (WallDirection)i;

            if (visualSettings != null)
            {
                // MapBounds 둘레에 놓인 '실제 통과 불가' 벽만 굵은 맵 경계 굵기로 처리해
                // 빨간 테두리와 굵기가 항상 일치하도록 합니다.
                if (Data.Depth == -1) depthMultiplier = visualSettings.MapBoundaryMultiplier;
                else if (IsOnMapBoundaryLine(dir)) depthMultiplier = visualSettings.MapBoundaryMultiplier;
                else if (Data.Depth == 0 || IsParentBoundary(dir)) depthMultiplier = visualSettings.ParentBoundaryMultiplier;
            }

            float targetWidth = cachedCamera.orthographicSize * baseLineWidth * depthMultiplier;

            // ==========================================
            // 💡 변수 선언부: 여기서 우선순위 판별용 변수들을 모두 선언해야 합니다.
            // ==========================================
            BreakableEdgeKind breakKind = gridManager != null
                ? gridManager.GetBreakableEdgeKind(Data, dir)
                : BreakableEdgeKind.None;

            // 보스전뿐 아니라 잡몹 전투에서도 현재 아레나 Rect 바깥으로 나갈 수 없도록 클램프되므로,
            // 그 테두리는 "절대 지나갈 수 없는 벽"을 뜻하는 bossBoundaryColor(빨강)로 통일합니다.
            // 이 판정이 breakKind(주황/Exit)보다 우선순위가 높으므로, 잡몹 전투 중에는 같은 테두리가
            // 주황으로 보이는 일이 없어 기존 바깥 공격 표시 색과 섞이지 않습니다.
            bool isArenaLockEdge = runOrchestrator != null && runOrchestrator.IsCombatArenaLocked &&
                                   gridManager != null && gridManager.IsOnRectBoundary(Data.Bounds, runOrchestrator.CurrentArenaWorldRect, dir);

            // [에러가 났던 부분] 선택 방인지 판별하고 색상을 가져오는 변수 선언
            bool isChoiceEdge = runOrchestrator != null && runOrchestrator.IsChoiceBoundary(Data.Bounds, dir);
            bool isPostBossChoiceEdge = isChoiceEdge && runOrchestrator != null && runOrchestrator.IsWaitingPostBossFractalDash;
            Color choiceColor = isPostBossChoiceEdge
                ? (visualSettings != null ? visualSettings.PostBossRewardHighlightColor : Color.yellow)
                : (visualSettings != null ? visualSettings.ChoiceHighlightColor : Color.cyan);

            // 보스 처치 후 보상 프랙탈에 대시로 막 진입한 직후(= 글라이드 구간)의 테두리.
            // 이 구간에서는 이전 상태(노랑)에서 빨강으로 Color.Lerp가 자연스럽게 번지도록 targetColor만 빨강으로 설정합니다.
            bool isPostBossTransitionEdge = runOrchestrator != null
                                            && runOrchestrator.IsPostBossTransitionBoundary(Data.Bounds, dir);

            // "돌진으로도 지나갈 수 없는" 맵 최외곽 벽(= MapBounds 둘레): 보스전 아레나 테두리와 동일한 빨강으로 통일.
            // playable 가장자리 셀의 바깥 벽과 deco 셀의 안쪽 벽(같은 물리 위치에서 겹침)을 모두 한 번에 잡아
            // 두 선이 같은 색이 되게 함으로써, 네이비 + 빨강이 블렌딩되어 분홍색으로 보이던 문제를 제거합니다.
            bool isImpassableOuter = IsOnMapBoundaryLine(dir);

            Color targetColor = baseColor;

            // ==========================================
            // 💡 상태 우선순위 판별 로직
            // ==========================================
            if (isBroken)
            {
                // 1순위: 파괴됨
                targetColor.a = visualSettings != null ? visualSettings.BrokenLineAlpha : 0.2f;
                lines[i].sortingOrder = 5 - Data.Depth; 
                lines[i].transform.localPosition = Vector3.zero;
            }
            else if (isArenaLockEdge)
            {
                // 2순위: 전투 중 아레나 경계(잡몹/보스 공통). 플레이어가 넘을 수 없는 경계이므로 빨강.
                targetColor = bossEdgeColor;
                lines[i].sortingOrder = 110; 
                lines[i].transform.localPosition = new Vector3(0, 0, -0.2f); 
                targetWidth *= 1.4f; 
            }
            else if (isPostBossTransitionEdge)
            {
                // 3순위: 보스 보상 프랙탈을 대시로 뚫은 직후, 중앙으로 글라이드하는 동안 노랑→빨강으로 서서히 전환.
                // 여기서는 targetColor만 bossEdgeColor로 두고, 아래 Color.Lerp가 이전 프레임의 노랑에서 자연스럽게 보간합니다.
                targetColor = bossEdgeColor;
                lines[i].sortingOrder = 106;
                lines[i].transform.localPosition = new Vector3(0, 0, -0.16f);
                targetWidth *= 1.4f;
            }
            else if (isChoiceEdge) 
            {
                // 4순위: 다음 맵 선택지 (방금 선언한 isChoiceEdge와 choiceColor 사용)
                targetColor = choiceColor;
                lines[i].sortingOrder = 105; 
                lines[i].transform.localPosition = new Vector3(0, 0, -0.15f);
                targetWidth *= 1.4f; 
            }
            else if (breakKind != BreakableEdgeKind.None)
            {
                // 5순위: 일반 파괴 가능 벽 (Exit / Enter를 색으로 구분)
                targetColor = breakKind == BreakableEdgeKind.Enter
                    ? enterHighlightColor
                    : exitHighlightColor;
                lines[i].sortingOrder = 100; 
                lines[i].transform.localPosition = new Vector3(0, 0, -0.1f); 
                targetWidth *= 1.4f; 
            }
            else if (isImpassableOuter)
            {
                // 6순위: 돌진으로도 지나갈 수 없는 맵 최외곽 — 보스 아레나 테두리와 동일한 빨강.
                // 굵기는 이미 MapBoundaryMultiplier로 설정되어 있으므로 별도 가산은 하지 않습니다.
                targetColor = bossEdgeColor;
                lines[i].sortingOrder = 10 - Data.Depth;
                lines[i].transform.localPosition = Vector3.zero;
            }
            else
            {
                // 7순위: 기본 선
                lines[i].sortingOrder = 10 - Data.Depth;
                lines[i].transform.localPosition = Vector3.zero; 
            }

            // ==========================================
            // 💡 색상 및 굵기 적용 (즉시 반영 or 스무스 전환)
            // ==========================================
            float lerpSpeed = visualSettings != null ? visualSettings.ColorLerpSpeed : 12f;
            float dt = Time.unscaledDeltaTime;

            // 파괴 연출과 "항상 빨강"인 맵 최외곽은 즉시 반영. (스테이지 전환 직후 첫 프레임부터 빨강으로 보이게 하기 위함)
            // 포스트보스 글라이드 구간의 테두리는 Lerp로 흘러 노랑→빨강 보간 효과를 의도적으로 유지합니다.
            // 또한 이 셀이 생성 직후 처음 그려지는 프레임이면, 모든 선을 보간 없이 바로 목표 색/굵기로 스냅해
            // 스테이지 전환 직후 "선이 어두운 기본색에서 서서히 켜지는" 연출이 보이지 않도록 합니다.
            bool snapColor = isBroken || isImpassableOuter || needsInitialColorSnap;
            if (snapColor)
            {
                currentLineColors[i] = targetColor;
                currentLineWidths[i] = targetWidth;
            }
            else
            {
                currentLineColors[i] = Color.Lerp(currentLineColors[i], targetColor, dt * lerpSpeed);
                currentLineWidths[i] = Mathf.Lerp(currentLineWidths[i], targetWidth, dt * lerpSpeed);
            }

            lines[i].startColor = currentLineColors[i];
            lines[i].endColor = currentLineColors[i];
            
            lines[i].startWidth = currentLineWidths[i];
            lines[i].endWidth = currentLineWidths[i];
        }

        // ==========================================
        // 💡 방 내부 명도/밝기 조절 (Face Color & Alpha)
        // ==========================================
        if (faceRenderer != null && faceRenderer.enabled) 
        {
            // 기본 목표 색상 (플레이어와 같은 층일 때의 색상)
            Color targetFaceColor = new Color(0f, 0f, 0f, 0.05f); 
            
            if (visualSettings != null && gridManager != null)
            {
                int relativeDepth = Data.Depth - gridManager.PlayerCurrentDepth;
                
                if (relativeDepth > 0)
                {
                    // 1. 플레이어보다 깊은 방 (어두워짐 -> 검은색 오버레이)
                    float alpha = visualSettings.BaseFaceAlpha + (relativeDepth * visualSettings.DepthDarkenStep);
                    targetFaceColor = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
                }
                else if (relativeDepth < 0)
                {
                    // 2. 플레이어보다 얕은 방 (상위 차원, 밝아짐 -> 흰색 오버레이)
                    float alpha = Mathf.Abs(relativeDepth) * visualSettings.DepthBrightenStep;
                    targetFaceColor = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                }
                else
                {
                    // 3. 플레이어와 같은 깊이 (기본 어두움 유지)
                    targetFaceColor = new Color(0f, 0f, 0f, Mathf.Clamp01(visualSettings.BaseFaceAlpha));
                }
            }
            
            float lerpSpeed = visualSettings != null ? visualSettings.ColorLerpSpeed : 12f;

            // 색상(검정<->흰색)과 투명도를 동시에 스무스하게 보간합니다.
            // 단, 생성 직후 첫 프레임에는 Lerp를 건너뛰고 목표 색으로 즉시 스냅합니다.
            if (needsInitialColorSnap)
                currentFaceColor = targetFaceColor;
            else
                currentFaceColor = Color.Lerp(currentFaceColor, targetFaceColor, Time.unscaledDeltaTime * lerpSpeed);

            faceRenderer.color = currentFaceColor;
        }

        // 이번 프레임이 생성 직후의 첫 번째 LateUpdate였다면, 다음 프레임부터는 평소처럼 부드럽게 보간합니다.
        needsInitialColorSnap = false;
    }

    private bool IsMapBoundary(WallDirection dir)
    {
        if (gridManager == null) return false;
        Rect bounds = gridManager.MapBounds;
        const float eps = 0.01f;
        if (dir == WallDirection.Top) return Mathf.Abs(Data.Bounds.yMax - bounds.yMax) < eps;
        if (dir == WallDirection.Bottom) return Mathf.Abs(Data.Bounds.yMin - bounds.yMin) < eps;
        if (dir == WallDirection.Left) return Mathf.Abs(Data.Bounds.xMin - bounds.xMin) < eps;
        if (dir == WallDirection.Right) return Mathf.Abs(Data.Bounds.xMax - bounds.xMax) < eps;
        return false;
    }

    /// <summary>
    /// "돌진으로도 지나갈 수 없는" 맵 최외곽(= <see cref="GridManager.MapBounds"/> 둘레)에 실제로 놓인 벽인지 판정합니다.
    /// <para>
    /// <b>playable 셀</b>: 맵 경계에 접한 셀의 바깥 방향 벽이 참이 됩니다. (원래의 <see cref="IsMapBoundary"/>와 동일)
    /// </para>
    /// <para>
    /// <b>장식용 외곽 그리드 셀</b>: MapBounds 바로 옆(상/하/좌/우의 4칸)에 있는 deco 셀의 MapBounds 쪽 벽도 참이 됩니다.
    /// 이로써 playable 바깥벽과 deco 안쪽벽이 같은 물리 위치에 겹쳤을 때 두 선이 동일한 빨강이 되어,
    /// 네이비(기본)와 빨강이 블렌딩되면서 분홍색으로 합성되던 문제를 방지합니다.
    /// </para>
    /// <para>
    /// 코너 deco 셀의 안쪽 벽은 MapBounds 둘레의 '연장선 상'에는 있지만 MapBounds 둘레 자체는 아니므로 false입니다.
    /// </para>
    /// </summary>
    private bool IsOnMapBoundaryLine(WallDirection dir)
    {
        if (gridManager == null) return false;
        Rect mb = gridManager.MapBounds;
        const float eps = 0.01f;

        if (dir == WallDirection.Top || dir == WallDirection.Bottom)
        {
            float wallY = (dir == WallDirection.Top) ? Data.Bounds.yMax : Data.Bounds.yMin;
            bool onMapBoundaryLine = Mathf.Abs(wallY - mb.yMin) < eps || Mathf.Abs(wallY - mb.yMax) < eps;
            if (!onMapBoundaryLine) return false;
            // 벽의 가로 범위가 MapBounds 가로 범위 안에 완전히 포함되어 있어야 '둘레의 일부'입니다.
            return Data.Bounds.xMin >= mb.xMin - eps && Data.Bounds.xMax <= mb.xMax + eps;
        }
        else // Left / Right
        {
            float wallX = (dir == WallDirection.Left) ? Data.Bounds.xMin : Data.Bounds.xMax;
            bool onMapBoundaryLine = Mathf.Abs(wallX - mb.xMin) < eps || Mathf.Abs(wallX - mb.xMax) < eps;
            if (!onMapBoundaryLine) return false;
            return Data.Bounds.yMin >= mb.yMin - eps && Data.Bounds.yMax <= mb.yMax + eps;
        }
    }

    private bool IsParentBoundary(WallDirection dir)
    {
        const float eps = 0.01f;
        if (dir == WallDirection.Top) return Mathf.Abs(Data.Bounds.yMax - Data.ParentBounds.yMax) < eps;
        if (dir == WallDirection.Bottom) return Mathf.Abs(Data.Bounds.yMin - Data.ParentBounds.yMin) < eps;
        if (dir == WallDirection.Left) return Mathf.Abs(Data.Bounds.xMin - Data.ParentBounds.xMin) < eps;
        if (dir == WallDirection.Right) return Mathf.Abs(Data.Bounds.xMax - Data.ParentBounds.xMax) < eps;
        return false;
    }
    
    public void TriggerWobble(Vector2 impactDirection)
    {
        if (wobbleCoroutine != null) StopCoroutine(wobbleCoroutine);
        wobbleCoroutine = StartCoroutine(WobbleRoutine(impactDirection));
    }
    
    private IEnumerator WobbleRoutine(Vector2 dir)
    {
        // 방의 원래 정중앙 위치
        Vector3 originalPos = new Vector3(Data.Bounds.center.x, Data.Bounds.center.y, 0f);
        
        // 타격 방향으로 살짝 밀려날 목표 위치 (셀 크기에 비례하여 밀림 정도 설정)
        float pushStrength = Data.Bounds.width * 0.15f; 
        Vector3 targetPos = originalPos + (Vector3)(dir.normalized * pushStrength);

        // 1. 0.05초 만에 타격 방향으로 팍! 밀려남 (히트스탑 타격감)
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 20f;
            transform.position = Vector3.Lerp(originalPos, targetPos, t);
            yield return null;
        }

        // 2. 0.2초에 걸쳐 원래 위치로 띠잉~ 하고 복구됨
        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 5f;
            transform.position = Vector3.Lerp(targetPos, originalPos, t);
            yield return null;
        }

        transform.position = originalPos;
    }
}