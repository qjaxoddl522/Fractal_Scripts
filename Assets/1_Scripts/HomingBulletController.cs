using UnityEngine;

/// <summary>
/// 지정된 회전 속도(도/초) 한도 내에서 플레이어를 추적하는 유도 탄환.
/// 부모 <see cref="BulletController"/>의 이동/스케일/충돌/맵경계 처리는 그대로 사용하고,
/// <see cref="moveDirection"/>만 매 프레임 플레이어 방향으로 캡 회전시킨다.
/// 삭제는 <see cref="lifetime"/> 만료 또는 부모의 맵경계/플레이어 명중 시.
/// </summary>
public class HomingBulletController : BulletController
{
    [Header("Homing Settings")]
    [Tooltip("초당 최대 회전 각도(도). 작을수록 큰 호를 그리며 추적, 0이면 직진")]
    [SerializeField] private float maxTurnRateDegPerSec = 90f;

    [Header("Lifetime")]
    [Tooltip("생성 후 자동 삭제까지 시간(초)")]
    [SerializeField] private float lifetime = 5f;

    private Transform targetPlayer;
    private float elapsed;

    public void Initialize(Vector2 direction, GridManager manager, Transform player, float customSpeed = -1f)
    {
        base.Initialize(direction, manager, customSpeed);
        targetPlayer = player;
    }

    /// <summary>
    /// 부모 시그니처(Initialize(direction, manager, customSpeed))만으로 스폰돼 targetPlayer가
    /// 비어 있어도 동작하도록 폴백. EnemyController가 쓰는 것과 동일한 방식.
    /// </summary>
    private void EnsureTargetPlayer()
    {
        if (targetPlayer != null) return;
        PlayerController found = FindFirstObjectByType<PlayerController>();
        if (found != null) targetPlayer = found.transform;
    }

    protected override void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        EnsureTargetPlayer();

        if (targetPlayer != null && maxTurnRateDegPerSec > 0f)
        {
            Vector2 toPlayer = (Vector2)targetPlayer.position - (Vector2)transform.position;
            if (toPlayer.sqrMagnitude > 1e-6f)
            {
                float currentAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
                float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                float maxStep = maxTurnRateDegPerSec * Time.deltaTime;
                float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, maxStep);
                float rad = newAngle * Mathf.Deg2Rad;
                moveDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }
        }

        base.Update();
    }
}
