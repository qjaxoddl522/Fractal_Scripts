using UnityEngine;

/// <summary>
/// 민병대 증강 데이터.
/// 피해를 입지 않으면 이동 속도가 점진적으로 증가합니다. 피격 시 리셋.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_Militia", menuName = "Game/Core Augment/Militia")]
public class MilitiaDefinition : CoreAugmentDefinition
{
    [Header("민병대 파라미터")]
    [Tooltip("최대 이동속도 보너스.")]
    [SerializeField] private float maxSpeedBonus = 10f;

    [Tooltip("최대 보너스에 도달하기까지 걸리는 시간(초).")]
    [SerializeField] private float rampUpSeconds = 15f;

    public float MaxSpeedBonus => maxSpeedBonus;
    public float RampUpSeconds => rampUpSeconds;
}
