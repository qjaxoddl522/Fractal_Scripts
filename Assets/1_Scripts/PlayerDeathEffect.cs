using UnityEngine;

/// <summary>
/// 플레이어 사망 시 자신이 가진 파티클을 재생합니다.
/// 스프라이트 색을 파티클의 Start Color에 주입해 "내 캐릭터가 터진다"는 느낌을 살립니다.
/// </summary>
[RequireComponent(typeof(PlayerFractalHealth))]
[DisallowMultipleComponent]
public class PlayerDeathEffect : MonoBehaviour
{
    [Header("References")]
    [Tooltip("플레이어 하위에 미리 배치된 죽음 파티클")]
    [SerializeField] private ParticleSystem deathParticle;

    [Tooltip("비우면 자식에서 자동 탐색")]
    [SerializeField] private SpriteRenderer playerSprite;

    [Header("Options")]
    [Tooltip("파티클의 Start Color에 스프라이트 색을 주입")]
    [SerializeField] private bool tintParticleFromSprite = true;

    [Tooltip("사망 시 플레이어 GameObject를 비활성화 (피격판정·데미지 플래시·이동 모두 정지)")]
    [SerializeField] private bool deactivatePlayerOnDeath = true;

    private PlayerFractalHealth health;

    private void Awake()
    {
        health = GetComponent<PlayerFractalHealth>();
        if (playerSprite == null)
            playerSprite = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        health.OnDepleted += HandleDepleted;
    }

    private void OnDisable()
    {
        health.OnDepleted -= HandleDepleted;
    }

    private void HandleDepleted()
    {
        if (deathParticle != null)
        {
            if (tintParticleFromSprite && playerSprite != null)
            {
                ParticleSystem.MainModule main = deathParticle.main;
                main.startColor = playerSprite.color;
            }

            // 플레이어를 비활성화해도 파티클은 월드에서 계속 재생되도록 부모에서 떼냅니다.
            // worldPositionStays=true로 위치·회전·스케일 보존.
            deathParticle.transform.SetParent(null, true);
            deathParticle.Play();
        }

        if (deactivatePlayerOnDeath)
            gameObject.SetActive(false);
    }
}
