using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3×3 아레나 한 칸이 담는 내용의 종류.
/// </summary>
public enum ArenaSlotKind
{
    /// <summary>아무것도 배치하지 않는 빈 칸.</summary>
    Empty = 0,
    /// <summary>그 칸 안에 <see cref="ArenaSlot.mobs"/>에 지정된 몹들을 각자 오프셋 위치에 배치.</summary>
    Mob = 1,
    /// <summary>
    /// 그 칸을 <see cref="GridManager.BuildFractal3x3Only"/>로 한 번 더 쪼개 서브 아레나로 만듭니다.
    /// 기존 <c>combatA/combatB</c>와 동일한 시각 효과이며, <see cref="ArenaSlot.childLayout"/>이 있으면
    /// 서브 아레나 안에 재귀적으로 더 많은 배치를 만들 수 있습니다.
    /// </summary>
    SubArena = 2
}

/// <summary>
/// <see cref="ArenaSlot"/> 안에 배치할 몹 하나와 그 로컬 오프셋(0~1).
/// 셀 내부에서 y=0 은 아래, y=1 은 위입니다. <see cref="GridManager"/>의 좌표계와 일치합니다.
/// </summary>
[System.Serializable]
public class MobPlacement
{
    public GameObject enemyPrefab;

    [Tooltip("셀 내부 로컬 좌표(0~1). (0,0)=왼쪽 아래, (1,1)=오른쪽 위.")]
    public Vector2 localPos01 = new Vector2(0.5f, 0.5f);
}

/// <summary>
/// <see cref="FixedArenaLayout"/>의 한 칸(9칸 중 하나)이 담는 데이터.
/// 인덱스 규약: <c>i = y*3 + x</c> (x,y: 0~2, 왼쪽 아래가 (0,0)). <see cref="GridManager.DivideAndCreateCell"/>의
/// for 루프 배치 순서와 동일합니다.
/// </summary>
[System.Serializable]
public class ArenaSlot
{
    public ArenaSlotKind kind = ArenaSlotKind.Empty;

    [Tooltip("kind == Mob 일 때 이 셀에 스폰될 몹들의 리스트. " +
             "각 항목이 자기만의 프리팹과 셀 내부 로컬 좌표(0~1)를 가집니다.")]
    public List<MobPlacement> mobs = new List<MobPlacement>();

    [Header("Sub Arena")]
    [Tooltip("kind == SubArena 일 때 재귀적으로 적용할 자식 레이아웃. " +
             "null이면 빈 3×3(장식용) 서브 아레나만 만들어집니다.")]
    public FixedArenaLayout childLayout;
}

/// <summary>
/// 한 아레나(3×3)의 고정 배치 정의. <see cref="StageDefinition"/>의 특정 층에 할당하면
/// 그 층의 전투 세팅이 랜덤 <c>MobCombo</c> 대신 이 레이아웃으로 대체됩니다.
/// <para>
/// <see cref="ArenaSlotKind.SubArena"/> 슬롯의 <see cref="ArenaSlot.childLayout"/>으로 다른
/// <see cref="FixedArenaLayout"/> 에셋을 가리켜 재귀적으로 배치를 만들 수 있습니다.
/// </para>
/// </summary>
[CreateAssetMenu(fileName = "FixedArenaLayout", menuName = "Game/Fixed Arena Layout", order = 1)]
public class FixedArenaLayout : ScriptableObject
{
    /// <summary>3×3 = 9개 슬롯. 인덱스 <c>i = y*3 + x</c> (왼쪽 아래가 (0,0)).</summary>
    [SerializeField] private List<ArenaSlot> slots = new List<ArenaSlot>(9);

    /// <summary>9개 슬롯(읽기 전용). 런타임/에디터 양쪽에서 사용합니다.</summary>
    public IReadOnlyList<ArenaSlot> Slots => slots;

    /// <summary>(x,y) 좌표로 슬롯 접근. 경계를 벗어나면 null.</summary>
    public ArenaSlot GetSlot(int x, int y)
    {
        if (x < 0 || x > 2 || y < 0 || y > 2) return null;
        int idx = y * 3 + x;
        EnsureSlotCount();
        return slots[idx];
    }

    /// <summary>인덱스로 슬롯 접근. 범위를 벗어나면 null.</summary>
    public ArenaSlot GetSlot(int index)
    {
        if (index < 0 || index >= 9) return null;
        EnsureSlotCount();
        return slots[index];
    }

    private void OnEnable()
    {
        EnsureSlotCount();
    }

    private void OnValidate()
    {
        EnsureSlotCount();
    }

    /// <summary>직렬화된 슬롯 리스트 크기를 항상 9로 유지합니다.</summary>
    private void EnsureSlotCount()
    {
        if (slots == null) slots = new List<ArenaSlot>(9);
        while (slots.Count < 9) slots.Add(new ArenaSlot());
        while (slots.Count > 9) slots.RemoveAt(slots.Count - 1);
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] == null) slots[i] = new ArenaSlot();
            if (slots[i].mobs == null) slots[i].mobs = new List<MobPlacement>();
        }
    }

    /// <summary>
    /// 이 레이아웃이 <paramref name="candidate"/>를 직간접적으로 자식으로 포함하는지 검사합니다.
    /// 에디터에서 순환 참조가 생기지 않도록 새 childLayout을 지정하기 전에 호출합니다.
    /// </summary>
    public bool ContainsLayoutRecursive(FixedArenaLayout candidate)
    {
        if (candidate == null) return false;
        var visited = new HashSet<FixedArenaLayout>();
        return ContainsLayoutRecursiveInternal(this, candidate, visited);
    }

    private static bool ContainsLayoutRecursiveInternal(FixedArenaLayout root, FixedArenaLayout candidate, HashSet<FixedArenaLayout> visited)
    {
        if (root == null) return false;
        if (!visited.Add(root)) return false;
        if (root == candidate) return true;
        var list = root.slots;
        if (list == null) return false;
        for (int i = 0; i < list.Count; i++)
        {
            ArenaSlot s = list[i];
            if (s == null || s.kind != ArenaSlotKind.SubArena) continue;
            if (s.childLayout == null) continue;
            if (ContainsLayoutRecursiveInternal(s.childLayout, candidate, visited))
                return true;
        }
        return false;
    }
}
