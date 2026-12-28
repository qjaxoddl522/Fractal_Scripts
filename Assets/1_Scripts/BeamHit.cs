using UnityEngine;

/// <summary>
/// Beam의 Attack 자식에 부착해 플레이어 피격 판정을 담당한다.
/// - 트리거 콜라이더와 함께 사용 (Collider2D.isTrigger = true)
/// - Attack GameObject가 SetActive(true)일 때만 트리거가 작동하므로, 경고 페이즈 중에는 피격이 발생하지 않는다.
/// - BulletController와 동일하게 Owner(부모 FractalScaler)와 Player의 Depth가 일치할 때만 데미지를 준다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BeamHit : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [Tooltip("true면 Owner(부모)와 Player의 Cell Depth가 같을 때만 피격. false면 Depth 무시 (보스 레이저식).")]
    [SerializeField] private bool requireSameDepth = true;

    private FractalScaler ownerFractal;

    private void Awake()
    {
        // Beam이 Owner의 자식으로 생성되므로 상위 트리에서 Owner의 FractalScaler에 도달 가능.
        ownerFractal = GetComponentInParent<FractalScaler>();
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;

        if (requireSameDepth)
        {
            if (ownerFractal == null || ownerFractal.CurrentCell == null) return;
            FractalScaler playerFractal = collision.GetComponent<FractalScaler>();
            if (playerFractal == null || playerFractal.CurrentCell == null) return;
            if (playerFractal.CurrentCell.Depth != ownerFractal.CurrentCell.Depth) return;
        }

        PlayerFractalHealth health = collision.GetComponent<PlayerFractalHealth>();
        if (health != null) health.TakeDamage(damage);
    }
}
