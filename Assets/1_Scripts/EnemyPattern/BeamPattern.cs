using System.Collections;
using UnityEngine;

/// <summary>
/// Beam 프리팹을 인스턴스화해 경고→타격 시퀀스를 실행시키는 적 패턴.
/// 빔의 회전은 Z축 오일러각(도)으로 계산되며, 0도 = +X 방향으로 뻗어나감.
/// </summary>
[System.Serializable]
public class BeamPattern : IEnemyPattern
{
    public enum AimMode { FixedAngle, AimAtPlayer }

    [Header("Beam Settings")]
    [Tooltip("Beam 컴포넌트가 루트에 붙은 프리팹")]
    [SerializeField] private GameObject beamPrefab;
    [Tooltip("빔 길이 (Beam.Initialize로 전달)")]
    [SerializeField] private float beamLength = 30f;

    [Header("Aim Settings")]
    [SerializeField] private AimMode aimMode = AimMode.AimAtPlayer;
    [Tooltip("FixedAngle일 때 빔 발사 각도(도). 0 = +X, 90 = +Y")]
    [SerializeField] private float fixedAngle = 0f;

    [Header("Burst Settings")]
    [Tooltip("한 번의 패턴 실행에서 순차적으로 발사되는 빔 세트 수")]
    [SerializeField] private int burstCount = 1;
    [Tooltip("각 세트 사이 대기 시간(초)")]
    [SerializeField] private float fireRate = 1.5f;

    [Header("Spread Settings")]
    [Tooltip("한 세트에서 동시에 발사되는 빔 개수")]
    [SerializeField] private int spreadCount = 1;
    [Tooltip("스프레드 전체 각도 범위(도)")]
    [SerializeField] private float spreadAngle = 0f;

    [Header("Sound")]
    [Tooltip("빔 세트 발사 시 재생할 SFX (None 계열이면 재생하지 않음)")]
    [SerializeField] private SoundManager.SFX fireSfx = SoundManager.SFX.EnemyBeam;

    [Header("Prefab Tuning Override (Optional)")]
    [Tooltip("true면 아래 값들로 프리팹의 내부 튜닝을 덮어씀. false면 프리팹 기본값 사용.\n" +
             "하나의 Beam 프리팹을 공유하면서 적마다 두께/타이밍을 달리하고 싶을 때 사용.")]
    [SerializeField] private bool overridePrefabTuning = false;

    [Tooltip("레이저 두께(Indicator/Attack Y 스케일)")]
    [SerializeField] private float thickness = 1f;
    [Tooltip("EdgeCircle 크기 배율 (thickness * 이 값)")]
    [SerializeField] private float edgeCircleScaleMultiplier = 1.5f;
    [Tooltip("경고 표시 유지 시간(초)")]
    [SerializeField] private float warnDuration = 1.5f;
    [Tooltip("공격 활성 시간(초). 왕복+소멸 포함")]
    [SerializeField] private float attackDuration = 0.3f;
    [Tooltip("공격 시작 시 0→length로 뻗어나가는 시간(초). 0이면 즉시")]
    [SerializeField] private float launchDuration = 0.08f;
    [Tooltip("공격 중 Y 스케일 왕복 진폭")]
    [SerializeField] private float pulseAmplitude = 0.15f;
    [Tooltip("공격 중 Y 스케일 왕복 주파수(Hz)")]
    [SerializeField] private float pulseFrequency = 8f;
    [Tooltip("공격 종료 시 Y 스케일이 0이 될 때까지 걸리는 시간(초, attackDuration 내)")]
    [SerializeField] private float fadeOutDuration = 0.1f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        if (beamPrefab == null)
        {
            Debug.LogWarning("[BeamPattern] beamPrefab이 비어 있습니다. 인스펙터에서 Beam 프리팹을 할당하세요.");
            yield break;
        }
        if (ctx == null || ctx.Owner == null) yield break;

        for (int i = 0; i < burstCount; i++)
        {
            float baseAngle;
            if (aimMode == AimMode.AimAtPlayer && ctx.Player != null)
            {
                Vector2 diff = (Vector2)(ctx.Player.position - ctx.Owner.position);
                baseAngle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            }
            else
            {
                baseAngle = fixedAngle;
            }

            float startAngle = baseAngle - (spreadAngle / 2f);
            float angleStep = spreadCount > 1 ? spreadAngle / (spreadCount - 1) : 0f;

            SoundManager.soundManager?.PlaySFX(fireSfx);

            for (int j = 0; j < spreadCount; j++)
            {
                float currentAngle = startAngle + angleStep * j;
                Quaternion rot = Quaternion.Euler(0f, 0f, currentAngle);

                GameObject beamObj = UnityEngine.Object.Instantiate(beamPrefab, ctx.Owner);
                beamObj.transform.localPosition = Vector3.zero;
                // 겨냥 각도는 월드 기준으로 계산했으므로 rotation(world)에 대입 (Owner가 회전해도 안전)
                beamObj.transform.rotation = rot;

                // 🌟 몹 사망 시 일괄 제거 대상으로 등록 (Owner 파괴 시 자식도 함께 정리됨)
                ctx.Track(beamObj);

                Beam beam = beamObj.GetComponent<Beam>();
                if (beam != null)
                {
                    if (overridePrefabTuning)
                    {
                        beam.ApplySettings(
                            thickness,
                            edgeCircleScaleMultiplier,
                            warnDuration,
                            attackDuration,
                            launchDuration,
                            pulseAmplitude,
                            pulseFrequency,
                            fadeOutDuration);
                    }
                    // 잡몹 빔은 BeamPattern.fireSfx(EnemyBeam)로 자체 사운드를 이미 재생하므로
                    // Beam 프리팹에 묶인 보스용 차지/발사/종료 SFX가 중첩 재생되지 않도록 모두 끈다.
                    beam.SuppressSfx();
                    beam.Initialize(beamLength);
                }
                else
                {
                    Debug.LogWarning("[BeamPattern] 프리팹 루트에 Beam 컴포넌트가 없습니다. 빔이 동작하지 않습니다.", beamObj);
                }
            }

            yield return new WaitForSeconds(fireRate);
        }
    }
}
