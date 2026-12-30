using UnityEngine;

/// <summary>
/// 스나이퍼: 카다이프(파편) 수와 발사 각도를 크게 줄이는 대신 공격력을 대폭 상승시킵니다.
/// 활성화 즉시 PlayerController의 수치를 변경하며, 이후 OnUpdate는 비어 있습니다.
/// </summary>
public class SniperCore : ICoreAugment
{
    private float originalSpreadAngle;
    private int appliedDamageBonus;
    private int appliedDivisor;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        if (ctx.Player == null) return;

        var data = def as SniperDefinition;
        int divisor = data != null ? Mathf.Max(1, data.BulletDivisor) : 3;
        float targetAngle = data != null ? Mathf.Max(5f, data.SpreadAngle) : 30f;
        int damageBonus = data != null ? data.DamageBonus : 10;

        originalSpreadAngle = ctx.Player.WaveSpreadAngle;
        appliedDamageBonus = damageBonus;
        appliedDivisor = divisor;

        ctx.Player.SetWaveBulletCountDivisor(divisor);
        ctx.Player.SetWaveSpreadAngle(targetAngle);
        ctx.Player.AddWaveBulletDamage(damageBonus);

        Debug.Log($"[CoreAugment:Sniper] 카다이프 1/{divisor}, " +
                  $"각도 {originalSpreadAngle}->{targetAngle}, 공격력 +{damageBonus}");
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (ctx.Player == null) return;
        if (appliedDivisor != 0)
        {
            ctx.Player.SetWaveBulletCountDivisor(1);
            appliedDivisor = 0;
        }
        ctx.Player.SetWaveSpreadAngle(originalSpreadAngle);
        if (appliedDamageBonus != 0)
        {
            ctx.Player.AddWaveBulletDamage(-appliedDamageBonus);
            appliedDamageBonus = 0;
        }
    }

    public void OnUpdate(CoreAugmentContext ctx)
    {
    }
}
