using UnityEngine;

/// <summary>
/// 프랙탈 세계의 depth 배율을 "생성 시점에 한 번만" 주입해 재생되는 범용 이펙트 래퍼.
///
/// 적용 대상:
///  - Transform.localScale (크기)
///  - ParticleSystem.main.startSpeed / gravityModifier (속도)
///  - (선택) TrailRenderer / LineRenderer 두께
///
/// 적용하지 않는 것:
///  - ParticleSystem.main.duration / startLifetime (지속 시간)
///    → 플레이어는 절대 시간 기준으로 이펙트를 보기 때문에 시간 축은 스케일하지 않는다.
///
/// 사용 예시:
///     FractalEffect fx = Instantiate(deathEffectPrefab, pos, Quaternion.identity);
///     fx.Play(fractalScaler.CurrentMultiplier);
/// </summary>
public class FractalEffect : MonoBehaviour
{
    [Tooltip("비우면 자식에서 자동 수집")]
    [SerializeField] private ParticleSystem[] particles;

    [Tooltip("Transform.localScale 에 배율 곱하기")]
    [SerializeField] private bool scaleTransform = true;

    [Tooltip("파티클의 startSpeed / gravityModifier 에 배율 곱하기")]
    [SerializeField] private bool scaleParticleSpeed = true;

    [Tooltip("자동 파괴 시점에 추가로 더할 여유 시간(초)")]
    [SerializeField] private float destroyPadding = 0.1f;

    [Tooltip("true 면 Play() 호출 없이도 Start 에서 배율 1로 자동 재생 (에디터 테스트용)")]
    [SerializeField] private bool autoPlayOnStart = false;

    private bool played = false;

    private void Reset()
    {
        particles = GetComponentsInChildren<ParticleSystem>(true);
    }

    private void Start()
    {
        if (autoPlayOnStart && !played) Play(1f);
    }

    /// <summary>
    /// 사망/이벤트 시점의 FractalScaler.CurrentMultiplier 를 넘겨준다.
    /// 한 번만 호출되는 것을 가정(두 번째 호출부터는 무시).
    /// </summary>
    public void Play(float fractalMultiplier)
    {
        if (played) return;
        played = true;

        if (particles == null || particles.Length == 0)
            particles = GetComponentsInChildren<ParticleSystem>(true);

        if (scaleTransform)
            transform.localScale *= fractalMultiplier;

        float longestLifetime = 0f;

        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem ps = particles[i];
            if (ps == null) continue;

            if (scaleParticleSpeed)
            {
                ParticleSystem.MainModule main = ps.main;
                ApplyMultiplierToMinMax(ref main, fractalMultiplier);
            }

            float life = ps.main.duration + ps.main.startLifetime.constantMax;
            if (life > longestLifetime) longestLifetime = life;

            ps.Clear();
            ps.Play();
        }

        Destroy(gameObject, longestLifetime + destroyPadding);
    }

    /// <summary>
    /// startSpeed 와 gravityModifier 에만 배율 적용.
    /// duration / startLifetime 은 건드리지 않는다 (지속 시간은 절대 시간 유지).
    /// </summary>
    private static void ApplyMultiplierToMinMax(ref ParticleSystem.MainModule main, float m)
    {
        MultiplyCurve(ref main, m, isSpeed: true);
        MultiplyCurve(ref main, m, isSpeed: false);
    }

    private static void MultiplyCurve(ref ParticleSystem.MainModule main, float m, bool isSpeed)
    {
        ParticleSystem.MinMaxCurve curve = isSpeed ? main.startSpeed : main.gravityModifier;

        switch (curve.mode)
        {
            case ParticleSystemCurveMode.Constant:
                curve.constant *= m;
                break;
            case ParticleSystemCurveMode.TwoConstants:
                curve.constantMin *= m;
                curve.constantMax *= m;
                break;
            case ParticleSystemCurveMode.Curve:
            case ParticleSystemCurveMode.TwoCurves:
                curve.curveMultiplier *= m;
                break;
        }

        if (isSpeed) main.startSpeed = curve;
        else main.gravityModifier = curve;
    }
}
