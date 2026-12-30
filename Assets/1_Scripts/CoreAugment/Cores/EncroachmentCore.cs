using UnityEngine;

/// <summary>
/// 잠식: 각 적이 플레이어와 같은 깊이(depth)에 있으면 해당 적의 잠식도가 상승하고,
/// 다른 깊이이면 하락합니다. 잠식도에 비례해 해당 적이 받는 피해 배율이 상승합니다.
/// </summary>
public class EncroachmentCore : ICoreAugment
{
    private float maxMultiplier;
    private float rampUpSeconds;
    private float rampDownSeconds;
    private Color visualColor = new Color(1f, 0.2f, 0.2f, 1f);
    private float tintStrength = 0.5f;
    private GameObject effectPrefab;
    private float effectScaleMultiplier = 1f;

    private CoreAugmentContext cachedCtx;

    /// <summary>설정된 최대 피해 배율.</summary>
    public float MaxMultiplier => maxMultiplier;

    /// <summary>최대 배율까지 걸리는 시간(초).</summary>
    public float RampUpSeconds => rampUpSeconds;

    /// <summary>최대 잠식도에서 0까지 떨어지는 데 걸리는 시간(초).</summary>
    public float RampDownSeconds => rampDownSeconds;

    /// <summary>
    /// EnemyController가 매 프레임 잠식도를 감소시킬 때 곱하는 비율.
    /// rampUpSeconds 기준으로 정규화: 1초 동안 (rampUpSeconds / rampDownSeconds) 만큼 timer가 줄어듦.
    /// </summary>
    public float DecayRate => rampDownSeconds > 0f ? rampUpSeconds / rampDownSeconds : 0f;

    /// <summary>적 스프라이트가 띠게 될 시각 표현 색(EncroachmentDefinition에서 주입).</summary>
    public Color VisualColor => visualColor;

    /// <summary>색조 적용 강도(0~1). 곱셈 필터로 적용되며, 1이면 visualColor 그대로, 0.5면 흰색-tint 중간만큼만 입힘.</summary>
    public float TintStrength => tintStrength;

    /// <summary>잠식 이펙트 프리팹(EncroachmentDefinition에서 주입). null이면 이펙트 없음.</summary>
    public GameObject EffectPrefab => effectPrefab;

    /// <summary>이펙트 프리팹 자체의 기본 스케일 보정값(EncroachmentDefinition에서 주입).</summary>
    public float EffectScaleMultiplier => effectScaleMultiplier;

    /// <summary>
    /// 외부(EnemyController 등)에서 잠식 설정을 조회할 수 있는 전역 인스턴스.
    /// CoreAugmentRunner가 EncroachmentCore를 활성화하면 자동으로 설정됩니다.
    /// </summary>
    public static EncroachmentCore Active { get; private set; }

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        var data = def as EncroachmentDefinition;
        maxMultiplier = data != null ? Mathf.Max(1f, data.MaxDamageMultiplier) : 2.5f;
        rampUpSeconds = data != null ? Mathf.Max(0.1f, data.RampUpSeconds) : 4f;
        rampDownSeconds = data != null ? Mathf.Max(0.1f, data.RampDownSeconds) : 2f;
        if (data != null)
        {
            visualColor = data.VisualColor;
            tintStrength = Mathf.Clamp01(data.TintStrength);
            effectPrefab = data.EncroachEffectPrefab;
            effectScaleMultiplier = Mathf.Max(0f, data.EffectScaleMultiplier);
        }
        cachedCtx = ctx;
        Active = this;
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (Active == this) Active = null;
    }

    public void OnUpdate(CoreAugmentContext ctx)
    {
        cachedCtx = ctx;
    }

    /// <summary>플레이어의 현재 깊이를 반환합니다. EnemyController에서 개별 비교용.</summary>
    public int GetPlayerDepth()
    {
        if (cachedCtx.Grid == null || cachedCtx.Player == null) return -1;
        CellData cell = cachedCtx.Grid.GetCellAtPosition(cachedCtx.Player.transform.position);
        return cell != null ? cell.Depth : -1;
    }

    /// <summary>개별 적의 잠식 배율을 정수 데미지에 적용하여 반환합니다.</summary>
    public int ApplyTo(int baseDamage, float enemyEncroachTimer)
    {
        float t = Mathf.Clamp01(enemyEncroachTimer / rampUpSeconds);
        float multiplier = Mathf.Lerp(1f, maxMultiplier, t);
        return Mathf.Max(1, Mathf.RoundToInt(baseDamage * multiplier));
    }
}
