using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GiantChargePattern : IBossPattern
{
    [Header("Charge Settings")]
    [SerializeField] private float chargeSpeed = 30f;
    [SerializeField] private float bounceSpeedDecay = 0.8f;
    [SerializeField] private float chargeDuration = 2.0f;
    [SerializeField] private float creepSpeedFactor = 0.08f;
    [SerializeField] private float shakeIntensityRatio = 0.05f;

    [Header("Trap Setting")]
    [SerializeField] private float trapSlowdownFactor = 0.1f;
    [SerializeField] private float postPatternKeepTime = 2.5f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 거대 돌진 (보스 방 3x3 격자 중 일부 셀 분할·회피)");

        List<CellData> roomCells = ctx.Grid.GetCellsInParentBounds(ctx.CenterCell.ParentBounds, ctx.CenterCell.Depth);
        CellData currentBossCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
        CellData currentPlayerCell = ctx.Player != null ? ctx.Grid.GetCellAtPosition(ctx.Player.position) : null;

        List<CellData> candidates = new List<CellData>();

        if (currentPlayerCell != null && roomCells.Contains(currentPlayerCell))
        {
            int pIdx = roomCells.IndexOf(currentPlayerCell);
            if (pIdx >= 3) candidates.Add(roomCells[pIdx - 3]);
            if (pIdx < 6) candidates.Add(roomCells[pIdx + 3]);
            if (pIdx % 3 != 0) candidates.Add(roomCells[pIdx - 1]);
            if (pIdx % 3 != 2) candidates.Add(roomCells[pIdx + 1]);
        }
        else candidates = new List<CellData>(roomCells);

        candidates.Remove(currentBossCell);
        candidates.Remove(currentPlayerCell);
        candidates.Remove(ctx.CenterCell);

        int evasionCount = Mathf.Min(2, candidates.Count);

        List<CellData> d4Cells = new List<CellData>();
        List<List<CellData>> d5Lists = new List<List<CellData>>();
        List<CellData> d5TargetCells = new List<CellData>();
        List<List<CellData>> d6Lists = new List<List<CellData>>();

        for (int i = 0; i < evasionCount; i++)
        {
            int rand = Random.Range(0, candidates.Count);
            CellData chosen = candidates[rand];
            d4Cells.Add(chosen);
            candidates.RemoveAt(rand);

            List<CellData> d5 = ctx.SubdivideTracked(chosen);
            d5Lists.Add(d5);

            List<int> selectedIndices = GetNonAdjacentIndices(3);
            foreach (int selectedIdx in selectedIndices)
            {
                CellData targetD5 = d5[selectedIdx];
                d5TargetCells.Add(targetD5);
                d6Lists.Add(ctx.SubdivideTracked(targetD5));
            }
        }

        FractalScaler fractal = ctx.Boss.GetComponent<FractalScaler>();
        float prepDuration = 1.5f;
        float prepTimer = 0f;
        float creepSpeed = chargeSpeed * creepSpeedFactor;
        Vector2 logicalPosition = ctx.Boss.position;

        while (prepTimer < prepDuration)
        {
            Vector2 dirToPlayer = ((Vector2)ctx.Player.position - logicalPosition).normalized;
            float actualCreepSpeed = creepSpeed * fractal.CurrentMultiplier;

            CellData currentCell = ctx.Grid.GetCellAtPosition(logicalPosition);
            if (currentCell != null && currentCell.Depth > ctx.CenterCell.Depth) actualCreepSpeed *= trapSlowdownFactor;

            logicalPosition += dirToPlayer * actualCreepSpeed * Time.deltaTime;
            float intensityMultiplier = prepTimer / prepDuration;
            float actualShake = fractal.VisualScale * shakeIntensityRatio * intensityMultiplier;
            Vector2 shakeOffset = Random.insideUnitCircle * actualShake;

            ctx.Boss.position = logicalPosition + shakeOffset;
            prepTimer += Time.deltaTime;
            yield return null;
        }

        ctx.Boss.position = logicalPosition;
        Vector2 chargeDir = (ctx.Player.position - ctx.Boss.position).normalized;
        float timer = 0f;
        Rect arena = ctx.CenterCell.ParentBounds;
        float currentChargeSpeed = chargeSpeed;

        // ==========================================
        // 돌진 중: 보스 충돌 시 플레이어에게 접촉 데미지 켬
        // ==========================================
        BossController bossCtrl = ctx.Boss.GetComponent<BossController>();
        if (bossCtrl != null) bossCtrl.SetContactDamage(true);

        while (timer < chargeDuration)
        {
            float actualSpeed = currentChargeSpeed * fractal.CurrentMultiplier;
            CellData currentCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
            if (currentCell != null && currentCell.Depth > ctx.CenterCell.Depth) actualSpeed *= trapSlowdownFactor;

            Vector2 nextPos = (Vector2)ctx.Boss.position + chargeDir * actualSpeed * Time.deltaTime;
            float bouncePadding = fractal.VisualScale * 0.4f;
            bool bounced = false;

            if (nextPos.x - bouncePadding <= arena.xMin) { chargeDir.x *= -1; nextPos.x = arena.xMin + bouncePadding; bounced = true; }
            else if (nextPos.x + bouncePadding >= arena.xMax) { chargeDir.x *= -1; nextPos.x = arena.xMax - bouncePadding; bounced = true; }

            if (nextPos.y - bouncePadding <= arena.yMin) { chargeDir.y *= -1; nextPos.y = arena.yMin + bouncePadding; bounced = true; }
            else if (nextPos.y + bouncePadding >= arena.yMax) { chargeDir.y *= -1; nextPos.y = arena.yMax - bouncePadding; bounced = true; }

            if (bounced) { chargeDir.Normalize(); currentChargeSpeed *= bounceSpeedDecay; }

            ctx.Boss.position = nextPos;
            timer += Time.deltaTime;
            yield return null;
        }

        // ==========================================
        // 돌진 종료: 접촉 데미지 끔
        // ==========================================
        if (bossCtrl != null) bossCtrl.SetContactDamage(false);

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
}