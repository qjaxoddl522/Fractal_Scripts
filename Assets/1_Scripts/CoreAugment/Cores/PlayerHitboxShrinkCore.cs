using UnityEngine;

/// <summary>
/// 플레이어 피격 판정 축소: 콜라이더 크기를 줄여 적 공격을 더 쉽게 회피할 수 있게 합니다.
/// </summary>
public class PlayerHitboxShrinkCore : ICoreAugment
{
    private float appliedScale;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        var data = def as PlayerHitboxShrinkDefinition;
        appliedScale = data != null ? data.HitboxScale : 0.5f;

        if (ctx.Health != null)
            ctx.Health.SetHitboxScale(appliedScale);
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (ctx.Health != null)
            ctx.Health.ResetHitboxScale();
    }

    public void OnUpdate(CoreAugmentContext ctx) { }
}
