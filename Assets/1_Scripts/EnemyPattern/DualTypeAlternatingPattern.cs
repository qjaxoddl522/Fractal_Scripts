using System.Collections;
using UnityEngine;

/// <summary>
/// 일반 몹 전용: 두 가지 발사 타입(A와 B)을 번갈아가며 쏘는 패턴
/// (예: 3갈래 -> 2갈래 -> 3갈래 -> 2갈래)
/// </summary>
[System.Serializable]
public class DualTypeAlternatingPattern : IEnemyPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int totalBurstCount = 6;       // 총 발사 횟수 (A-B-A-B...)
    [SerializeField] private float timeBetweenBursts = 1.0f;// 발사 간격

    [Header("Aiming")]
    [Tooltip("플레이어를 향해 조준할지 여부")]
    [SerializeField] private bool aimAtPlayer = true;
    [Tooltip("aimAtPlayer가 false일 때 기준이 되는 고정 발사 각도")]
    [SerializeField] private float fixedBaseAngle = 0f;

    [Header("Fire Type A (e.g., 3-Way)")]
    [SerializeField] private int countA = 3;
    [SerializeField] private float spreadAngleA = 60f;
    [SerializeField] private float angleOffsetA = 0f;

    [Header("Fire Type B (e.g., 2-Way)")]
    [SerializeField] private int countB = 2;
    [SerializeField] private float spreadAngleB = 30f;
    [SerializeField] private float angleOffsetB = 0f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext context)
    {
        if (bulletPrefab == null) yield break;

        for (int i = 0; i < totalBurstCount; i++)
        {
            // 1. 현재 발사 타입 결정 (짝수면 A, 홀수면 B)
            bool isTypeA = (i % 2 == 0);
            int currentCount = isTypeA ? countA : countB;
            float currentSpread = isTypeA ? spreadAngleA : spreadAngleB;
            float currentOffset = isTypeA ? angleOffsetA : angleOffsetB;

            // 2. 기준 각도(조준) 계산
            float centerAngle = fixedBaseAngle;
            if (aimAtPlayer && context.Player != null)
            {
                Vector2 dirToPlayer = (context.Player.position - context.Owner.position).normalized;
                centerAngle = Mathf.Atan2(dirToPlayer.y, dirToPlayer.x) * Mathf.Rad2Deg;
            }
            
            // 오프셋 적용 (타입별로 조준점을 살짝 틀고 싶을 때 사용)
            centerAngle += currentOffset;

            // 3. 부채꼴 발사 계산
            float startAngle = centerAngle - (currentSpread / 2f);
            float angleStep = currentCount > 1 ? currentSpread / (currentCount - 1) : 0f;

            for (int j = 0; j < currentCount; j++)
            {
                float currentAngle = startAngle + (angleStep * j);
                float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                Vector2 direction = new Vector2(dirX, dirY);

                // 탄환 생성 및 트래킹 (일반 몹 클린업 표준 적용)
                GameObject bulletObj = Object.Instantiate(bulletPrefab, context.Owner.position, Quaternion.identity);
                context.Track(bulletObj); // 🌟 적 사망 시 총알도 함께 파괴되도록 등록

                // 방향 설정
                BulletController bullet = bulletObj.GetComponent<BulletController>();
                if (bullet != null)
                {
                    bullet.Initialize(direction, context.Grid);
                }
            }

            // 다음 발사까지 대기
            yield return new WaitForSeconds(timeBetweenBursts);
        }
    }
}