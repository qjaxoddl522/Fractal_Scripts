using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 루트(depth 0) 그리드에서 서로 4방향으로 인접하지 않은 두 허브를 고릅니다.
/// </summary>
public static class FractalHubPicker
{
    /// <summary>
    /// depth0Cells는 행 우선(y 증가, 안쪽 x 루프)으로 채워졌다고 가정합니다. <see cref="GridManager"/>와 동일 순서.
    /// </summary>
    public static bool TryPickTwoNonAdjacentHubs(
        IReadOnlyList<CellData> depth0Cells,
        int gridWidth,
        int gridHeight,
        out CellData hubA,
        out CellData hubB)
    {
        hubA = null;
        hubB = null;
        if (depth0Cells == null || depth0Cells.Count < 2 || gridWidth <= 0 || gridHeight <= 0)
            return false;

        for (int attempt = 0; attempt < 400; attempt++)
        {
            int i0 = Random.Range(0, depth0Cells.Count);
            int i1 = Random.Range(0, depth0Cells.Count);
            if (i0 == i1) continue;

            if (!AreFourNeighbors(i0, i1, gridWidth) && depth0Cells[i0] != null && depth0Cells[i1] != null)
            {
                hubA = depth0Cells[i0];
                hubB = depth0Cells[i1];
                return true;
            }
        }

        for (int a = 0; a < depth0Cells.Count; a++)
        {
            for (int b = a + 1; b < depth0Cells.Count; b++)
            {
                if (!AreFourNeighbors(a, b, gridWidth))
                {
                    hubA = depth0Cells[a];
                    hubB = depth0Cells[b];
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary><paramref name="anchor"/>와 4방향 인접하지 않은 첫 셀. 없으면 null.</summary>
    public static CellData FindAnyNonAdjacent(IReadOnlyList<CellData> depth0Cells, int gridWidth, CellData anchor)
    {
        if (depth0Cells == null || anchor == null || gridWidth <= 0)
            return null;

        int anchorIndex = -1;
        for (int i = 0; i < depth0Cells.Count; i++)
        {
            if (depth0Cells[i] == anchor)
            {
                anchorIndex = i;
                break;
            }
        }

        if (anchorIndex < 0)
            return null;

        for (int i = 0; i < depth0Cells.Count; i++)
        {
            if (i == anchorIndex) continue;
            if (!AreFourNeighbors(anchorIndex, i, gridWidth) && depth0Cells[i] != null)
                return depth0Cells[i];
        }

        return null;
    }

    private static bool AreFourNeighbors(int indexA, int indexB, int gridWidth)
    {
        int ax = indexA % gridWidth;
        int ay = indexA / gridWidth;
        int bx = indexB % gridWidth;
        int by = indexB / gridWidth;
        int manhattan = Mathf.Abs(ax - bx) + Mathf.Abs(ay - by);
        return manhattan == 1;
    }
}
