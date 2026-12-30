using UnityEngine;

/// <summary>
/// 보호막: 적의 공격을 1회 막아줍니다.
/// 보호막이 깨진 뒤 일정 시간(기본 20초) 동안 피해를 받지 않으면 보호막이 재생성됩니다.
/// 보호막 흡수 시 <see cref="PlayerFractalHealth.OnDamageTaken"/>이 방출되지 않으므로
/// 민병대(MilitiaCore)의 무피격 보너스가 리셋되지 않습니다.
/// </summary>
public class ShieldCore : ICoreAugment
{
    private float regenDelay;
    private float noDamageTimer;
    private bool shieldUp;
    private CoreAugmentContext cachedCtx;

    private GameObject effectPrefab;
    private GameObject effectInstance;

    public bool IsShieldUp => shieldUp;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        cachedCtx = ctx;
        var data = def as ShieldDefinition;
        regenDelay = data != null ? Mathf.Max(1f, data.RegenDelaySeconds) : 20f;
        effectPrefab = data != null ? data.ShieldEffectPrefab : null;

        shieldUp = true;
        noDamageTimer = 0f;

        if (ctx.Health != null)
        {
            ctx.Health.ActivateShield();
            ctx.Health.OnShieldBroken += HandleShieldBroken;
            ctx.Health.OnDamageTaken += HandleDamageTaken;
        }

        SpawnEffect();
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        if (ctx.Health != null)
        {
            ctx.Health.DeactivateShield();
            ctx.Health.OnShieldBroken -= HandleShieldBroken;
            ctx.Health.OnDamageTaken -= HandleDamageTaken;
        }
        DestroyEffect();
        cachedCtx = null;
    }

    public void OnUpdate(CoreAugmentContext ctx)
    {
        if (shieldUp) return;

        noDamageTimer += Time.deltaTime;
        if (noDamageTimer >= regenDelay)
        {
            shieldUp = true;
            noDamageTimer = 0f;
            if (ctx.Health != null)
                ctx.Health.ActivateShield();
            SpawnEffect();
            Debug.Log("[Shield] 보호막 재생성!");
        }
    }

    private void HandleShieldBroken()
    {
        shieldUp = false;
        noDamageTimer = 0f;
        DestroyEffect();
    }

    private void HandleDamageTaken(int remainingHearts, int maxHearts)
    {
        noDamageTimer = 0f;
    }

    private void SpawnEffect()
    {
        if (effectPrefab == null || cachedCtx == null || cachedCtx.Player == null) return;
        if (effectInstance != null) return;

        // 플레이어 자식으로 부착해 위치/스케일을 자동으로 따라가게 함.
        effectInstance = Object.Instantiate(effectPrefab, cachedCtx.Player.transform);
        effectInstance.transform.localPosition = Vector3.zero;
        effectInstance.transform.localRotation = Quaternion.identity;
    }

    private void DestroyEffect()
    {
        if (effectInstance == null) return;
        Object.Destroy(effectInstance);
        effectInstance = null;
    }
}
