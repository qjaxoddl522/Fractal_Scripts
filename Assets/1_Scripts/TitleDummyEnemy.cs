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
    [Tooltip("파괴 시 스폰할 이펙트 프리팹(없으면 생략)")]
    [SerializeField] private GameObject destroyEffectPrefab;

    [Tooltip("체크 시 이펙트 스케일에 FractalScaler의 현재 배율을 곱함")]
    [SerializeField] private bool scaleEffectByFractal = true;

    /// <summary>
    /// 처치되었을 때 호출. 구독 해제는 수신 쪽에서 처리(OnDestroy 등).
    /// TitleScreenController 등이 타이틀 흐름(다음 단계 UI)에 연결할 때 사용.
    /// </summary>
    public event System.Action<TitleDummyEnemy> OnDefeated;

    private FractalScaler fractalScaler;
    private bool defeated = false;

    private void Awake()
    {
        fractalScaler = GetComponent<FractalScaler>();

        // 전투용 EnemyController는 제거(타이틀에서는 불필요, PlayerWaveBullet.TakeDamage 경로만 사용)
        // (GridManager 미할당·DamageFloatingText/FractalScaler 참조로 인한 NRE 방지)
        EnemyController controller = GetComponent<EnemyController>();
        if (controller != null) Destroy(controller);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (defeated) return;
        if (other.GetComponent<PlayerWaveBullet>() == null) return;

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
}
