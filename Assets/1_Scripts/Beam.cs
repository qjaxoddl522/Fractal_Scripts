using System.Collections;
using UnityEngine;

/// <summary>
/// Indicator(경고)를 Y축 스케일로 서서히 줄이고, 0이 되는 순간 Attack(타격)을 활성화하는 빔 오브젝트.
/// Indicator와 Attack은 Beam의 자식으로 존재해야 함.
/// </summary>
public class Beam : MonoBehaviour
{
    [Header("Child References")]
    [Tooltip("경고 표시용 자식. Y 스케일이 warnDuration 동안 0으로 줄어듦")]
    [SerializeField] private Transform indicator;

    [Tooltip("실제 타격 자식. Indicator 축소가 끝나는 순간 활성화됨")]
    [SerializeField] private GameObject attack;

    [Tooltip("Attack 끝부분 장식용 원. 프리팹 상 localPosition.x를 단위 길이 빔의 끝(중앙 pivot이면 0.5, 왼쪽 pivot이면 1)에 맞춰두면 length에 비례해 자동으로 끝에 붙음")]
    [SerializeField] private Transform edgeCircle;

    [Tooltip("Indicator 끝부분 장식용 원. 경고 중 Indicator와 함께 스케일이 0으로 줄어듦")]
    [SerializeField] private Transform indicatorEdgeCircle;

    [Header("Laser Look")]
    [Tooltip("레이저 두께. Indicator/Attack의 Y 스케일에 적용되고, EdgeCircle 스케일의 기준값이 됨")]
    [SerializeField] private float thickness = 1f;

    [Tooltip("EdgeCircle 크기 배율. 프리팹에 저장된 EdgeCircle의 localScale이 1배 기준이 되며, 여기에 thickness * 이 값이 곱해짐 (기본 1.5 = 공격 대비 1.5배)")]
    [SerializeField] private float edgeCircleScaleMultiplier = 1.5f;

    [Header("Timing")]
    [Tooltip("Indicator Y 스케일이 0이 될 때까지 걸리는 경고 시간")]
    [SerializeField] private float warnDuration = 1.5f;

    [Tooltip("Attack이 활성화된 상태로 유지되는 시간 (왕복 + 소멸 모두 포함)")]
    [SerializeField] private float attackDuration = 0.3f;

    [Header("Attack Animation")]
    [Tooltip("Indicator 종료 직후 Attack의 X가 0에서 length까지 빠르게 뻗어나가는 시간 (0이면 즉시 전장 등장)")]
    [SerializeField] private float launchDuration = 0.08f;

    [Tooltip("공격 중 Y 스케일 왕복 진폭 (기본 Y 스케일에 더해지는 크기)")]
    [SerializeField] private float pulseAmplitude = 0.15f;

    [Tooltip("공격 중 Y 스케일 왕복 주파수 (Hz)")]
    [SerializeField] private float pulseFrequency = 8f;

    [Tooltip("공격 종료 시 Y 스케일이 0이 될 때까지 걸리는 시간 (attackDuration 내에서 소비됨)")]
    [SerializeField] private float fadeOutDuration = 0.1f;

    // 프리팹 상 EdgeCircle 자식들의 기본 localPosition/localScale.
    // Position은 length에 곱해져 끝부분에 배치되고, Scale은 multiplier=1 시의 기준 비율로 사용된다.
    private Vector3 edgeCircleBaseLocalPos;
    private Vector3 edgeCircleBaseLocalScale;
    private Vector3 indicatorEdgeCircleBaseLocalPos;
    private Vector3 indicatorEdgeCircleBaseLocalScale;

    [Header("Charge Sound")]
    [Tooltip("인디케이터 동안 볼륨이 0→100%로 페이드인되며, 인디케이터 종료(=빔 발사) 순간 정지하는 차지 SFX")]
    [SerializeField] private bool useChargeSfx = false;
    [SerializeField] private SoundManager.SFX chargeSfx = SoundManager.SFX.BossBeamIndicator;

    [Header("Shoot Sound")]
    [Tooltip("빔 발사(인디케이터 종료) 순간부터 attack 종료(소멸 페이즈 끝)까지 루프 재생되는 SFX")]
    [SerializeField] private bool useShootSfx = false;
    [SerializeField] private SoundManager.SFX shootSfx = SoundManager.SFX.BossBeamShoot;
    [Range(0f, 1f)]
    [SerializeField] private float shootSfxVolume = 1f;

    [Header("End Sound")]
    [Tooltip("빔이 완전히 사라지는 순간 한 번 재생되는 일회성 종료 SFX")]
    [SerializeField] private bool useEndSfx = false;
    [SerializeField] private SoundManager.SFX endSfx = SoundManager.SFX.BossBeamEnd;
    [Range(0f, 1f)]
    [SerializeField] private float endSfxVolume = 1f;

    [Header("Debug")]
    [Tooltip("true면 Awake에서 autoStartLength로 즉시 Initialize를 호출. 테스트 씬 전용이며 EnemyPattern으로 사용할 땐 false로 둘 것")]
    [SerializeField] private bool autoStartOnAwake = true;
    [SerializeField] private float autoStartLength = 30f;

    private Coroutine beamRoutine;

    private AudioSource chargeAudioSource;
    private AudioClip chargeClip;
    private AudioSource shootAudioSource;
    private AudioClip shootClip;

    private void Awake()
    {
        if (attack != null) attack.SetActive(false);
        if (edgeCircle != null)
        {
            edgeCircleBaseLocalPos = edgeCircle.localPosition;
            edgeCircleBaseLocalScale = edgeCircle.localScale;
            edgeCircle.gameObject.SetActive(false);
        }
        if (indicatorEdgeCircle != null)
        {
            indicatorEdgeCircleBaseLocalPos = indicatorEdgeCircle.localPosition;
            indicatorEdgeCircleBaseLocalScale = indicatorEdgeCircle.localScale;
        }

        if (autoStartOnAwake) Initialize(autoStartLength);
    }

    /// <summary>
    /// 런타임에 프리팹 기본 튜닝을 오버라이드한다.
    /// Initialize 호출 전에 적용해야 효과가 반영된다.
    /// 여러 BeamPattern이 하나의 Beam 프리팹을 공유하면서도 서로 다른 두께/타이밍을 가질 수 있게 해준다.
    /// </summary>
    public void ApplySettings(
        float thickness,
        float edgeCircleScaleMultiplier,
        float warnDuration,
        float attackDuration,
        float launchDuration,
        float pulseAmplitude,
        float pulseFrequency,
        float fadeOutDuration)
    {
        this.thickness = thickness;
        this.edgeCircleScaleMultiplier = edgeCircleScaleMultiplier;
        this.warnDuration = warnDuration;
        this.attackDuration = attackDuration;
        this.launchDuration = launchDuration;
        this.pulseAmplitude = pulseAmplitude;
        this.pulseFrequency = pulseFrequency;
        this.fadeOutDuration = fadeOutDuration;
    }

    /// <summary>
    /// 한 패턴에서 동일 빔 프리팹이 다수 동시 생성될 때 사운드가 N배로 누적되는 것을 방지하기 위해
    /// 차지/발사/종료 SFX를 모두 비활성화한다. Initialize 호출 전에 사용.
    /// </summary>
    public void SuppressSfx()
    {
        useChargeSfx = false;
        useShootSfx = false;
        useEndSfx = false;
    }

    /// <summary>
    /// 빔 길이를 Attack의 X 스케일로 적용하고 패턴을 시작한다.
    /// Beam 루트는 스케일하지 않으므로 EdgeCircle 같은 다른 자식은 왜곡되지 않는다.
    /// Instantiate 직후 호출할 것.
    /// </summary>
    public void Initialize(float length)
    {
        if (beamRoutine != null)
        {
            // 기존 BeamRoutine을 중단할 때 루프 사운드도 함께 정지하지 않으면
            // SoundManager 공유 채널의 차지/발사 SFX가 정지 시점 볼륨으로 영구 재생된다.
            // (대표적인 트리거: 프리팹 autoStartOnAwake=true → Awake에서 1차 Initialize →
            //  패턴이 Initialize를 다시 호출하여 1차 코루틴이 사운드 정지 전 강제 중단되는 경우)
            StopCoroutine(beamRoutine);
            beamRoutine = null;
            StopLoopSounds();
        }

        // Indicator/Attack: X = length, Y = thickness (두께), Z는 원본 유지
        if (attack != null)
        {
            Vector3 aScale = attack.transform.localScale;
            attack.transform.localScale = new Vector3(length, thickness, aScale.z);
        }
        if (indicator != null)
        {
            Vector3 iScale = indicator.localScale;
            indicator.localScale = new Vector3(length, thickness, iScale.z);
        }

        // EdgeCircle (Attack/Indicator용): 끝 위치는 length에 비례,
        // 크기는 프리팹에 저장된 localScale을 기준으로 thickness * multiplier 만큼 배율 적용
        float edgeScalar = thickness * edgeCircleScaleMultiplier;
        if (edgeCircle != null)
        {
            Vector3 p = edgeCircleBaseLocalPos;
            edgeCircle.localPosition = new Vector3(p.x * length, p.y, p.z);
            edgeCircle.localScale = edgeCircleBaseLocalScale * edgeScalar;
        }
        if (indicatorEdgeCircle != null)
        {
            Vector3 p = indicatorEdgeCircleBaseLocalPos;
            indicatorEdgeCircle.localPosition = new Vector3(p.x * length, p.y, p.z);
            indicatorEdgeCircle.localScale = indicatorEdgeCircleBaseLocalScale * edgeScalar;
        }

        beamRoutine = StartCoroutine(BeamRoutine());
    }

    private IEnumerator BeamRoutine()
    {
        // 차지 사운드 시작: 길이는 loop=true로 관리하므로 클립 길이와 warnDuration이 달라도 그대로 채워진다.
        if (useChargeSfx && SoundManager.soundManager != null)
        {
            chargeAudioSource = SoundManager.soundManager.PlaySFXManaged(chargeSfx, 0f, loop: true);
            if (chargeAudioSource != null)
                chargeClip = chargeAudioSource.clip;
        }

        if (indicator != null)
        {
            // 경고 범위가 끝까지 명확히 보이도록 스케일은 유지하고 알파만 페이드.
            SpriteRenderer[] indRenderers = indicator.GetComponentsInChildren<SpriteRenderer>();
            SpriteRenderer[] edgeRenderers = indicatorEdgeCircle != null
                ? indicatorEdgeCircle.GetComponentsInChildren<SpriteRenderer>()
                : new SpriteRenderer[0];

            Color[] indBase = new Color[indRenderers.Length];
            for (int i = 0; i < indRenderers.Length; i++) indBase[i] = indRenderers[i].color;

            Color[] edgeBase = new Color[edgeRenderers.Length];
            for (int i = 0; i < edgeRenderers.Length; i++) edgeBase[i] = edgeRenderers[i].color;

            float timer = 0f;
            while (timer < warnDuration)
            {
                timer += Time.deltaTime;
                float t = Mathf.Clamp01(timer / warnDuration);
                float alpha = 1f - t;

                for (int i = 0; i < indRenderers.Length; i++)
                {
                    Color c = indBase[i];
                    indRenderers[i].color = new Color(c.r, c.g, c.b, c.a * alpha);
                }
                for (int i = 0; i < edgeRenderers.Length; i++)
                {
                    Color c = edgeBase[i];
                    edgeRenderers[i].color = new Color(c.r, c.g, c.b, c.a * alpha);
                }

                // 채널이 다른 SFX에 재할당되지 않았을 때만 볼륨 갱신.
                if (chargeAudioSource != null && chargeAudioSource.clip == chargeClip)
                    chargeAudioSource.volume = t;

                yield return null;
            }

            // 완전 투명으로 보정 후 Indicator + IndicatorEdgeCircle 비활성화
            for (int i = 0; i < indRenderers.Length; i++)
            {
                Color c = indBase[i];
                indRenderers[i].color = new Color(c.r, c.g, c.b, 0f);
            }
            for (int i = 0; i < edgeRenderers.Length; i++)
            {
                Color c = edgeBase[i];
                edgeRenderers[i].color = new Color(c.r, c.g, c.b, 0f);
            }
            indicator.gameObject.SetActive(false);
            if (indicatorEdgeCircle != null)
            {
                indicatorEdgeCircle.gameObject.SetActive(false);
            }
        }

        // 인디케이터 종료 시점: 차지 사운드 정지 (loop=true로 재생 중이므로 명시적 Stop이 필요).
        if (chargeAudioSource != null && chargeAudioSource.clip == chargeClip)
        {
            chargeAudioSource.Stop();
            chargeAudioSource.loop = false;
        }

        // Indicator 축소 완료 시점에 Attack + EdgeCircle 활성화
        if (attack != null)
        {
            attack.SetActive(true);

            // 발사 사운드 시작: attack이 끝날 때까지 루프 재생.
            if (useShootSfx && SoundManager.soundManager != null)
            {
                shootAudioSource = SoundManager.soundManager.PlaySFXManaged(shootSfx, shootSfxVolume, loop: true);
                if (shootAudioSource != null)
                    shootClip = shootAudioSource.clip;
            }

            Transform at = attack.transform;
            Vector3 baseScale = at.localScale;
            Vector3 edgeBaseScale = Vector3.one;
            Vector3 edgeEndPos = Vector3.zero;
            if (edgeCircle != null)
            {
                edgeCircle.gameObject.SetActive(true);
                edgeBaseScale = edgeCircle.localScale;
                edgeEndPos = edgeCircle.localPosition;
            }

            // 0) 발사 페이즈: Mathf.Lerp로 target을 쫓아가는 asymptotic 방식.
            //    초반엔 빠르게 뻗다가 끝에서 부드럽게 안착. 두께(Y)는 고정.
            if (launchDuration > 0f)
            {
                float currentX = 0f;
                at.localScale = new Vector3(0f, baseScale.y, baseScale.z);
                if (edgeCircle != null)
                {
                    edgeCircle.localPosition = new Vector3(0f, edgeEndPos.y, edgeEndPos.z);
                }

                // launchDuration 내에 약 99% 도달하도록 감쇠 계수 산정 (1 - e^(-rate*T) ≈ 0.99 → rate*T ≈ 4.6)
                float rate = 5f / launchDuration;

                float launchTimer = 0f;
                while (launchTimer < launchDuration)
                {
                    launchTimer += Time.deltaTime;
                    currentX = Mathf.Lerp(currentX, baseScale.x, Time.deltaTime * rate);

                    at.localScale = new Vector3(currentX, baseScale.y, baseScale.z);
                    if (edgeCircle != null)
                    {
                        // EdgeCircle은 빔 tip에 붙도록 현재 진행 비율만큼 이동
                        float progress = baseScale.x != 0f ? currentX / baseScale.x : 1f;
                        edgeCircle.localPosition = new Vector3(edgeEndPos.x * progress, edgeEndPos.y, edgeEndPos.z);
                    }
                    yield return null;
                }

                at.localScale = baseScale;
                if (edgeCircle != null) edgeCircle.localPosition = edgeEndPos;
            }

            float fade = Mathf.Clamp(fadeOutDuration, 0f, attackDuration);
            float pulseTime = attackDuration - fade;

            // 1) 왕복 페이즈
            //    Attack: Y 두께만 사인 진동
            //    EdgeCircle: 원형 유지 위해 X/Y 균일 진동
            float t = 0f;
            while (t < pulseTime)
            {
                t += Time.deltaTime;
                float phase = Mathf.Sin(t * pulseFrequency * 2f * Mathf.PI);

                float y = baseScale.y + phase * pulseAmplitude;
                at.localScale = new Vector3(baseScale.x, y, baseScale.z);

                if (edgeCircle != null)
                {
                    // 빔(Attack)이 Y 두께만 Pulse하므로 EdgeCircle도 X는 고정하고
                    // Y만 동일한 절대 진폭(pulseAmplitude)으로 진동시켜 빔과 어긋나지 않도록 한다.
                    edgeCircle.localScale = new Vector3(
                        edgeBaseScale.x,
                        edgeBaseScale.y + phase * pulseAmplitude,
                        edgeBaseScale.z);
                }

                yield return null;
            }

            // 2) 소멸 페이즈: 현재 스케일에서 0으로 축소
            Vector3 fadeStart = at.localScale;
            Vector3 edgeFadeStart = edgeCircle != null ? edgeCircle.localScale : Vector3.one;
            float fadeTimer = 0f;
            while (fadeTimer < fade)
            {
                fadeTimer += Time.deltaTime;
                float k = Mathf.Clamp01(fadeTimer / fade);
                at.localScale = new Vector3(fadeStart.x, Mathf.Lerp(fadeStart.y, 0f, k), fadeStart.z);

                if (edgeCircle != null)
                {
                    edgeCircle.localScale = new Vector3(
                        Mathf.Lerp(edgeFadeStart.x, 0f, k),
                        Mathf.Lerp(edgeFadeStart.y, 0f, k),
                        edgeFadeStart.z);
                }

                yield return null;
            }
            at.localScale = new Vector3(fadeStart.x, 0f, fadeStart.z);
            if (edgeCircle != null)
            {
                edgeCircle.localScale = new Vector3(0f, 0f, edgeFadeStart.z);
            }
        }
        else
        {
            yield return new WaitForSeconds(attackDuration);
        }

        // attack 종료: 발사 루프 사운드 정지 (loop=true로 재생 중이므로 명시적 Stop 필요).
        if (shootAudioSource != null && shootAudioSource.clip == shootClip)
        {
            shootAudioSource.Stop();
            shootAudioSource.loop = false;
        }

        // 빔 소멸 순간 일회성 종료 SFX 재생.
        if (useEndSfx && SoundManager.soundManager != null)
            SoundManager.soundManager.PlaySFX(endSfx, endSfxVolume);

        Destroy(gameObject);
    }

    /// <summary>
    /// 적 사망 등 외부 사유로 빔을 즉시 중단해야 할 때 호출한다.
    /// BeamRoutine을 중단하고 차지/발사 루프 사운드를 동기적으로 정지한 뒤 GameObject를 파괴한다.
    /// 종료 SFX는 재생하지 않는다 (자연 종료가 아니므로).
    /// </summary>
    public void Abort()
    {
        if (beamRoutine != null)
        {
            StopCoroutine(beamRoutine);
            beamRoutine = null;
        }
        StopLoopSounds();
        if (gameObject != null) Destroy(gameObject);
    }

    private void StopLoopSounds()
    {
        if (chargeAudioSource != null && chargeAudioSource.clip == chargeClip)
        {
            chargeAudioSource.Stop();
            chargeAudioSource.loop = false;
        }
        if (shootAudioSource != null && shootAudioSource.clip == shootClip)
        {
            shootAudioSource.Stop();
            shootAudioSource.loop = false;
        }
    }

    // Destroy 경로(부모 적 파괴 시 자식 캐스케이드 등)로 빔이 사라질 때도 SoundManager 공유
    // AudioSource에서 루프 사운드가 새지 않도록 OnDestroy에서 한 번 더 보장한다.
    private void OnDestroy()
    {
        StopLoopSounds();
    }
}
