using UnityEngine;

/// <summary>
/// 타이틀 전용 더미 적. 전투 AI(EnemyController) 없이 파괴되기만 함.
/// Awake에서 EnemyController를 제거해 그리드/스폰 등 런타임 의존성을 끊는다.
///
/// 사용 요약:
///  - PlayerWaveBullet 맞으면 파괴 이펙트를 띄우고 OnDefeated를 호출한 뒤 Destroy.
///  - 이펙트 프리팹은 옵션으로 FractalScaler 배율에 맞춰 스케일.
///  - Tag는 "Enemy"로 두면 PlayerWaveBullet 등이 충돌 대상으로 인식하기 쉽다.
/// </summary>
[RequireComponent(typeof(FractalScaler))]
public class TitleDummyEnemy : MonoBehaviour
{
    [Header("Stats")]
    [Tooltip("PlayerWaveBullet 한 번 맞을 때마다 감소. 0이 되면 파괴 · OnDefeated")]
    [SerializeField] [Min(1)] private int maxHp = 3;

    [Tooltip("파괴 시 스폰할 이펙트 프리팹(없으면 생략)")]
    [SerializeField] private GameObject destroyEffectPrefab;

    [Tooltip("체크 시 이펙트 스케일에 FractalScaler의 현재 배율을 곱함")]
    [SerializeField] private bool scaleEffectByFractal = true;

    [Header("Damage Floating Text (인게임 적과 동일)")]
    [SerializeField] private DamageFloatingText damageTextPrefab;
    [SerializeField] private float textOffsetXMin = -0.2f;
    [SerializeField] private float textOffsetXMax = 0.2f;
    [SerializeField] private float textOffsetYMin = 0.0f;
    [SerializeField] private float textOffsetYMax = 0.3f;

    /// <summary>
    /// 처치되었을 때 호출. 구독 해제는 수신 쪽에서 처리(OnDestroy 등).
    /// TitleScreenController 등이 타이틀 흐름(다음 단계 UI)에 연결할 때 사용.
    /// </summary>
    public event System.Action<TitleDummyEnemy> OnDefeated;

    public int CurrentHp { get; private set; }
    public int MaxHp => maxHp;

    private FractalScaler fractalScaler;
    private GridManager gridManager;
    private bool defeated = false;

    private void Awake()
    {
        fractalScaler = GetComponent<FractalScaler>();
        CurrentHp = maxHp;
        gridManager = FindFirstObjectByType<GridManager>();

        // 전투용 EnemyController는 제거(타이틀에서는 불필요, PlayerWaveBullet.TakeDamage 경로만 사용)
        // (GridManager는 타이틀 씬에도 있으므로 데미지 텍스트용으로만 캐시)
        EnemyController controller = GetComponent<EnemyController>();
        if (controller != null) Destroy(controller);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (defeated) return;
        PlayerWaveBullet bullet = other.GetComponent<PlayerWaveBullet>();
        if (bullet == null) return;

        int dmg = bullet.DamageAmount;
        SpawnDamageFloatingText(dmg);

        CurrentHp -= dmg;
        if (CurrentHp > 0) return;

        defeated = true;
        OnDefeated?.Invoke(this);

        if (destroyEffectPrefab != null)
        {
            GameObject fx = Instantiate(destroyEffectPrefab, transform.position, Quaternion.identity);
            if (scaleEffectByFractal && fractalScaler != null)
            {
                fx.transform.localScale *= fractalScaler.CurrentMultiplier;
            }
        }

        Destroy(gameObject);
    }

    private void SpawnDamageFloatingText(int damage)
    {
        if (damageTextPrefab == null) return;

        float textScale = DamageFloatingText.GetDamageTextDisplayScale(
            fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f);
        Vector3 scaledOffset = new Vector3(
            Random.Range(textOffsetXMin, textOffsetXMax) * textScale,
            Random.Range(textOffsetYMin, textOffsetYMax) * textScale,
            0f
        );
        DamageFloatingText floatingText = Instantiate(damageTextPrefab, transform.position + scaledOffset, Quaternion.identity);
        floatingText.Initialize(damage, gridManager, textScale);
    }
}
