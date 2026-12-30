using UnityEngine;

/// <summary>
/// 스나이퍼 증강 데이터.
/// 카다이프 수와 발사 각도를 크게 줄이는 대신 공격력을 대폭 상승시킵니다.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_Sniper", menuName = "Game/Core Augment/Sniper")]
public class SniperDefinition : CoreAugmentDefinition
{
    [Header("스나이퍼 파라미터")]
    [Tooltip("현재 카다이프(파편) 수를 이 값으로 나눈다. 예: 3이면 1/3로 줄어듦. 활성 중 파편 증강을 먹으면 같이 늘어남.")]
    [SerializeField] private int bulletDivisor = 3;

    [Tooltip("변경 후 발사 각도(도). 좁을수록 정밀 사격.")]
    [SerializeField] private float spreadAngle = 30f;

    [Tooltip("추가 공격력 보너스.")]
    [SerializeField] private int damageBonus = 10;

    public int BulletDivisor => bulletDivisor;
    public float SpreadAngle => spreadAngle;
    public int DamageBonus => damageBonus;
}
