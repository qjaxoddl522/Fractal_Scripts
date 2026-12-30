using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 패턴 실행에 필요한 런타임 의존성 묶음.
public class BossContext
{
    public GridManager Grid;
    public Transform Boss;
    public Transform Player;
    public CellData CenterCell;

    // ==========================================
    // 💡 [추가] 반격 기회를 주기 위해 그리드 복구를 지연시키는 시간
    // ==========================================
    public float CrackMaintainTime = 3.0f; 

    public List<GameObject> TrackedSpawns = new List<GameObject>();
    private readonly List<Subdivision> trackedSubdivisions = new List<Subdivision>();
    
    // 💡 [추가] 지연 중인 복구 코루틴 추적용 (보스 사망 시 안전하게 취소하기 위함)
    private List<Coroutine> pendingReverts = new List<Coroutine>();

    public void Track(GameObject obj)
    {
        if (obj != null) TrackedSpawns.Add(obj);
    }

    /// <summary>
    /// 패턴이 분할(프랙탈) 대상으로 삼을 셀을 선택. 플레이어가 서있는 셀과 보스가 서있는 셀을
    /// 후보에서 제외하고, 플레이어 셀과 같은 깊이/같은 부모 영역의 형제 셀 중 랜덤 반환.
    /// 후보가 없으면 null. 호출부는 null 가드 후 SubdivideTracked로 넘기면 된다.
    /// </summary>
    public CellData GetSubdivideTargetExcludingPlayerAndBoss()
    {
        if (Grid == null || Player == null) return null;

        CellData playerCell = Grid.GetPlayerCurrentCell(Player);
        if (playerCell == null) return null;

        CellData bossCell = Boss != null ? Grid.GetPlayerCurrentCell(Boss) : null;

        List<CellData> candidates = new List<CellData>();
        foreach (var cell in Grid.AllCells)
        {
            if (cell == null) continue;
            if (cell == playerCell) continue;
            if (bossCell != null && cell == bossCell) continue;
            if (cell.Depth != playerCell.Depth) continue;
            if (cell.ParentBounds != playerCell.ParentBounds) continue;
            candidates.Add(cell);
        }

        if (candidates.Count == 0) return null;
        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    public List<CellData> SubdivideTracked(CellData parent)
    {
        if (Grid == null || parent == null) return null;
        List<CellData> children = Grid.SubdivideTargetCellData(parent);
        if (children != null && children.Count > 0)
            trackedSubdivisions.Add(new Subdivision(parent, children));
        return children;
    }

    // ==========================================
    // 💡 [핵심 변경] 즉시 복구하지 않고 코루틴을 통해 지연 복구합니다.
    // immediate=true면 지연 없이 바로 되돌리고 트래킹에서 제거합니다.
    // 패턴이 자체 `postPatternKeepTime` 등을 이미 대기하는 경우에 사용하세요.
    // ==========================================
    public void RevertTracked(CellData parent, List<CellData> children, bool immediate = false)
    {
        if (Grid == null || parent == null || children == null) return;

        if (immediate)
        {
            ExecuteRevert(parent, children);
            return;
        }

        // 보스의 MonoBehaviour를 빌려서 코루틴을 실행합니다.
        MonoBehaviour runner = Boss.GetComponent<MonoBehaviour>();
        if (runner != null && CrackMaintainTime > 0f)
        {
            Coroutine c = runner.StartCoroutine(DelayedRevertRoutine(parent, children));
            pendingReverts.Add(c);
        }
        else
        {
            ExecuteRevert(parent, children);
        }
    }

    // 지정된 시간(반격 시간)만큼 기다렸다가 진짜로 차원을 닫는 코루틴
    private IEnumerator DelayedRevertRoutine(CellData parent, List<CellData> children)
    {
        yield return new WaitForSeconds(CrackMaintainTime);
        ExecuteRevert(parent, children);
    }

    // 실제 복구를 수행하는 내부 함수
    private void ExecuteRevert(CellData parent, List<CellData> children)
    {
        if (Grid == null || parent == null || children == null) return;
        
        Grid.RevertSubdividedCell(parent, children);

        for (int i = trackedSubdivisions.Count - 1; i >= 0; i--)
        {
            if (trackedSubdivisions[i].Parent == parent && trackedSubdivisions[i].Children == children)
            {
                trackedSubdivisions.RemoveAt(i);
                break;
            }
        }
    }

    public void ClearSpawns()
    {
        foreach (var obj in TrackedSpawns)
        {
            if (obj == null) continue;

            // 빔은 SoundManager 공유 채널에서 루프 사운드를 재생하므로, 단순 Destroy로는
            // OnDestroy 시점까지 한 프레임 사운드가 새어 나간다. Abort로 동기 정지.
            Beam beam = obj.GetComponent<Beam>();
            if (beam != null)
            {
                beam.Abort();
                continue;
            }

            Object.Destroy(obj);
        }
        TrackedSpawns.Clear();

        // 💡 [추가] 보스가 죽었을 때 대기 중이던 지연 복구 코루틴 취소
        MonoBehaviour runner = Boss != null ? Boss.GetComponent<MonoBehaviour>() : null;
        if (runner != null)
        {
            foreach (var c in pendingReverts)
            {
                if (c != null) runner.StopCoroutine(c);
            }
        }
        pendingReverts.Clear();

        // 남은 분할들 즉시 원상복구 (맵이 깨진 채로 남는 것 방지)
        if (Grid != null)
        {
            for (int i = trackedSubdivisions.Count - 1; i >= 0; i--)
            {
                Subdivision sub = trackedSubdivisions[i];
                if (sub.Parent != null && sub.Children != null)
                    Grid.RevertSubdividedCell(sub.Parent, sub.Children);
            }
        }
        trackedSubdivisions.Clear();
    }

    private readonly struct Subdivision
    {
        public readonly CellData Parent;
        public readonly List<CellData> Children;

        public Subdivision(CellData parent, List<CellData> children)
        {
            Parent = parent;
            Children = children;
        }
    }
}