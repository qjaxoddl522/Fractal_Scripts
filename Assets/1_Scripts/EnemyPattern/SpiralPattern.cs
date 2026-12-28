using System.Collections;
using UnityEngine;

[System.Serializable]
public class SpiralPattern : IEnemyPattern
{
    [Header("Spiral Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int totalBullets = 20;
    [SerializeField] private float angleStep = 15f;
    [SerializeField] private float fireRate = 0.1f;

    // 🌟 역방향 회전 토글 옵션 추가
    [Header("Direction Settings")]
    [Tooltip("체크 시 반대 방향(기본값의 역방향)으로 회전하며 발사합니다.")]
    [SerializeField] private bool reverseDirection = false;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        if (bulletPrefab == null) yield break;

        try
        {
            float currentAngle = 0f;
            
            // 🌟 역방향 체크 여부에 따라 더해지는 각도의 부호를 반전시킵니다.
            float actualAngleStep = reverseDirection ? -angleStep : angleStep;

            for (int i = 0; i < totalBullets; i++)
            {
                float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                Vector2 direction = new Vector2(dirX, dirY);

                GameObject bulletObj = UnityEngine.Object.Instantiate(bulletPrefab, ctx.Owner.position, Quaternion.identity);
                
                // 🌟 필수 등록
                ctx.Track(bulletObj); 

                BulletController bullet = bulletObj.GetComponent<BulletController>();
                if (bullet != null) bullet.Initialize(direction, ctx.Grid);

                // 🌟 계산된 방향(정방향 or 역방향)으로 각도 업데이트
                currentAngle += actualAngleStep;
                yield return new WaitForSeconds(fireRate);
            }
        }
        finally
        {
        }
    }
}