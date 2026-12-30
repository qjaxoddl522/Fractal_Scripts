using UnityEngine;

/// <summary>
/// 플레이어 피격 판정(콜라이더) 축소 증강 데이터.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_PlayerHitboxShrink", menuName = "Game/Core Augment/Player Hitbox Shrink")]
public class PlayerHitboxShrinkDefinition : CoreAugmentDefinition
{
    [Header("히트박스 축소 파라미터")]
    [Tooltip("플레이어 콜라이더에 곱해지는 배율. 0.5 = 반으로 축소.")]
    [Range(0.1f, 0.99f)]
    [SerializeField] private float hitboxScale = 0.5f;

    public float HitboxScale => hitboxScale;
}
