using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class TwinSpheresPattern : IBossPattern
{
    [Header("Twin Spheres Settings")]
    [SerializeField] private GameObject twinSpherePrefabLeft;
    [SerializeField] private GameObject twinSpherePrefabRight;
    [SerializeField] private float sphereSpawnOffsetRatio = 0.3f;

    [SerializeField] private int fireCount = 4;
    [SerializeField] private float fireDelay = 2.0f;

    [Header("Explosion Danmaku Settings")]
    [SerializeField] private GameObject explosionBulletPrefab;
    [SerializeField] private int massiveExplosionBulletCount = 16;

    [SerializeField] private float postPatternKeepTime = 4.0f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log($"패턴 시전: 쌍둥이 구체 (분산된 안전지대 증식)");

        Rect parent = ctx.CenterCell.ParentBounds;
        float subW = parent.width / 3f;
        float subH = parent.height / 3f;
        Vector2[] edgePositions = new Vector2[4]
        {
            new Vector2(parent.center.x, parent.yMax - subH * 0.5f),
            new Vector2(parent.xMax - subW * 0.5f, parent.center.y),
            new Vector2(parent.center.x, parent.yMin + subH * 0.5f),
            new Vector2(parent.xMin + subW * 0.5f, parent.center.y)
        };

        Vector2 targetEdge = edgePositions[Random.Range(0, 4)];
        yield return runner.StartCoroutine(MoveBossRoutine(ctx.Boss, targetEdge, 0.4f));
        yield return new WaitForSeconds(0.5f);

        List<CellData> roomCells = ctx.Grid.GetCellsInParentBounds(ctx.CenterCell.ParentBounds, ctx.CenterCell.Depth);
        CellData currentStandingCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
        CellData currentPlayerCell = ctx.Player != null ? ctx.Grid.GetCellAtPosition(ctx.Player.position) : null;

        if (currentStandingCell != null) roomCells.Remove(currentStandingCell);
        if (currentPlayerCell != null) roomCells.Remove(currentPlayerCell);
        roomCells.Remove(ctx.CenterCell);

        List<CellData> d4Cells = new List<CellData>();
        List<List<CellData>> d5Lists = new List<List<CellData>>();
        List<CellData> d5TargetCells = new List<CellData>();
        List<List<CellData>> d6Lists = new List<List<CellData>>();

        int evasionCount = Mathf.Min(2, roomCells.Count);
        for (int i = 0; i < evasionCount; i++)
        {
            int rand = Random.Range(0, roomCells.Count);
            CellData chosenD4 = roomCells[rand];
            d4Cells.Add(chosenD4);
            roomCells.RemoveAt(rand);

            List<CellData> d5 = ctx.SubdivideTracked(chosenD4);
            d5Lists.Add(d5);

            // [핵심 변경] 인접하지 않게 2곳 선택
            List<int> selectedIndices = GetNonAdjacentIndices(2);
            foreach (int selectedIdx in selectedIndices)
            {
                CellData chosenD5 = d5[selectedIdx];
                d5TargetCells.Add(chosenD5);
                d6Lists.Add(ctx.SubdivideTracked(chosenD5));
            }
        }

        yield return new WaitForSeconds(1.5f);

        for (int wave = 0; wave < fireCount; wave++)
        {
            if (twinSpherePrefabLeft != null && twinSpherePrefabRight != null && ctx.Player != null)
            {
                Vector2 dirToPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Boss.position).normalized;
                Vector2 rightVector = new Vector2(dirToPlayer.y, -dirToPlayer.x);
                float actualOffset = ctx.CenterCell.Bounds.width * sphereSpawnOffsetRatio;

                Vector3 leftPos = ctx.Boss.position - (Vector3)rightVector * actualOffset;
                Vector3 rightPos = ctx.Boss.position + (Vector3)rightVector * actualOffset;

                GameObject sphereL = Object.Instantiate(twinSpherePrefabLeft, leftPos, Quaternion.identity);
                GameObject sphereR = Object.Instantiate(twinSpherePrefabRight, rightPos, Quaternion.identity);

                TwinSphere tsLeft = sphereL.GetComponent<TwinSphere>();
                TwinSphere tsRight = sphereR.GetComponent<TwinSphere>();

                if (tsLeft != null && tsRight != null)
                {
                    tsLeft.Initialize(ctx.Player, -1, ctx.Grid, tsRight, ctx.CenterCell.Depth, parent, explosionBulletPrefab, massiveExplosionBulletCount);
                    tsRight.Initialize(ctx.Player, 1, ctx.Grid, tsLeft, ctx.CenterCell.Depth, parent, explosionBulletPrefab, massiveExplosionBulletCount);
                }
            }

            if (wave < fireCount - 1) yield return new WaitForSeconds(fireDelay);
        }

        yield return new WaitForSeconds(6f);

        if (postPatternKeepTime > 0f) yield return new WaitForSeconds(postPatternKeepTime);

        for (int i = 0; i < d5TargetCells.Count; i++) ctx.RevertTracked(d5TargetCells[i], d6Lists[i], immediate: true);
        for (int i = 0; i < d4Cells.Count; i++) ctx.RevertTracked(d4Cells[i], d5Lists[i], immediate: true);
    }

    private List<int> GetNonAdjacentIndices(int count)
    {
        List<int> result = new List<int>();
        List<int> available = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        int[][] adjacents = new int[][] {
            new int[] { 1, 3 }, new int[] { 0, 2, 4 }, new int[] { 1, 5 },
            new int[] { 0, 4, 6 }, new int[] { 1, 3, 5, 7 }, new int[] { 2, 4, 8 },
            new int[] { 3, 7 }, new int[] { 4, 6, 8 }, new int[] { 5, 7 }
        };

        for (int i = 0; i < count; i++)
        {
            if (available.Count == 0)
            {
                List<int> fallback = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
                foreach (int r in result) fallback.Remove(r);
                if (fallback.Count > 0)
                {
                    int rIdx = Random.Range(0, fallback.Count);
                    result.Add(fallback[rIdx]);
                    fallback.RemoveAt(rIdx);
                }
                continue;
            }

            int selected = available[Random.Range(0, available.Count)];
            result.Add(selected);

            available.Remove(selected);
            foreach (int adj in adjacents[selected]) available.Remove(adj);
        }
        return result;
    }

    private IEnumerator MoveBossRoutine(Transform boss, Vector3 targetPos, float duration)
    {
        Vector3 startPos = boss.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            boss.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        boss.position = targetPos;
    }
}