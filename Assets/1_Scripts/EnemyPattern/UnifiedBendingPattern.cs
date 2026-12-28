using System.Collections;
using UnityEngine;

[System.Serializable]
public class UnifiedBendingPattern : IEnemyPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bendingBulletPrefab;
    [SerializeField] private int totalBullets = 36;
    [SerializeField] private float fireRate = 0.02f;

    // 🌟 [수정] 인스펙터에서 슬라이더로 보이게 Range 추가
    [Header("Speed Control")]
    [Tooltip("탄환의 이동 속도입니다.")]
    [Range(0.1f, 20f)]
    [SerializeField] private float bulletSpeed = 5f;

    [Header("Bending Settings")]
    [Tooltip("발사 후 몇 초 뒤에 꺾일 것인가?")]
    [SerializeField] private float bendDelay = 1.0f;
    [Tooltip("모든 탄이 꺾여서 향할 최종 각도")]
    [SerializeField] private float targetFinalAngle = 270f;
    [Tooltip("체크 시 각도 대신 플레이어를 향해 집속합니다.")]
    [SerializeField] private bool aimAtPlayer = true;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext context)
    {
        if (bendingBulletPrefab == null) yield break;

        try
        {
            float angleStep = 360f / totalBullets;

            float finalAngle = targetFinalAngle;
            if (aimAtPlayer && context.Player != null)
            {
                Vector2 toPlayer = (context.Player.position - context.Owner.position).normalized;
                finalAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            }

            for (int i = 0; i < totalBullets; i++)
            {
                float startAngle = i * angleStep;
                Vector2 startDirection = new Vector2(Mathf.Cos(startAngle * Mathf.Deg2Rad), Mathf.Sin(startAngle * Mathf.Deg2Rad));

                float relativeBendAngle = Mathf.DeltaAngle(startAngle, finalAngle);

                GameObject bulletObj = UnityEngine.Object.Instantiate(bendingBulletPrefab, context.Owner.position, Quaternion.identity);
                context.Track(bulletObj); 

                BendingBulletController bullet = bulletObj.GetComponent<BendingBulletController>();
                if (bullet != null)
                {
                    // 🌟 5번째 인자로 bulletSpeed를 전달합니다.
                    bullet.InitializeBending(startDirection, context.Grid, bendDelay, relativeBendAngle, bulletSpeed);
                }

                yield return new WaitForSeconds(fireRate);
            }
        }
        finally
        {
        }
    }
}