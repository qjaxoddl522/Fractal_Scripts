using UnityEngine;

[DisallowMultipleComponent]
public class PlayerFragmentCritSettings : MonoBehaviour
{
    [Header("파편 크리티컬")]
    [Range(0f, 1f)]
    [Tooltip("파편 한 발당 크리 발생 확률")]
    [SerializeField] private float critChance = 0.12f;

    [Tooltip("크리 시 데미지에 곱할 배율(최소 2)")]
    [SerializeField] private float critDamageMultiplier = 2f;

    [Tooltip("크리 파편 색(페이드아웃 기준색으로도 사용)")]
    [SerializeField] private Color critVisualTint = new Color(1f, 0.22f, 0.18f, 1f);

    public float CritChance => critChance;
    public float CritDamageMultiplier => critDamageMultiplier;

    public void AddCritChance(float amount)
    {
        critChance = Mathf.Clamp01(critChance + amount);
    }

    public void AddCritDamageMultiplier(float amount)
    {
        critDamageMultiplier += amount;
    }

    public void ApplyIfCritical(PlayerWaveBullet bullet)
    {
        if (bullet == null || !isActiveAndEnabled) return;
        if (critChance <= 0f || critDamageMultiplier <= 1f) return;
        if (Random.value > critChance) return;

        bullet.ApplyCriticalStrike(critDamageMultiplier, critVisualTint);
    }
}