using System;
using UnityEngine;

/// <summary>
/// 현재 웨이브의 적·보스 수를 추적하고 0이 되면 알립니다.
/// </summary>
public sealed class HostileRegistry
{
    private int activeCount;

    public int ActiveCount => activeCount;

    public event Action OnAllHostilesCleared;

    public void Register(GameObject host)
    {
        if (host == null) return;
        activeCount++;
    }

    public void Unregister(GameObject host)
    {
        if (host == null) return;
        activeCount = Mathf.Max(0, activeCount - 1);
        if (activeCount == 0)
            OnAllHostilesCleared?.Invoke();
    }

    public void ClearListeners()
    {
        OnAllHostilesCleared = null;
    }
}
