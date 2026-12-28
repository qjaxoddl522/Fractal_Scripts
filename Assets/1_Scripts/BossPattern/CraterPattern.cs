using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class CraterPattern : IBossPattern
{
    [Header("Crater (Safe Zones)")]
    [Tooltip("1차 안전지대 개수")]
    [SerializeField] private int craterCount = 2;
    [Tooltip("각 1차 안전지대 내부에 생성할 2중 안전지대 개수")]
    [SerializeField] private int subCraterCount = 3;
    [Tooltip("안전지대가 생성된 후 탄막을 쏘기 전까지의 대기 시간")]
    [SerializeField] private float prepareDelay = 0.5f;
    [Tooltip("패턴 종료 후 안전지대가 유지되는 시간 (다음 패턴 지연)")]
    [SerializeField] private float postPatternKeepTime = 4.0f;

    [Header("Danmaku")]
    [SerializeField] private GameObject bulletPrefab;
    [Tooltip("한 파동당 발사할 탄막 개수 (기본 24)")]
    [SerializeField] private int danmakuCount = 24;
    [Tooltip("파동 발사 횟수")]
    [SerializeField] private int waveCount = 3;
    [Tooltip("각 파동 사이의 간격 (초)")]
    [SerializeField] private float waveInterval = 0.5f;
    [Tooltip("다음 파동을 쏠 때마다 틀어지는 회전 각도 (도 단위)")]
    [SerializeField] private float angleRotationPerWave = 15f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log($"패턴 시전: 공간 침식 ({waveCount}연속 회전 파동 + 분산 이중 안전지대)");

        List<CellData> roomCells = ctx.Grid.GetCellsInParentBounds(ctx.CenterCell.ParentBounds, ctx.CenterCell.Depth);

        // 1. 방 리스트가 꼬이지 않도록 실제 좌표를 바탕으로 0(좌하단)~8(우상단) 배열로 재정렬
        CellData[] orderedCells = new CellData[9];
        Rect parent = ctx.CenterCell.ParentBounds;
        float subW = parent.width / 3f;
        float subH = parent.height / 3f;

        foreach (var cell in roomCells)
        {
            int col = Mathf.Clamp(Mathf.FloorToInt((cell.Bounds.center.x - parent.xMin) / subW), 0, 2);
            int row = Mathf.Clamp(Mathf.FloorToInt((cell.Bounds.center.y - parent.yMin) / subH), 0, 2);
            orderedCells[row * 3 + col] = cell;
        }

        CellData currentBossCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
        CellData currentPlayerCell = ctx.Player != null ? ctx.Grid.GetCellAtPosition(ctx.Player.position) : null;

        // 2. 보스, 플레이어, 정중앙 타일을 배제한 사용 가능한 인덱스(0~8)만 추출
        List<int> validRoomIndices = new List<int>();
        for (int i = 0; i < 9; i++)
        {
            if (i == 4) continue; // 정중앙 배제
            if (orderedCells[i] == null) continue;
            if (orderedCells[i] == currentBossCell) continue; // 보스 배제
            if (orderedCells[i] == currentPlayerCell) continue; // 플레이어 배제
            validRoomIndices.Add(i);
        }

        // 3. 남은 타일 중 인접하지 않게 1차 안전지대 선택
        List<int> chosenRoomIndices = GetNonAdjacentIndices(craterCount, validRoomIndices);

        List<CellData> d4Cells = new List<CellData>();
        List<List<CellData>> d5Lists = new List<List<CellData>>();
        List<CellData> d5TargetCells = new List<CellData>();
        List<List<CellData>> d6Lists = new List<List<CellData>>();

        foreach (int idx in chosenRoomIndices)
        {
            CellData chosenD4 = orderedCells[idx];
            d4Cells.Add(chosenD4);

            List<CellData> d5 = ctx.SubdivideTracked(chosenD4);
            d5Lists.Add(d5);

            // 4. 각 1차 안전지대 내부에서 인접하지 않은 2차(이중) 안전지대 선택
            List<int> allSubIndices = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
            List<int> subSelected = GetNonAdjacentIndices(subCraterCount, allSubIndices);

            foreach (int subIdx in subSelected)
            {
                CellData targetD5 = d5[subIdx];
                d5TargetCells.Add(targetD5);
                d6Lists.Add(ctx.SubdivideTracked(targetD5));
            }
        }

        yield return new WaitForSeconds(prepareDelay);

        // 5. 파동 다중 발사 로직 (점차 각도를 비틀면서 발사)
        for (int w = 0; w < waveCount; w++)
        {
            float currentWaveAngleOffset = w * angleRotationPerWave;
            FireDanmaku(ctx, currentWaveAngleOffset);

            if (w < waveCount - 1)
            {
                yield return new WaitForSeconds(waveInterval);
            }
        }

        // 6. 패턴 종료 및 안전지대 유지
        if (postPatternKeepTime > 0f) yield return new WaitForSeconds(postPatternKeepTime);

        // 생성 역순으로 복구 (Depth 3 복구 -> Depth 2 복구)
        for (int i = 0; i < d5TargetCells.Count; i++)
        {
            ctx.RevertTracked(d5TargetCells[i], d6Lists[i], immediate: true);
        }
        for (int i = 0; i < d4Cells.Count; i++)
        {
            ctx.RevertTracked(d4Cells[i], d5Lists[i], immediate: true);
        }
    }

    private void FireDanmaku(BossContext ctx, float angleOffset)
    {
        if (bulletPrefab == null) return;

        float angleStep = 360f / danmakuCount;

        for (int i = 0; i < danmakuCount; i++)
        {
            float currentAngle = angleOffset + (i * angleStep);
            float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
            Vector2 direction = new Vector2(dirX, dirY);

            GameObject bulletObj = Object.Instantiate(bulletPrefab, ctx.Boss.position, Quaternion.identity);
            BulletController bullet = bulletObj.GetComponent<BulletController>();
            if (bullet != null) bullet.Initialize(direction, ctx.Grid);
        }
    }

    // 십자 인접하지 않은 인덱스 추출 헬퍼 함수
    private List<int> GetNonAdjacentIndices(int count, List<int> availableIndices)
    {
        List<int> result = new List<int>();
        List<int> available = new List<int>(availableIndices);

        int[][] adjacents = new int[][] {
            new int[] { 1, 3 }, new int[] { 0, 2, 4 }, new int[] { 1, 5 },
            new int[] { 0, 4, 6 }, new int[] { 1, 3, 5, 7 }, new int[] { 2, 4, 8 },
            new int[] { 3, 7 }, new int[] { 4, 6, 8 }, new int[] { 5, 7 }
        };

        for (int i = 0; i < count; i++)
        {
            if (available.Count == 0) // 후보가 고갈되었을 때의 강제 할당 폴백
            {
                List<int> fallback = new List<int>(availableIndices);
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
}