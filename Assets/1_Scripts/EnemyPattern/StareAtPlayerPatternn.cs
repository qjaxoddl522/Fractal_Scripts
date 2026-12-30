using System.Collections;
using UnityEngine;

[System.Serializable]
public class StareAtPlayerPattern : IEnemyPattern
{
    [Header("Stare Settings")]
    [Tooltip("플레이어를 가만히 응시할 시간 (초)")]
    [SerializeField] private float stareDuration = 1.5f;

    [Tooltip("회전 속도. 값이 클수록 플레이어를 더 빠르게 휙 쳐다봅니다.")]
    [SerializeField] private float rotationSpeed = 10f;

    [Tooltip("스프라이트가 기본적으로 어느 방향을 보고 있는지에 따른 각도 보정 (보통 0 또는 -90)")]
    [SerializeField] private float angleOffset = 0f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        float elapsedTime = 0f;

        while (elapsedTime < stareDuration)
        {
            // 💡 수정됨: ctx.PlayerTransform -> ctx.Player, runner.transform -> ctx.Owner 로 규격 일치
            if (ctx.Player != null && ctx.Owner != null)
            {
                // 1. 플레이어를 향하는 방향 벡터 계산
                Vector2 direction = (ctx.Player.position - ctx.Owner.position).normalized;
                
                // 2. 방향을 기반으로 Z축 회전 각도 계산
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + angleOffset;
                Quaternion targetRotation = Quaternion.Euler(0, 0, angle);

                // 3. 현재 각도에서 목표 각도로 부드럽게 회전 (Lerp)
                ctx.Owner.rotation = Quaternion.Lerp(
                    ctx.Owner.rotation, 
                    targetRotation, 
                    Time.deltaTime * rotationSpeed
                );
            }

            elapsedTime += Time.deltaTime;
            yield return null; // 다음 프레임까지 대기
        }
    }
}