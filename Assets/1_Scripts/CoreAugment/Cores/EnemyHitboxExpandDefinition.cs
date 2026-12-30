using UnityEngine;

/// <summary>
/// 적 피격 판정(콜라이더) 확대 증강 데이터.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_EnemyHitboxExpand", menuName = "Game/Core Augment/Enemy Hitbox Expand")]
public class EnemyHitboxExpandDefinition : CoreAugmentDefinition
{
    [Header("히트박스 확대 파라미터")]
    [Tooltip("적 콜라이더에 곱해지는 배율. 1.5 = 1.5배 확대.")]
    [Range(1.01f, 3f)]
    [SerializeField] private float hitboxScale = 1.5f;

    public float HitboxScale => hitboxScale;
}
