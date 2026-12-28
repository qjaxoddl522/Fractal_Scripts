using System.Collections;
using UnityEngine;

[System.Serializable]
public class SniperPattern : IEnemyPattern
{
    [Header("Sniper Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int burstCount = 3;
    [SerializeField] private float fireRate = 0.3f;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        if (bulletPrefab == null || ctx.Player == null) yield break;

        try
        {
            for (int i = 0; i < burstCount; i++)
            {
                Vector2 direction = (ctx.Player.position - ctx.Owner.position).normalized;

                GameObject bulletObj = UnityEngine.Object.Instantiate(bulletPrefab, ctx.Owner.position, Quaternion.identity);
                
                // 🌟 필수 등록
                ctx.Track(bulletObj); 

                BulletController bullet = bulletObj.GetComponent<BulletController>();
                if (bullet != null) bullet.Initialize(direction, ctx.Grid);

                yield return new WaitForSeconds(fireRate);
            }
        }
        finally
        {
        }
    }
}