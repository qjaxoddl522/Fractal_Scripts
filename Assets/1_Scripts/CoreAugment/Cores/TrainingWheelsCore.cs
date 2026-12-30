using UnityEngine;

/// <summary>
/// 보조 바퀴: N마리 처치 시 체력을 회복합니다.
/// <see cref="EnemyController.OnAnyEnemyDied"/>를 구독합니다.
/// </summary>
public class TrainingWheelsCore : ICoreAugment
{
    private int killThreshold;
    private int healAmount;
    private int currentKillCount;
    private CoreAugmentContext cachedCtx;

    public int CurrentKillCount => currentKillCount;
    public int KillThreshold => killThreshold;

    public void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def)
    {
        cachedCtx = ctx;

        var data = def as TrainingWheelsDefinition;
        killThreshold = data != null ? Mathf.Max(1, data.KillsRequired) : 5;
        healAmount = data != null ? Mathf.Max(1, data.HealAmount) : 1;
        currentKillCount = 0;

        EnemyController.OnAnyEnemyDied += HandleEnemyDied;
    }

    public void Deactivate(CoreAugmentContext ctx)
    {
        EnemyController.OnAnyEnemyDied -= HandleEnemyDied;
        cachedCtx = null;
    }

    public void OnUpdate(CoreAugmentContext ctx)
    {
    }

    private void HandleEnemyDied()
    {
        currentKillCount++;

        if (currentKillCount >= killThreshold)
        {
            currentKillCount = 0;
            if (cachedCtx?.Health != null)
            {
                cachedCtx.Health.RestoreHearts(healAmount);
                Debug.Log($"[CoreAugment:TrainingWheels] {killThreshold}킬 달성 → 체력 {healAmount} 회복");
            }
        }
    }
}
