using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 GameObject에 부착. 보스 처치 후 선택된 핵심 증강의 런타임 로직을 위임합니다.
/// 복수의 증강을 동시에 활성화할 수 있으며(예: 1스테이지 + 2스테이지 핵심 증강),
/// <see cref="AugmentManager"/>가 <see cref="ActivateAugment"/>를 호출하면
/// 해당 <see cref="CoreAugmentType"/>에 매핑된 <see cref="ICoreAugment"/>를 인스턴스화하여 매 프레임 갱신합니다.
/// </summary>
[DisallowMultipleComponent]
public class CoreAugmentRunner : MonoBehaviour
{
    private struct ActiveEntry
    {
        public ICoreAugment Augment;
        public CoreAugmentDefinition Def;
    }

    private readonly List<ActiveEntry> activeEntries = new List<ActiveEntry>();
    private CoreAugmentContext ctx;

    /// <summary>가장 최근에 활성화된 증강 타입. 하위 호환용.</summary>
    public CoreAugmentType? ActiveType { get; private set; }

    /// <summary>가장 최근에 활성화된 핵심 증강 정의. null이면 미선택.</summary>
    public CoreAugmentDefinition ActiveDefinition { get; private set; }

    private void Awake()
    {
        ctx = new CoreAugmentContext
        {
            Player = GetComponent<PlayerController>(),
            Health = GetComponent<PlayerFractalHealth>(),
            PlayerScaler = GetComponent<FractalScaler>(),
            Grid = FindFirstObjectByType<GridManager>()
        };
    }

    /// <summary>핵심 증강을 활성화합니다. 기존 증강을 유지한 채 추가됩니다.</summary>
    public void ActivateAugment(CoreAugmentDefinition def)
    {
        if (def == null) return;

        ActiveDefinition = def;
        ActiveType = def.Type;

        ICoreAugment augment = CreateCoreAugment(def.Type);
        augment.Activate(ctx, def);
        activeEntries.Add(new ActiveEntry { Augment = augment, Def = def });

        Debug.Log($"[CoreAugment] 활성화: {def.DisplayLabel} ({def.Type})");
    }

    /// <summary>모든 활성 증강을 해제합니다.</summary>
    public void DeactivateCurrent()
    {
        for (int i = activeEntries.Count - 1; i >= 0; i--)
            activeEntries[i].Augment.Deactivate(ctx);
        activeEntries.Clear();
        ActiveDefinition = null;
        ActiveType = null;
    }

    public bool HasAugment(CoreAugmentType type)
    {
        for (int i = 0; i < activeEntries.Count; i++)
            if (activeEntries[i].Def.Type == type) return true;
        return false;
    }

    public int ActiveCount => activeEntries.Count;

    public CoreAugmentDefinition GetActiveDefinitionAt(int index)
    {
        if (index < 0 || index >= activeEntries.Count) return null;
        return activeEntries[index].Def;
    }

    private void Update()
    {
        for (int i = 0; i < activeEntries.Count; i++)
            activeEntries[i].Augment.OnUpdate(ctx);
    }

    private static ICoreAugment CreateCoreAugment(CoreAugmentType type)
    {
        switch (type)
        {
            case CoreAugmentType.Encroachment:      return new EncroachmentCore();
            case CoreAugmentType.Sniper:             return new SniperCore();
            case CoreAugmentType.TrainingWheels:     return new TrainingWheelsCore();
            case CoreAugmentType.Militia:            return new MilitiaCore();
            case CoreAugmentType.PlayerHitboxShrink: return new PlayerHitboxShrinkCore();
            case CoreAugmentType.EnemyHitboxExpand:  return new EnemyHitboxExpandCore();
            case CoreAugmentType.FullHpDamageBoost:  return new FullHpDamageBoostCore();
            case CoreAugmentType.Shield:             return new ShieldCore();
            default:
                Debug.LogWarning($"[CoreAugment] 알 수 없는 타입: {type}");
                return new MilitiaCore();
        }
    }
}
