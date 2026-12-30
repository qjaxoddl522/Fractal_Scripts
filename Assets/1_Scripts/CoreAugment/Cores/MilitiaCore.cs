using System;
using UnityEngine;

/// <summary>
/// 민병대: 피해를 입지 않으면 이동 속도가 점진적으로 증가합니다.
/// 피격 시 보너스가 즉시 0으로 리셋됩니다.
/// </summary>
public class MilitiaCore : ICoreAugment
{
    private float maxSpeedBonus;
    private float rampUpSeconds;
    private float noDamageTimer;
    private float currentBonus;
    private CoreAugmentContext cachedCtx;

    public float CurrentBonus => currentBonus;
    public float MaxBonus => maxSpeedBonus;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        cachedCtx = ctx;

        var data = def as MilitiaDefinition;
        maxSpeedBonus = data != null ? Mathf.Max(0f, data.MaxSpeedBonus) : 10f;
        rampUpSeconds = data != null ? Mathf.Max(0.1f, data.RampUpSeconds) : 15f;
        noDamageTimer = 0f;
        currentBonus = 0f;

        if (ctx.Health != null)
            ctx.Health.OnDamageTaken += HandleDamageTaken;
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (ctx.Health != null)
            ctx.Health.OnDamageTaken -= HandleDamageTaken;

        if (currentBonus > 0f && ctx.Player != null)
            ctx.Player.AddMoveSpeed(-currentBonus);

        currentBonus = 0f;
        cachedCtx = null;
    }

    public void OnUpdate(CoreAugmentContext ctx)
    {
        if (ctx.Player == null) return;

        noDamageTimer += Time.deltaTime;
        float t = Mathf.Clamp01(noDamageTimer / rampUpSeconds);
        float targetBonus = Mathf.Lerp(0f, maxSpeedBonus, t);

        float delta = targetBonus - currentBonus;
        if (Mathf.Abs(delta) > 0.001f)
        {
            ctx.Player.AddMoveSpeed(delta);
            currentBonus = targetBonus;
        }
    }

    private void HandleDamageTaken(int remainingHearts, int maxHearts)
    {
        if (cachedCtx?.Player == null) return;

        if (currentBonus > 0f)
        {
            cachedCtx.Player.AddMoveSpeed(-currentBonus);
            currentBonus = 0f;
        }
        noDamageTimer = 0f;
    }
}
