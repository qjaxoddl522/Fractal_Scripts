using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class AbsoluteGridPattern : IBossPattern
{
    [Header("Grid Settings")]
    [SerializeField] private GameObject laserPrefab;
    [SerializeField] private float gridSpacingRatio = 0.333f;
    [SerializeField] private float thicknessRatio = 0.4f;

    [Header("Safety Settings")]
    [SerializeField] private int maxLaserLimit = 50;

    [Header("Timing")]
    [SerializeField] private float prepDuration = 1.5f;
    [SerializeField] private float warnDuration = 1.5f;
    [SerializeField] private float fireDuration = 0.5f;

    [Tooltip("패턴이 끝난 후 안전지대가 유지되는 시간. 이 시간 동안 다음 패턴도 지연됩니다.")]
    [SerializeField] private float postPatternKeepTime = 3.0f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 절대 크기 격자 장판 + 타이밍 Fill 이펙트");

        if (laserPrefab == null) yield break;

        List<CellData> roomCells = ctx.Grid.GetCellsInParentBounds(ctx.CenterCell.ParentBounds, ctx.CenterCell.Depth);
        CellData currentBossCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
        CellData currentPlayerCell = ctx.Player != null ? ctx.Grid.GetCellAtPosition(ctx.Player.position) : null;

        List<CellData> candidates = new List<CellData>(roomCells);
        candidates.Remove(currentBossCell);
        if (currentPlayerCell != null) candidates.Remove(currentPlayerCell);
        candidates.Remove(ctx.CenterCell);

        List<CellData> depth5TargetCells = new List<CellData>();
        List<List<CellData>> depth6Lists = new List<List<CellData>>();

        if (candidates.Count > 0)
        {
            int safeCount = Mathf.Min(3, candidates.Count);
            for (int i = 0; i < safeCount; i++)
            {
                int rIdx = Random.Range(0, candidates.Count);
                CellData chosen = candidates[rIdx];
                candidates.RemoveAt(rIdx);

                depth5TargetCells.Add(chosen);
                List<CellData> d6 = ctx.SubdivideTracked(chosen);
                depth6Lists.Add(d6);
            }
        }

        yield return new WaitForSeconds(prepDuration);

        Rect arena = ctx.CenterCell.ParentBounds;
        float spacing = arena.width * gridSpacingRatio;
        float thickness = spacing * thicknessRatio;

        int spawnedLaserCount = 0;

        // ==========================================
        // 💡 1. 가로축 레이저 생성 
        // ==========================================
        float startY = arena.center.y - (Mathf.Floor(arena.height / 2f / spacing) * spacing);
        for (float y = startY; y <= arena.yMax + 0.1f; y += spacing)
        {
            if (spawnedLaserCount >= maxLaserLimit) break;
            Vector3 pos = new Vector3(arena.center.x, y, 0);

            // ① 범위를 먼저 보여주는 고정 배경 (콜라이더 없음, Fill 안 함)
            GameObject bgLaser = Object.Instantiate(laserPrefab, pos, Quaternion.identity);
            bgLaser.GetComponent<AbsoluteLaser>()?.Initialize(new Vector2(arena.width, thickness), warnDuration, fireDuration, false, false);
            ctx.Track(bgLaser);

            // ② 스케일이 증가하며 타이밍을 보여주는 타격 레이저 (콜라이더 있음, Fill 함)
            GameObject fillLaser = Object.Instantiate(laserPrefab, pos, Quaternion.identity);
            fillLaser.GetComponent<AbsoluteLaser>()?.Initialize(new Vector2(arena.width, thickness), warnDuration, fireDuration, true, true);
            ctx.Track(fillLaser);

            spawnedLaserCount += 2;
        }

        // ==========================================
        // 💡 2. 세로축 레이저 생성
        // ==========================================
        float startX = arena.center.x - (Mathf.Floor(arena.width / 2f / spacing) * spacing);
        for (float x = startX; x <= arena.xMax + 0.1f; x += spacing)
        {
            if (spawnedLaserCount >= maxLaserLimit) break;
            Vector3 pos = new Vector3(x, arena.center.y, 0);

            // ① 범위를 먼저 보여주는 고정 배경 (콜라이더 없음, Fill 안 함)
            GameObject bgLaser = Object.Instantiate(laserPrefab, pos, Quaternion.identity);
            bgLaser.GetComponent<AbsoluteLaser>()?.Initialize(new Vector2(thickness, arena.height), warnDuration, fireDuration, false, false);
            ctx.Track(bgLaser);

            // ② 스케일이 증가하며 타이밍을 보여주는 타격 레이저 (콜라이더 있음, Fill 함)
            GameObject fillLaser = Object.Instantiate(laserPrefab, pos, Quaternion.identity);
            fillLaser.GetComponent<AbsoluteLaser>()?.Initialize(new Vector2(thickness, arena.height), warnDuration, fireDuration, true, true);
            ctx.Track(fillLaser);

            spawnedLaserCount += 2;
        }

        yield return new WaitForSeconds(warnDuration + fireDuration + 0.1f);

        if (postPatternKeepTime > 0f) yield return new WaitForSeconds(postPatternKeepTime);

        for (int i = 0; i < depth5TargetCells.Count; i++)
        {
            ctx.RevertTracked(depth5TargetCells[i], depth6Lists[i], immediate: true);
        }
    }
}