using UnityEngine;

/// <summary>
/// 보조 바퀴 증강 데이터.
/// N마리 처치 시 체력을 회복합니다.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_TrainingWheels", menuName = "Game/Core Augment/Training Wheels")]
public class TrainingWheelsDefinition : CoreAugmentDefinition
{
    [Header("보조 바퀴 파라미터")]
    [Tooltip("체력 회복까지 필요한 적 처치 수.")]
    [SerializeField] private int killsRequired = 5;

    [Tooltip("조건 달성 시 회복하는 체력량.")]
    [SerializeField] private int healAmount = 1;

    public int KillsRequired => killsRequired;
    public int HealAmount => healAmount;
}
