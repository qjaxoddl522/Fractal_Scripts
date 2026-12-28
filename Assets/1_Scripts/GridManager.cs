using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대시 공격으로 파괴 가능한 벽의 종류.
/// 하이라이트 색상·공격 트리거·후처리 로직이 모두 이 enum으로 분기한다.
/// </summary>
public enum BreakableEdgeKind
{
    None,
    Exit,   // 활성 방(부모) 외곽 → 상위(얕은) 차원으로 나가는 벽
    Enter,  // 활성 방 내부 1단계 안쪽 프랙탈의 바깥면 → 하위(깊은) 차원으로 들어가는 벽
}

public class GridManager : MonoBehaviour
{
    /// <summary>벽이 부서진 직후 발생. 첫 인자는 부순 셀, 둘째는 부서진 방향.</summary>
    public event Action<CellData, WallDirection> OnWallBroken;

    [Header("Grid Settings")]
    [Tooltip("가장 깊은 방(Depth 1)의 기본 크기")]
    [SerializeField] private float baseCellSize = 1f;
    
    public int maxDepth = 1;

    [Tooltip("맵의 가로 세로 방 개수 (7x4)")]
    [SerializeField] private Vector2Int rootGridCount = new Vector2Int(7, 4);

    [Header("Visual")]
    [Tooltip("비우면 같은 오브젝트에서 찾고, 없으면 자동으로 붙입니다.")]
    [SerializeField] private GridVisual gridVisual;

    [Header("Decorative Outer Grid")]
    [Tooltip("플레이 가능한 맵(현재 7×4 depth-0 전체)을 '한 칸'으로 보는 '1 depth 큰' 장식용 외곽 그리드를 " +
             "단 한 겹(주변 8칸)만 그립니다. 플레이어는 MapBounds 클램프로 진입 불가한 순수 시각용입니다. " +
             "스테이지 리셋 후 카메라 줌아웃 때 맵 바깥이 비어 보이지 않도록 하는 연출용이며, " +
             "의도적으로 '1 depth 큰 형태'까지만 보여주고 그 이상의 상위 스케일은 그리지 않습니다.")]
    [SerializeField] private bool showDecorativeOuterRing = true;

    [Header("Boss Room Settings (맵 생성 미사용, 프리팹 보존용)")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private GameObject bossPrefab;
    [SerializeField] private GameObject bossSpawnerPrefab;
    
    public List<CellData> AllCells { get; private set; } = new List<CellData>();
    public CellData BossRoomCell { get; private set; }
    public Rect CurrentActiveRoomBounds { get; private set; }

    /// <summary>가장 마지막에 GenerateInitialMap이 고른 두 비인접 허브. 안쪽 분할은 외부에서 진행합니다.</summary>
    public List<CellData> ChosenHubs { get; private set; } = new List<CellData>();

    // [추가] 전체 맵의 바운더리를 카메라 컨트롤러 등 외부에서 알 수 있게 프로퍼티로 제공합니다. (캡슐화)
    public Rect MapBounds { get; private set; }

    public Vector2Int RootGridCount => rootGridCount;
    public int PlayerCurrentDepth { get; private set; } = 0;

    private void Start()
    {
        //GenerateInitialMap();
    }
    
    private void Update()
    {
        // 1. 현재 플레이어의 위치를 기반으로 활성화된 부모 공간 추적 (추가된 부분)
        if (playerController != null)
        {
            CellData playerCell = GetPlayerCurrentCell(playerController.transform);
            if (playerCell != null)
            {
                CurrentActiveRoomBounds = playerCell.Depth > 0 ? playerCell.ParentBounds : Rect.zero;
                
                PlayerCurrentDepth = playerCell.Depth;
            }
        }
        
        // 맵 전체 붕괴가 아닌 개별 세포의 벽 상태를 순회하며 쿨타임 복구
        foreach (var cell in AllCells)
        {
            foreach (var wall in cell.Walls)
            {
                if (wall.RecoveryTimer > 0f)
                {
                    wall.RecoveryTimer -= Time.deltaTime;
                    if (wall.RecoveryTimer <= 0f)
                    {
                        wall.IsShattered = false;
                        wall.RecoveryTimer = 0f;
                    }
                }
            }
        }
    }

    public void GenerateInitialMap()
    {
        ClearCellVisualChildren();
        AllCells.Clear();
        ChosenHubs.Clear();
        BossRoomCell = null;

        foreach (Transform child in transform)
        {
            Destroy(child.gameObject);
        }

        float depth0Size = baseCellSize * Mathf.Pow(3, maxDepth);
        float totalWidth = depth0Size * rootGridCount.x;
        float totalHeight = depth0Size * rootGridCount.y;
        MapBounds = new Rect(-totalWidth / 2f, -totalHeight / 2f, totalWidth, totalHeight);

        CellData mapData = new CellData(MapBounds, MapBounds, -1, "MapBoundary");
        CreateVisualCell(mapData, true); 

        List<CellData> depth0Cells = new List<CellData>();
        int cellIndex = 0;

        for (int y = 0; y < rootGridCount.y; y++)
        {
            for (int x = 0; x < rootGridCount.x; x++)
            {
                float cellX = MapBounds.xMin + (x * depth0Size);
                float cellY = MapBounds.yMin + (y * depth0Size);
                Rect rect = new Rect(cellX, cellY, depth0Size, depth0Size);

                string id = $"Cell_D0_{cellIndex}_{System.Guid.NewGuid().ToString().Substring(0, 4)}";
                CellData newCell = new CellData(rect, rect, 0, id);

                AllCells.Add(newCell);
                depth0Cells.Add(newCell);
                CreateVisualCell(newCell); 
                cellIndex++;
            }
        }

        // "1 depth 큰" 장식용 외곽 그리드 한 겹 생성.
        // playable 영역(MapBounds) 자체를 '한 칸'으로 보는 상위 스케일의 주변 8칸만 추가합니다.
        // AllCells에 추가하지 않으므로 허브/스폰/벽 파괴/셀 탐색 등 게임 로직에 전혀 영향 없음.
        // ClampToMapBounds 덕분에 플레이어 진입도 불가능합니다. 의도적으로 1 depth 큰 형태까지만 그립니다.
        if (showDecorativeOuterRing)
            CreateDecorativeOuterRing();

        // 선택 프랙탈 허브는 맵 중앙 칸에 놓이지 않도록 중앙 좌표를 포함하는 셀을 후보에서 제외합니다.
        Vector2 mapCenter = MapBounds.center;
        const float centerTouchEps = 1e-3f;
        bool BoundsTouches(Rect r, Vector2 p) =>
            p.x >= r.xMin - centerTouchEps && p.x <= r.xMax + centerTouchEps &&
            p.y >= r.yMin - centerTouchEps && p.y <= r.yMax + centerTouchEps;

        List<CellData> centerExcludedCandidates = depth0Cells.FindAll(c => c != null && !BoundsTouches(c.Bounds, mapCenter));
        IReadOnlyList<CellData> hubCandidates = centerExcludedCandidates.Count >= 2 ? centerExcludedCandidates : depth0Cells;

        if (!FractalHubPicker.TryPickTwoNonAdjacentHubs(hubCandidates, rootGridCount.x, rootGridCount.y, out CellData hubA, out CellData hubB))
        {
            hubA = hubCandidates[UnityEngine.Random.Range(0, hubCandidates.Count)];
            hubB = FractalHubPicker.FindAnyNonAdjacent(hubCandidates, rootGridCount.x, hubA);
            if (hubB == null)
                Debug.LogWarning("비인접 허브 2개를 고를 수 없어 단일 허브만 사용합니다.");
        }

        ChosenHubs.Add(hubA);
        if (hubB != null)
            ChosenHubs.Add(hubB);
    }

    /// <summary>
    /// 플레이어가 들어갈 수 없는 "1 depth 큰" 장식 외곽 셀 8개를 생성합니다 (playable 영역 기준 3×3 배치의 중앙 제외).
    /// 각 외곽 셀은 현재 playable <see cref="MapBounds"/> 전체 크기와 같아, playable 맵이 상위 그리드의 한 칸처럼 보입니다.
    /// <see cref="AllCells"/>에 더하지 않아 <see cref="GetCellAtPosition"/>·스폰/허브 선정/벽 파괴 로직 전부에서 무시됩니다.
    /// 렌더링만 수행하며, 의도적으로 한 단계 상위 스케일까지만 보여주고 그 이상은 그리지 않습니다.
    /// </summary>
    private void CreateDecorativeOuterRing()
    {
        float cellW = MapBounds.width;
        float cellH = MapBounds.height;

        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                // 중앙 칸은 실제 playable 영역 — 장식 셀을 덮어쓰지 않습니다.
                if (x == 0 && y == 0) continue;

                float cellX = MapBounds.xMin + x * cellW;
                float cellY = MapBounds.yMin + y * cellH;
                Rect rect = new Rect(cellX, cellY, cellW, cellH);

                string id = $"OuterDeco_{x}_{y}_{System.Guid.NewGuid().ToString().Substring(0, 4)}";
                CellData decoCell = new CellData(rect, rect, 0, id);

                // AllCells.Add 호출하지 않음 — 게임 로직은 이 셀의 존재를 모름.
                CreateVisualCell(decoCell);
            }
        }
    }

    /// <summary>셀 하나를 3×3으로 한 번만 쪼갭니다. 선택용·공격용(깊이 1, 내부 추가 분할 없음).</summary>
    public List<CellData> BuildFractal3x3Only(CellData hub)
    {
        if (hub == null || !AllCells.Contains(hub))
        {
            Debug.LogWarning("BuildFractal3x3Only: 유효하지 않은 셀입니다.");
            return null;
        }

        return SubdivideTargetCellData(hub);
    }

    /// <summary>한 개의 depth-0 허브 아래에 기존과 동일한 중첩 3×3 프랙탈 패턴을 만듭니다. (던전 플로우에서는 미사용)</summary>
    public void BuildNestedFractalUnderHub(CellData hub)
    {
        if (hub == null || !AllCells.Contains(hub))
        {
            Debug.LogWarning("BuildNestedFractalUnderHub: 유효하지 않은 허브입니다.");
            return;
        }

        const int grid3 = 9;

        List<CellData> firstNine = SubdivideTargetCellData(hub);

        PickTwoDistinctIndices(grid3, out int a0, out int a1);
        CellData branchA = firstNine[a0];
        CellData branchB = firstNine[a1];
        List<CellData> innerA = SubdivideTargetCellData(branchA);
        List<CellData> innerB = SubdivideTargetCellData(branchB);

        PickTwoDistinctIndices(grid3, out int b00, out int b01);
        PickTwoDistinctIndices(grid3, out int b10, out int b11);

        SubdivideTargetCellData(innerA[b00]);
        SubdivideTargetCellData(innerA[b01]);
        SubdivideTargetCellData(innerB[b10]);
        SubdivideTargetCellData(innerB[b11]);
    }

    private void ClearCellVisualChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }

    private static void PickTwoDistinctIndices(int count, out int i0, out int i1)
    {
        i0 = UnityEngine.Random.Range(0, count);
        do { i1 = UnityEngine.Random.Range(0, count); } while (i1 == i0);
    }

    public List<CellData> SubdivideTargetCellData(CellData targetData)
    {
        AllCells.Remove(targetData);
        
        Transform visualTransform = transform.Find(targetData.CellID);
        if (visualTransform != null)
        {
            CellVisual visual = visualTransform.GetComponent<CellVisual>();
            if (visual != null) 
            {
                visual.SetSubdividedState(true);
            }
        }

        return DivideAndCreateCell(targetData.Bounds, targetData.Depth + 1, targetData.Bounds);
    }

    public List<CellData> DivideAndCreateCell(Rect currentRect, int depth, Rect? overrideParentBounds = null)
    {
        List<CellData> newlyCreatedCells = new List<CellData>();
        float thirdWidth = currentRect.width / 3f;
        float thirdHeight = currentRect.height / 3f;
        int cellIndex = 0;

        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 3; x++)
            {
                float cellX = currentRect.x + (x * thirdWidth);
                float cellY = currentRect.y + (y * thirdHeight);
                Rect subRect = new Rect(cellX, cellY, thirdWidth, thirdHeight);

                string id = $"Cell_D{depth}_{cellIndex}_{System.Guid.NewGuid().ToString().Substring(0, 4)}";
                Rect parentBounds = overrideParentBounds ?? currentRect;
                CellData newCell = new CellData(subRect, parentBounds, depth, id);

                AllCells.Add(newCell);
                newlyCreatedCells.Add(newCell);
                CreateVisualCell(newCell);
                cellIndex++;
            }
        }
        return newlyCreatedCells;
    }

    private GridVisual ResolveGridVisual()
    {
        if (gridVisual != null)
            return gridVisual;
        if (TryGetComponent(out gridVisual))
            return gridVisual;
        gridVisual = gameObject.AddComponent<GridVisual>();
        return gridVisual;
    }

    private void CreateVisualCell(CellData cellData, bool isMapBoundary = false)
    {
        // 1. 셀 오브젝트 생성 및 기본 위치/크기 설정
        GameObject cellObj = new GameObject(cellData.CellID);
        cellObj.transform.SetParent(this.transform);
        cellObj.transform.position = new Vector3(cellData.Bounds.center.x, cellData.Bounds.center.y, 0);
        cellObj.transform.localScale = new Vector3(cellData.Bounds.width, cellData.Bounds.height, 1);
        
        // 2. 물리적 충돌 처리를 위한 콜라이더 추가 (경계가 아닐 때만)
        if (!isMapBoundary)
        {
            BoxCollider2D collider = cellObj.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
        }

        // 3. 시각적 외곽선을 그리기 위한 설정
        GridVisual visualizer = ResolveGridVisual();
        visualizer.SetupCellOutline(cellObj, cellData);
        
        // 💡 CS0128 에러 해결: 변수가 중복되지 않도록 단 한 번만 선언됩니다.
        CellVisual visual = cellObj.AddComponent<CellVisual>();
                 
        // ==========================================
        // 💡 CS7036 에러 해결: 기존 Initialize 코드는 완전히 지워지고 아래 코드로 교체됩니다.
        // 세 번째 파라미터로 this를 넘겨줍니다.
        // ==========================================
        visual.Initialize(cellData, visualizer, this);

        // 4. 최외곽 맵 경계라면 분할된 것처럼 처리하여 시각적 겹침 방지
        if (isMapBoundary)
        {
            visual.SetSubdividedState(true); 
        }
    }

    /// <summary>해당 좌표를 포함하는 셀 중 <b>가장 깊은(depth 최대)</b> 셀을 반환합니다.</summary>
    public CellData GetCellAtPosition(Vector2 position)
    {
        CellData best = null;
        int bestDepth = int.MinValue;
        foreach (CellData cell in AllCells)
        {
            if (!cell.Bounds.Contains(position))
                continue;
            if (cell.Depth > bestDepth)
            {
                bestDepth = cell.Depth;
                best = cell;
            }
        }
        return best;
    }

    /// <summary>중심이 rect 안에 있는 모든 셀.</summary>
    public List<CellData> GetCellsWithCenterInRect(Rect rect)
    {
        return AllCells.FindAll(c => rect.Contains(c.Bounds.center));
    }

    /// <summary>중심이 rect 안에 있는 셀을 제거하고 비주얼을 파괴합니다.</summary>
    public void RemoveCellsInRect(Rect rect)
    {
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        List<CellData> toRemove = AllCells.FindAll(c => rect.Contains(c.Bounds.center));
        foreach (CellData cell in toRemove)
        {
            AllCells.Remove(cell);
            Transform visualTransform = transform.Find(cell.CellID);
            if (visualTransform != null)
                Destroy(visualTransform.gameObject);
        }
    }

    public List<CellData> GetCellsInParentBounds(Rect parentBounds, int depth)
    {
        return AllCells.FindAll(cell => cell.Depth == depth && cell.ParentBounds == parentBounds);
    }

    public void RevertSubdividedCell(CellData originalData, List<CellData> subCells)
    {
        foreach (var cell in subCells)
        {
            AllCells.Remove(cell);
            Transform visualTransform = transform.Find(cell.CellID);
            if (visualTransform != null) Destroy(visualTransform.gameObject);
        }
        
        AllCells.Add(originalData);
        
        Transform parentVisual = transform.Find(originalData.CellID);
        if (parentVisual != null)
        {
            CellVisual visual = parentVisual.GetComponent<CellVisual>();
            if (visual != null) 
            {
                visual.SetSubdividedState(false);
            }
        }
        else
        {
            CreateVisualCell(originalData);
        }
    }
    
    public void ShatterRandomCells(int targetDepth, float shatterRatio, float recoveryTime, CellData safeCell = null)
    {
        List<CellData> intactCells = AllCells.FindAll(cell => 
            cell.Depth == targetDepth && 
            !cell.IsShattered && 
            cell != safeCell);

        if (intactCells.Count == 0) return;

        int cellsToShatter = Mathf.CeilToInt(intactCells.Count * shatterRatio);

        for (int i = 0; i < intactCells.Count; i++)
        {
            CellData temp = intactCells[i];
            int randomIndex = UnityEngine.Random.Range(i, intactCells.Count);
            intactCells[i] = intactCells[randomIndex];
            intactCells[randomIndex] = temp;
        }

        for (int i = 0; i < cellsToShatter; i++)
        {
            intactCells[i].IsShattered = true;
            intactCells[i].RecoveryTimer = recoveryTime;
        }
    }

    public CellData GetPlayerCurrentCell(Transform playerTransform)
    {
        if (playerTransform == null) return null;
        return GetCellAtPosition(playerTransform.position);
    }
    
    public void ShatterParentZone(Rect parentBounds, int depth, float recoveryTime)
    {
        List<CellData> siblingCells = AllCells.FindAll(cell => 
            cell.Depth == depth && 
            cell.ParentBounds == parentBounds);

        foreach (var cell in siblingCells)
        {
            cell.IsShattered = true;
            cell.RecoveryTimer = recoveryTime;
        }
    }
    
    // [수정점 2] 광역 파괴의 주범이던 부모 연쇄 파괴 로직 완전 삭제!
    public void BreakSpecificWall(CellData cellData, WallDirection dir, float recoveryTime)
    {
        if (cellData == null || dir == WallDirection.None) return;

        // 1. 내가 부딪힌 1칸짜리 선을 쿨타임 가동
        BreakWallInternal(cellData, (int)dir, recoveryTime);

        // 2. 물리적으로 등지고 맞닿은 이웃 방의 선도 같이 쿨타임 가동
        CellData neighbor = FindNeighbor(cellData, dir);
        if (neighbor != null)
        {
            BreakWallInternal(neighbor, (int)GetOppositeDirection(dir), recoveryTime);
        }

        OnWallBroken?.Invoke(cellData, dir);
    }

    // [수정점 3] 시각 효과는 CellVisual이 자동으로 하므로 억지 호출 제거
    private void BreakWallInternal(CellData data, int index, float time)
    {
        if (index < 0 || index >= data.Walls.Length) return;
        data.Walls[index].IsShattered = true;
        data.Walls[index].RecoveryTimer = time;
    }
    
    // [수정점 4] FindNeighbor를 정밀화하여 가장 작게 쪼개진 셀을 추적하도록 변경
    private CellData FindNeighbor(CellData cell, WallDirection dir)
    {
        Vector2 checkPoint = cell.Bounds.center;
        
        // 셀 너비/높이에 비례하여 정확한 이웃 좌표 측정
        float offsetX = cell.Bounds.width * 0.1f; 
        float offsetY = cell.Bounds.height * 0.1f; 

        if (dir == WallDirection.Top) checkPoint.y += cell.Bounds.height / 2f + offsetY;
        else if (dir == WallDirection.Bottom) checkPoint.y -= cell.Bounds.height / 2f + offsetY;
        else if (dir == WallDirection.Left) checkPoint.x -= cell.Bounds.width / 2f + offsetX;
        else if (dir == WallDirection.Right) checkPoint.x += cell.Bounds.width / 2f + offsetX;

        CellData bestMatch = null;
        int maxDepth = int.MinValue;
        foreach (var c in AllCells)
        {
            // Depth가 같은 셀만 찾지 않고, 점을 포함하는 '가장 깊게 쪼개진 셀'을 찾습니다.
            if (c.Bounds.Contains(checkPoint) && c.Depth > maxDepth)
            {
                maxDepth = c.Depth;
                bestMatch = c;
            }
        }
        return bestMatch;
    }

    private WallDirection GetOppositeDirection(WallDirection dir)
    {
        if (dir == WallDirection.Top) return WallDirection.Bottom;
        if (dir == WallDirection.Bottom) return WallDirection.Top;
        if (dir == WallDirection.Left) return WallDirection.Right;
        if (dir == WallDirection.Right) return WallDirection.Left;
        return WallDirection.None;
    }
    
    public bool IsWallBreakable(CellData cell, WallDirection dir)
    {
        // 1. 최외곽 맵(Depth 0 이하)은 더 이상 바깥으로 나갈 곳이 없으므로 무조건 파괴 불가 (문제 3 해결)
        if (cell == null || cell.Depth <= 0) return false;

        // 2. 해당 방향 너머에 있는 이웃 셀 탐색
        CellData neighbor = FindNeighbor(cell, dir);

        // 3. 이웃 셀이 존재하고, 그 이웃의 뎁스가 현재 셀보다 낮아야만(상위 공간으로 나가야만) 파괴 가능 (문제 2 해결)
        if (neighbor != null && neighbor.Depth < cell.Depth)
        {
            return true;
        }

        // 맵 바운더리를 벗어나 이웃이 null인 경우 등은 모두 파괴 불가
        return false;
    }
    
    // ==========================================
    // 💡 공격 가능 벽의 종류
    //   Exit  : 활성 방의 바깥 테두리 (상위/얕은 차원으로 나가는 벽)
    //   Enter : 활성 방 내부에 있는 1단계 안쪽 프랙탈의 테두리 (하위/깊은 차원으로 들어가는 벽)
    // ==========================================
    public BreakableEdgeKind GetBreakableEdgeKind(CellData cell, WallDirection dir)
    {
        if (cell == null) return BreakableEdgeKind.None;

        // 1. 활성화된 방이 아직 설정되지 않았다면 무시
        if (CurrentActiveRoomBounds.width <= 0) return BreakableEdgeKind.None;

        // 2. 이 선이 게임 맵 전체의 절대적인 바깥 테두리라면 부술 수 없으므로 하이라이트 X
        if (IsOnRectBoundary(cell.Bounds, MapBounds, dir)) return BreakableEdgeKind.None;

        CellData neighbor = FindNeighbor(cell, dir);
        if (neighbor == null) return BreakableEdgeKind.None;

        // 3. Exit 후보: 이 벽이 활성 방 외곽과 일치
        if (IsOnRectBoundary(cell.Bounds, CurrentActiveRoomBounds, dir))
        {
            // 이웃이 나보다 얕은 차원일 때만 뚫고 나갈 수 있음
            return neighbor.Depth < cell.Depth
                ? BreakableEdgeKind.Exit
                : BreakableEdgeKind.None;
        }

        // 4. Enter 후보: 활성 방 내부 벽 중, 플레이어 뎁스의 "1단계 안쪽 프랙탈"의 바깥면
        //    - cell은 플레이어 뎁스보다 정확히 1단계 깊어야 (다단계 중첩 중 바로 한 칸 안쪽만)
        //    - neighbor는 플레이어 뎁스 (플레이어가 서 있는 열린 공간)
        //    - cell 자체가 활성 방 내부에 들어있어야 (다른 방의 내부 벽이 걸리지 않도록)
        if (cell.Depth == PlayerCurrentDepth + 1
            && neighbor.Depth == PlayerCurrentDepth
            && IsInsideRect(cell.Bounds, CurrentActiveRoomBounds))
        {
            return BreakableEdgeKind.Enter;
        }

        return BreakableEdgeKind.None;
    }

    // 이전 bool API는 내부적으로 enum을 위임하는 shim으로 유지 (호출부 점진 교체용)
    public bool IsHighlightableBoundary(CellData cell, WallDirection dir)
        => GetBreakableEdgeKind(cell, dir) != BreakableEdgeKind.None;

    private bool IsInsideRect(Rect inner, Rect outer)
    {
        const float eps = 0.01f;
        return inner.xMin >= outer.xMin - eps
            && inner.xMax <= outer.xMax + eps
            && inner.yMin >= outer.yMin - eps
            && inner.yMax <= outer.yMax + eps;
    }
    
    public bool IsOnRectBoundary(Rect inner, Rect outer, WallDirection dir)
    {
        const float eps = 0.01f; // 소수점 오차 허용치

        // 좌표가 일치하는지(Mathf.Abs) 검사함과 동시에,
        // 내 선의 시작점과 끝점이 활성화된 방(outer)의 크기 안쪽에 포함되는지(>=, <=) 깐깐하게 검증합니다.
        
        if (dir == WallDirection.Top) 
            return Mathf.Abs(inner.yMax - outer.yMax) < eps && 
                   inner.xMin >= outer.xMin - eps && 
                   inner.xMax <= outer.xMax + eps;
                   
        if (dir == WallDirection.Bottom) 
            return Mathf.Abs(inner.yMin - outer.yMin) < eps && 
                   inner.xMin >= outer.xMin - eps && 
                   inner.xMax <= outer.xMax + eps;
                   
        if (dir == WallDirection.Left) 
            return Mathf.Abs(inner.xMin - outer.xMin) < eps && 
                   inner.yMin >= outer.yMin - eps && 
                   inner.yMax <= outer.yMax + eps;
                   
        if (dir == WallDirection.Right) 
            return Mathf.Abs(inner.xMax - outer.xMax) < eps && 
                   inner.yMin >= outer.yMin - eps && 
                   inner.yMax <= outer.yMax + eps;
                   
        return false;
    }
}