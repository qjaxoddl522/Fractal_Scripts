using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class TwinSphereExplosion : MonoBehaviour
{
    private ParticleSystem ps;

    public void Initialize(float visualScale)
    {
        ps = GetComponent<ParticleSystem>();

        // 프랙탈 시스템의 시각적 크기를 파티클의 Transform 스케일에 강제 적용
        transform.localScale = Vector3.one * visualScale;

        // 파티클의 지속 시간(Duration) + 파티클 알갱이의 최대 수명(Start Lifetime)을 계산하여
        // 이펙트가 완전히 화면에서 사라진 직후에 오브젝트를 파괴합니다.
        float totalDuration = ps.main.duration + ps.main.startLifetime.constantMax;
        Destroy(gameObject, totalDuration);
    }
}