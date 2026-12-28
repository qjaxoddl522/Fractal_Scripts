using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 한 스테이지(프랙탈 런 한 사이클)의 보스·잡몹 구성. <see cref="RunFlowController"/>의 stages 배열에 순서대로 넣어 사용합니다.
/// </summary>
[CreateAssetMenu(fileName = "StageDefinition", menuName = "Game/Stage Definition", order = 0)]
public class StageDefinition : ScriptableObject
{
    [SerializeField] private GameObject bossPrefab;
    [Tooltip("이 층 이상이면 다음 프랙탈 진입 시 보스만 등장합니다.")]
    [SerializeField] private int bossDungeonFloor = 3;
    [Tooltip("크기는 (bossDungeonFloor - 1). 인덱스 i = dungeonFloor (i+1) 의 후보 풀.")]
    [SerializeField] private List<FloorMobPool> floorPools = new List<FloorMobPool>();

    [Tooltip("크기는 (bossDungeonFloor - 1)이며 floorPools와 같은 인덱스 체계. " +
             "특정 인덱스에 값이 있으면 그 층은 랜덤 MobCombo 대신 해당 고정 아레나 레이아웃을 사용합니다. " +
             "null이면 그 층은 기존대로 floorPools의 랜덤 조합을 사용합니다.")]
    [SerializeField] private List<FixedArenaLayout> floorFixedLayouts = new List<FixedArenaLayout>();
    
    [Header("Visual Theme")]
    [Tooltip("이 스테이지에 진입할 때 서서히 바뀔 카메라 배경색")]
    [SerializeField] private Color stageBackgroundColor = new Color(0.08f, 0.1f, 0.15f); 
    
    [Tooltip("이 스테이지의 기본 테두리 선 색상")]
    [SerializeField] private Color stageLineColor = new Color(0.5f, 0.6f, 0.9f, 0.5f);

    public GameObject BossPrefab => bossPrefab;
    public int BossDungeonFloor => bossDungeonFloor;
    
    public Color StageBackgroundColor => stageBackgroundColor;
    public Color StageLineColor => stageLineColor;

    /// <summary>dungeonFloor(1-base)에 해당하는 후보 조합 리스트. 보스 층/범위 밖이면 null.</summary>
    public IReadOnlyList<MobCombo> GetCombosForFloor(int dungeonFloor)
    {
        int idx = dungeonFloor - 1;
        if (idx < 0 || idx >= floorPools.Count) return null;
        return floorPools[idx]?.combos;
    }

    /// <summary>
    /// dungeonFloor(1-base)에 고정 레이아웃이 지정돼 있으면 반환. 없거나 보스 층/범위 밖이면 null.
    /// null이면 호출부는 <see cref="GetCombosForFloor"/>의 랜덤 조합으로 폴백합니다.
    /// </summary>
    public FixedArenaLayout GetFixedLayoutForFloor(int dungeonFloor)
    {
        int idx = dungeonFloor - 1;
        if (idx < 0 || idx >= floorFixedLayouts.Count) return null;
        return floorFixedLayouts[idx];
    }

    private void OnValidate()
    {
        if (bossDungeonFloor < 1) bossDungeonFloor = 1;
        int desired = Mathf.Max(0, bossDungeonFloor - 1);
        if (floorPools == null) floorPools = new List<FloorMobPool>();
        while (floorPools.Count < desired) floorPools.Add(new FloorMobPool());
        while (floorPools.Count > desired) floorPools.RemoveAt(floorPools.Count - 1);
        for (int i = 0; i < floorPools.Count; i++)
        {
            if (floorPools[i] == null) floorPools[i] = new FloorMobPool();
        }

        if (floorFixedLayouts == null) floorFixedLayouts = new List<FixedArenaLayout>();
        while (floorFixedLayouts.Count < desired) floorFixedLayouts.Add(null);
        while (floorFixedLayouts.Count > desired) floorFixedLayouts.RemoveAt(floorFixedLayouts.Count - 1);
    }
}
