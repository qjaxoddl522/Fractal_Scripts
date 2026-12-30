using UnityEngine;

/// <summary>
/// 체력 만땅 시 공격력 증가 증강 데이터.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_FullHpDamageBoost", menuName = "Game/Core Augment/Full HP Damage Boost")]
public class FullHpDamageBoostDefinition : CoreAugmentDefinition
{
    [Header("만땅 공격력 파라미터")]
    [Tooltip("체력이 꽉 차 있을 때 추가되는 공격력 보너스.")]
    [Min(1)]
    [SerializeField] private int damageBonus = 5;

    public int DamageBonus => damageBonus;
}
