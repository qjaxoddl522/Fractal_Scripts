using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 프랙탈 분기 선택 구역: 일반 이동으로는 밀어내고, 대시 종료 시점에만 진입 직사각형을 판정합니다.
/// GridVisual / CellVisual과 분리된 정책 전용 유틸입니다.
/// </summary>
public static class FractalChoiceEntryGate
{
    public static bool IsValidRect(Rect r) => r.width > 0f && r.height > 0f;

    public static bool Contains(Rect r, Vector2 p) => IsValidRect(r) && r.Contains(p);

    /// <summary>점이 속한 선택 구역(겹침이면 중심에 더 가까운 쪽)을 반환합니다.</summary>
    public static bool TryGetEnteredChoiceRect(Vector2 p, Rect choiceA, Rect choiceB, out Rect entered, out Rect discard)
    {
        entered = default;
        discard = default;

        bool inA = Contains(choiceA, p);
        bool inB = Contains(choiceB, p);
        if (!inA && !inB)
            return false;

        if (inA && inB)
        {
            float dA = (choiceA.center - p).sqrMagnitude;
            float dB = (choiceB.center - p).sqrMagnitude;
            if (dA <= dB)
            {
                entered = choiceA;
                discard = choiceB;
            }
            else
            {
                entered = choiceB;
                discard = choiceA;
            }
        }
        else if (inA)
        {
            entered = choiceA;
            discard = choiceB;
        }
        else
        {
            entered = choiceB;
            discard = choiceA;
        }

        return true;
    }

    /// <summary>직사각형 밖으로 가장 가까운 면을 통해 밀어냅니다.</summary>
    public static Vector3 PushOutsideRect(Vector3 p, Rect r, float pad)
    {
        Vector2 v = p;
        if (!IsValidRect(r) || !r.Contains(v))
            return p;

        float dL = v.x - r.xMin;
        float dR = r.xMax - v.x;
        float dB = v.y - r.yMin;
        float dT = r.yMax - v.y;
        float m = Mathf.Min(dL, dR, dB, dT);
        const float eps = 0.0001f;

        if (Mathf.Abs(m - dL) < eps)
            return new Vector3(r.xMin - pad, p.y, p.z);
        if (Mathf.Abs(m - dR) < eps)
            return new Vector3(r.xMax + pad, p.y, p.z);
        if (Mathf.Abs(m - dB) < eps)
            return new Vector3(p.x, r.yMin - pad, p.z);
        return new Vector3(p.x, r.yMax + pad, p.z);
    }

    /// <summary>둘 이상의 선택 구역 밖으로 나올 때까지 반복 밀어냅니다(겹침 대응).</summary>
    public static Vector3 PushOutsideBlockingRects(Vector3 p, Rect a, Rect b, float pad)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 v = p;
            bool inA = Contains(a, v);
            bool inB = Contains(b, v);
            if (!inA && !inB)
                return p;
            if (inA)
                p = PushOutsideRect(p, a, pad);
            if (inB)
                p = PushOutsideRect(p, b, pad);
        }

        return p;
    }

    /// <summary>N개의 선택 구역 중 점이 속한 가장 가까운 구역의 인덱스를 반환합니다.</summary>
    public static bool TryGetEnteredChoiceRect(Vector2 p, IReadOnlyList<Rect> choices, out int enteredIndex)
    {
        enteredIndex = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < choices.Count; i++)
        {
            if (!Contains(choices[i], p)) continue;
            float dist = (choices[i].center - p).sqrMagnitude;
            if (dist < bestDist)
            {
                bestDist = dist;
                enteredIndex = i;
            }
        }
        return enteredIndex >= 0;
    }

    /// <summary>N개의 선택 구역 밖으로 나올 때까지 반복 밀어냅니다.</summary>
    public static Vector3 PushOutsideBlockingRects(Vector3 p, IReadOnlyList<Rect> rects, float pad)
    {
        for (int iter = 0; iter < 8; iter++)
        {
            bool pushed = false;
            for (int i = 0; i < rects.Count; i++)
            {
                if (Contains(rects[i], (Vector2)p))
                {
                    p = PushOutsideRect(p, rects[i], pad);
                    pushed = true;
                }
            }
            if (!pushed) break;
        }
        return p;
    }

    /// <summary>
    /// 두 축 정렬 직사각형이 <b>변을 공유하는 직교 인접</b>인지(대각선 코너만 맞닿음은 false).
    /// </summary>
    public static bool AreAxisAlignedRectsCardinallyAdjacent(Rect a, Rect b)
    {
        const float eps = 1e-3f;

        // 세로로 맞닿음: 한쪽의 xMax ≈ 다른 쪽의 xMin, y 구간이 선분 길이만큼 겹침
        if (Mathf.Abs(a.xMax - b.xMin) < eps || Mathf.Abs(a.xMin - b.xMax) < eps)
        {
            float yOverlap = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            if (yOverlap > eps)
                return true;
        }

        // 가로로 맞닿음: yMax ≈ yMin, x 구간 겹침
        if (Mathf.Abs(a.yMax - b.yMin) < eps || Mathf.Abs(a.yMin - b.yMax) < eps)
        {
            float xOverlap = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            if (xOverlap > eps)
                return true;
        }

        return false;
    }
}
