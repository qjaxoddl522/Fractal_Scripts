using UnityEngine;

/// <summary>
/// 잠식 증강 데이터.
/// 플레이어가 적과 같은 깊이에 체류하면 적이 받는 피해 배율이 점진적으로 상승합니다.
/// </summary>
[CreateAssetMenu(fileName = "CoreAugment_Encroachment", menuName = "Game/Core Augment/Encroachment")]
public class EncroachmentDefinition : CoreAugmentDefinition
{
    [Header("잠식 파라미터")]
    [Tooltip("적이 받는 최대 피해 배율 (예: 2.5 = 250% 데미지).")]
    [SerializeField] private float maxDamageMultiplier = 2.5f;

    [Tooltip("최대 배율에 도달하기까지 같은 깊이에 체류해야 하는 시간(초).")]
    [SerializeField] private float rampUpSeconds = 4f;

    [Tooltip("최대 잠식도에서 0까지 떨어지는 데 걸리는 시간(초). 다른 깊이로 이탈한 시점부터 측정.")]
    [SerializeField] private float rampDownSeconds = 2f;

    [Tooltip("잠식 활성 시 적 스프라이트가 점진적으로 띠게 될 색(시각 표현 전용).")]
    [SerializeField] private Color visualColor = new Color(1f, 0.2f, 0.2f, 1f);

    [Tooltip("색조 적용 강도(0~1). 1이면 visualColor 그대로 곱하고, 0.5면 흰색-tint 중간만큼만 입힘. 색지 느낌을 위해 1보다 작게 권장.")]
    [Range(0f, 1f)]
    [SerializeField] private float tintStrength = 0.5f;

    [Tooltip("잠식 활성 시 적 위에 재생될 이펙트 프리팹. 잠식 정도(t)에 따라 스케일 0~1")]
    [SerializeField] private GameObject encroachEffectPrefab;

    [Tooltip("이펙트 프리팹 자체의 기본 스케일 보정. 자동 측정한 적 스프라이트 크기와 EnemyController의 보정값에 함께 곱해진다.")]
    [SerializeField] private float effectScaleMultiplier = 1f;

    public float MaxDamageMultiplier => maxDamageMultiplier;
    public float RampUpSeconds => rampUpSeconds;
    public float RampDownSeconds => rampDownSeconds;
    public Color VisualColor => visualColor;
    public float TintStrength => tintStrength;
    public GameObject EncroachEffectPrefab => encroachEffectPrefab;
    public float EffectScaleMultiplier => effectScaleMultiplier;
}
