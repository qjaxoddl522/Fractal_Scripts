using System.Collections;
using UnityEngine;

/// <summary>
/// 일정 시간 동안 플레이어를 향해 직진 추격하는 단순 패턴.
/// 이동 속도는 FractalScaler 배율과 함께 스케일된다.
/// </summary>
[System.Serializable]
public class ChasePlayerPattern : IEnemyPattern
{
    [Header("Chase Settings")]
    [Tooltip("추격 지속 시간(초). 0 이하면 즉시 종료")]
    [SerializeField] private float duration = 2f;

    [Tooltip("추격 속도(FractalScaler 배율과 함께 스케일됨)")]
    [SerializeField] private float chaseSpeed = 3f;

    [Tooltip("플레이어와 이 거리 이내가 되면 더 가까이 가지 않음")]
    [SerializeField] private float stopDistance = 0.5f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        if (ctx == null || ctx.Owner == null || ctx.Player == null) yield break;
        if (duration <= 0f) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (ctx.Owner == null || ctx.Player == null) yield break;

            Vector2 ownerPos = ctx.Owner.position;
            Vector2 toPlayer = (Vector2)ctx.Player.position - ownerPos;
            float dist = toPlayer.magnitude;

            if (dist > stopDistance)
            {
                Vector2 dir = toPlayer / Mathf.Max(dist, 1e-5f);
                float scale = ctx.Entity != null ? ctx.Entity.CurrentMultiplier : 1f;
                float step = Mathf.Min(chaseSpeed * scale * Time.deltaTime, dist - stopDistance);
                ctx.Owner.position = ownerPos + dir * step;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }
    }
}
