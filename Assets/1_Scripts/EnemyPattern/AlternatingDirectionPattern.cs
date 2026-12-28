using System.Collections;
using UnityEngine;

[System.Serializable]
public class AlternatingDirectionPattern : IEnemyPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int totalFireCount = 10;
    [SerializeField] private float fireRate = 0.5f;

    [Header("Direction Settings")]
    [Tooltip("플레이어를 향해 조준할지 여부")]
    [SerializeField] private bool aimAtPlayer = true;

    [Tooltip("aimAtPlayer가 true일 때는 조준 오프셋 각도로, false일 때는 고정 발사 각도로 사용됩니다.")]
    [SerializeField] private float fireAngle = 0f;

    [Header("Spread Type A")]
    [SerializeField] private int spreadCountA = 3;
    [SerializeField] private float spreadAngleA = 30f;

    [Header("Spread Type B")]
    [SerializeField] private int spreadCountB = 4;
    [SerializeField] private float spreadAngleB = 45f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext context)
    {
        if (bulletPrefab == null) yield break;

        // 🌟 원본 로직을 try-finally로 감쌉니다.
        try 
        {
            for (int i = 0; i < totalFireCount; i++)
            {
                int currentSpreadCount = (i % 2 == 0) ? spreadCountA : spreadCountB;
                float currentSpreadAngle = (i % 2 == 0) ? spreadAngleA : spreadAngleB;
                float currentBaseAngle = fireAngle;

                if (aimAtPlayer && context.Player != null)
                {
                    Vector2 dirToPlayer = (Vector2)context.Player.position - (Vector2)context.Owner.position;
                    currentBaseAngle = Mathf.Atan2(dirToPlayer.y, dirToPlayer.x) * Mathf.Rad2Deg + fireAngle;
                }

                float startAngle = currentBaseAngle - (currentSpreadAngle / 2f);
                float angleStep = currentSpreadCount > 1 ? currentSpreadAngle / (currentSpreadCount - 1) : 0f;

                for (int j = 0; j < currentSpreadCount; j++)
                {
                    float currentAngle = startAngle + (angleStep * j);

                    float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                    Vector2 direction = new Vector2(dirX, dirY);

                    GameObject bulletObj = UnityEngine.Object.Instantiate(bulletPrefab, context.Owner.position, Quaternion.identity);
                    
                    // 🌟 핵심: 생성된 탄환을 삭제 명단에 등록
                    context.Track(bulletObj);

                    BulletController bullet = bulletObj.GetComponent<BulletController>();

                    if (bullet != null)
                    {
                        bullet.Initialize(direction, context.Grid);
                    }
                }

                yield return new WaitForSeconds(fireRate);
            }
        }
        finally 
        {
            // 패턴이 강제 종료되더라도 에러 없이 빠져나가게 함
        }
    }
}