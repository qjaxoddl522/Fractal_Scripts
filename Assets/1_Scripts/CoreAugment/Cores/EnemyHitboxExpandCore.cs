using UnityEngine;

/// <summary>
/// 적 피격 판정 확대: 모든 적의 콜라이더를 키워 플레이어 공격이 더 잘 맞게 합니다.
/// 활성화 시 기존 적에도 즉시 적용되며, 이후 스폰되는 적에게도 자동 적용됩니다.
/// </summary>
public class EnemyHitboxExpandCore : ICoreAugment
{
    private float appliedScale;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        var data = def as EnemyHitboxExpandDefinition;
        appliedScale = data != null ? data.HitboxScale : 1.5f;

        EnemyController.GlobalHitboxScaleMultiplier = appliedScale;
        EnemyController.RefreshAllHitboxScales();
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        EnemyController.GlobalHitboxScaleMultiplier = 1f;
        EnemyController.RefreshAllHitboxScales();
    }

    public void OnUpdate(CoreAugmentContext ctx) { }
}
