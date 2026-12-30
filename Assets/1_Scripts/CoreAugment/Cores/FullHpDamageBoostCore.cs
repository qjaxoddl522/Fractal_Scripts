using UnityEngine;

/// <summary>
/// 체력 만땅 공격력 증가: 현재 체력이 최대일 때 파동 탄 데미지가 증가합니다.
/// 체력이 줄면 보너스가 사라지고, 다시 꽉 차면 복구됩니다.
/// </summary>
public class FullHpDamageBoostCore : ICoreAugment
{
    private int damageBonus;
    private bool isBoosted;
    private CoreAugmentContext cachedCtx;

    public bool IsBoosted => isBoosted;
    public int DamageBonus => damageBonus;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        cachedCtx = ctx;
        var data = def as FullHpDamageBoostDefinition;
        damageBonus = data != null ? Mathf.Max(1, data.DamageBonus) : 5;
        isBoosted = false;

        if (ctx.Health != null)
        {
            ctx.Health.OnHeartsChanged += HandleHeartsChanged;
            if (ctx.Health.CurrentHearts >= ctx.Health.MaxHearts)
                ApplyBoost();
        }
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (ctx.Health != null)
            ctx.Health.OnHeartsChanged -= HandleHeartsChanged;
        if (isBoosted)
            RemoveBoost();
        cachedCtx = null;
    }

    public void OnUpdate(CoreAugmentContext ctx) { }

    private void HandleHeartsChanged(int current, int max)
    {
        if (current >= max && !isBoosted)
            ApplyBoost();
        else if (current < max && isBoosted)
            RemoveBoost();
    }

    private void ApplyBoost()
    {
        if (cachedCtx?.Player == null) return;
        cachedCtx.Player.AddWaveBulletDamage(damageBonus);
        isBoosted = true;
    }

    private void RemoveBoost()
    {
        if (cachedCtx?.Player == null) return;
        cachedCtx.Player.AddWaveBulletDamage(-damageBonus);
        isBoosted = false;
    }
}
