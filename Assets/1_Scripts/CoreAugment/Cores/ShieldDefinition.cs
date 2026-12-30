using UnityEngine;

/// <summary>
/// 보호막 증강 데이터.
/// 적의 공격을 1회 막아주는 보호막을 부여합니다.
/// 20초간 피해를 받지 않으면 보호막이 재생성됩니다.
/// 보호막으로 피격을 흡수해도 민병대 등 "피격 시 리셋" 효과가 발동하지 않습니다.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_Shield", menuName = "Game/Core Augment/Shield")]
public class ShieldDefinition : CoreAugmentDefinition
{
    [Header("보호막 파라미터")]
    [Tooltip("보호막이 깨진 후 재생성까지 필요한 무피격 시간(초).")]
    [Min(1f)]
    [SerializeField] private float regenDelaySeconds = 20f;

    [Tooltip("보호막이 활성 상태일 때 플레이어 자식으로 표시될 이펙트 프리팹. null이면 이펙트 없음.")]
    [SerializeField] private GameObject shieldEffectPrefab;

    public float RegenDelaySeconds => regenDelaySeconds;
    public GameObject ShieldEffectPrefab => shieldEffectPrefab;
}
