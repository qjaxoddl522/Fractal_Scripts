using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스의 한 페이즈를 정의. HP 비율 임계값 이하일 때 활성화되며,
/// 자체 패턴 리스트·쿨다운·선택 모드를 가진다.
/// BossController의 phases 리스트에 HP 임계값 내림차순(1.0 → 0.4 → …)으로 넣으면
/// 현재 HP 비율에 맞는 가장 낮은 임계값 페이즈가 선택된다.
/// </summary>
[System.Serializable]
public class BossPhase
{
    public enum SelectionMode { Sequential, Random }

    [Tooltip("이 페이즈가 활성화되는 HP 비율 상한 (1.0 = 풀피부터, 0.4 = 40% 이하부터)")]
    [Range(0f, 1f)]
    public float hpThreshold = 1f;

    [Tooltip("페이즈 전환 시 재생할 연출 대기 시간 (첫 전환 시 한 번만)")]
    public float transitionDelay = 0f;

    [Tooltip("패턴 간 쿨다운")]
    public float patternCooldown = 3f;

    [Tooltip("깬 벽(균열)이 회복되기 전까지 열린 채로 유지되는 시간(초)")]
    public float crackMaintainTime = 3f;

    [Tooltip("패턴 선택 방식")]
    public SelectionMode selectionMode = SelectionMode.Sequential;

    [SerializeReference]
    public List<IBossPattern> patterns = new List<IBossPattern>();

    [HideInInspector] public int sequentialIndex = 0;
    [HideInInspector] public bool hasTransitioned = false;

    public void ResetState()
    {
        sequentialIndex = 0;
        hasTransitioned = false;
    }

    public IBossPattern PickPattern()
    {
        if (patterns == null || patterns.Count == 0) return null;

        if (selectionMode == SelectionMode.Random)
            return patterns[Random.Range(0, patterns.Count)];

        IBossPattern p = patterns[sequentialIndex];
        sequentialIndex = (sequentialIndex + 1) % patterns.Count;
        return p;
    }
}
