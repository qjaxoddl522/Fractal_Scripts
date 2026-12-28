using System.Collections;
using UnityEngine;

[System.Serializable]
public class FixedDirectionPattern : IEnemyPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int bulletCount = 30;
    [SerializeField] private float fireRate = 0.1f;

    [Header("Direction Settings")]
    [SerializeField] private float fireAngle = 270f;

    [Header("Spread Settings")]
    [SerializeField] private int spreadCount = 1;
    [SerializeField] private float spreadAngle = 0f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext context)
    {
        if (bulletPrefab == null) yield break;

        try
        {
            for (int i = 0; i < bulletCount; i++)
            {
                float startAngle = fireAngle - (spreadAngle / 2f);
                float angleStep = spreadCount > 1 ? spreadAngle / (spreadCount - 1) : 0;

                for (int j = 0; j < spreadCount; j++)
                {
                    float currentAngle = startAngle + (angleStep * j);

                    float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                    Vector2 direction = new Vector2(dirX, dirY);

                    GameObject bulletObj = UnityEngine.Object.Instantiate(bulletPrefab, context.Owner.position, Quaternion.identity);
                    
                    // 🌟 생성 직후 트래킹 등록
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
        }
    }
}