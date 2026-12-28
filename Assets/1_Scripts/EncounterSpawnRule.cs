using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct EncounterSpawnRule
{
    public GameObject enemyPrefab;
    [Min(0)] public int count;
}

[System.Serializable]
public class MobCombo
{
    [Tooltip("이 조합이 뽑혔을 때 함께 스폰되는 적 규칙들. 여러 종류를 섞을 수 있습니다.")]
    public List<EncounterSpawnRule> rules = new List<EncounterSpawnRule>();
}

[System.Serializable]
public class FloorMobPool
{
    [Tooltip("이 층에서 진입 시 무작위로 하나가 선택되는 후보 조합들.")]
    public List<MobCombo> combos = new List<MobCombo>();
}

/// <summary>
/// 특정 셀(또는 셀 집합) 내부 랜덤 위치에 적/보스를 깝니다.
/// </summary>
public static class EncounterWaveSpawner
{
    public static int SpawnMobsInCells(
        GridManager grid,
        Transform player,
        HostileRegistry registry,
        IReadOnlyList<EncounterSpawnRule> mobRules,
        IReadOnlyList<CellData> targetCells,
        Transform parent)
    {
        if (grid == null || mobRules == null || targetCells == null || targetCells.Count == 0)
            return 0;

        int spawned = 0;
        for (int r = 0; r < mobRules.Count; r++)
        {
            EncounterSpawnRule rule = mobRules[r];
            if (rule.enemyPrefab == null || rule.count <= 0) continue;

            for (int i = 0; i < rule.count; i++)
            {
                CellData cell = targetCells[Random.Range(0, targetCells.Count)];
                Vector2 pos = RandomPointInRect(cell.Bounds);
                GameObject go = Object.Instantiate(rule.enemyPrefab, pos, Quaternion.identity, parent);
                if (go.TryGetComponent(out EnemyController ec))
                    ec.Initialize(grid, player, registry);
                spawned++;
            }
        }
        return spawned;
    }

    /// <summary>
    /// 셀 내부의 로컬 좌표(0~1)에 프리팹 한 마리를 스폰합니다.
    /// <see cref="FixedArenaLayout"/>의 Mob 슬롯처럼 "정확한 위치"가 필요한 경로에서 사용합니다.
    /// </summary>
    public static bool SpawnOneMobAtLocalPoint(
        GridManager grid,
        Transform player,
        HostileRegistry registry,
        GameObject enemyPrefab,
        Rect cellBounds,
        Vector2 localPos01,
        Transform parent)
    {
        if (grid == null || enemyPrefab == null) return false;
        if (cellBounds.width <= 0f || cellBounds.height <= 0f) return false;

        float lx = Mathf.Clamp01(localPos01.x);
        float ly = Mathf.Clamp01(localPos01.y);
        Vector3 pos = new Vector3(
            cellBounds.xMin + lx * cellBounds.width,
            cellBounds.yMin + ly * cellBounds.height,
            0f);
        GameObject go = Object.Instantiate(enemyPrefab, pos, Quaternion.identity, parent);
        if (go.TryGetComponent(out EnemyController ec))
            ec.Initialize(grid, player, registry);
        return true;
    }

    public static bool SpawnBossInCell(
        GridManager grid,
        Transform player,
        HostileRegistry registry,
        GameObject bossPrefab,
        CellData cell,
        Transform parent)
    {
        if (grid == null || bossPrefab == null || cell == null) return false;

        Vector3 pos = new Vector3(cell.Bounds.center.x, cell.Bounds.center.y, 0f);
        GameObject go = Object.Instantiate(bossPrefab, pos, Quaternion.identity, parent);
        if (go.TryGetComponent(out BossController boss))
            boss.Initialize(grid, cell, player, registry);
        return true;
    }

    /// <summary>프랙탈(아레나) rect의 월드 중앙에 보스를 두고, 그 점을 포함하는 가장 깊은 셀로 BossContext를 맞춥니다.</summary>
    public static bool SpawnBossAtFractalCenter(
        GridManager grid,
        Transform player,
        HostileRegistry registry,
        GameObject bossPrefab,
        Rect fractalArena,
        Transform parent)
    {
        if (grid == null || bossPrefab == null)
            return false;

        Vector2 center = fractalArena.center;
        CellData cell = FindDeepestCellContainingPoint(grid, center);
        if (cell == null)
        {
            Debug.LogWarning("SpawnBossAtFractalCenter: 중앙 좌표를 포함하는 셀이 없습니다.");
            return false;
        }

        Vector3 pos = new Vector3(center.x, center.y, 0f);
        GameObject go = Object.Instantiate(bossPrefab, pos, Quaternion.identity, parent);
        if (go.TryGetComponent(out BossController boss))
            boss.Initialize(grid, cell, player, registry);
        return true;
    }

    private static CellData FindDeepestCellContainingPoint(GridManager grid, Vector2 worldPoint)
    {
        CellData best = null;
        int bestDepth = int.MinValue;
        foreach (CellData c in grid.AllCells)
        {
            if (!c.Bounds.Contains(worldPoint))
                continue;
            if (c.Depth > bestDepth)
            {
                bestDepth = c.Depth;
                best = c;
            }
        }
        return best;
    }

    private static Vector2 RandomPointInRect(Rect r)
    {
        float x = Random.Range(r.xMin, r.xMax);
        float y = Random.Range(r.yMin, r.yMax);
        return new Vector2(x, y);
    }
}
