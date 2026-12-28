using System.Collections;
using UnityEngine;

[System.Serializable]
public class DualBendingPattern : IBossPattern
{
    [Header("Base Settings")]
    [Tooltip("반드시 BendingBulletController가 붙은 전용 프리팹을 넣으세요!")]
    [SerializeField] private GameObject bendingBulletPrefab; 
    [Tooltip("발사 횟수 (한 번에 2발씩 나가므로 실제 총알 수는 2배가 됩니다)")]
    [SerializeField] private int fireCount = 30;
    [SerializeField] private float fireRate = 0.1f;

    [Header("Direction Settings")]
    [SerializeField] private float startAngle = 0f;
    [SerializeField] private float angleStep = 15f;

    [Header("Bending Settings")]
    [SerializeField] private float bendDelay = 1.0f;
    [SerializeField] private float bendAngle = 90f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (bendingBulletPrefab == null) yield break;

        float currentAngle = startAngle;

        for (int i = 0; i < fireCount; i++)
        {
            // --- 1. 정방향 총알 발사 ---
            float dirX1 = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
            float dirY1 = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
            Vector2 direction1 = new Vector2(dirX1, dirY1);

            GameObject bullet1 = Object.Instantiate(bendingBulletPrefab, boss.transform.position, Quaternion.identity);
            BendingBulletController controller1 = bullet1.GetComponent<BendingBulletController>();
            
            if (controller1 != null)
            {
                controller1.InitializeBending(direction1, context.Grid, bendDelay, bendAngle);
            }

            // --- 2. 역방향(180도 반대) 총알 발사 ---
            float oppositeAngle = currentAngle + 180f;
            float dirX2 = Mathf.Cos(oppositeAngle * Mathf.Deg2Rad);
            float dirY2 = Mathf.Sin(oppositeAngle * Mathf.Deg2Rad);
            Vector2 direction2 = new Vector2(dirX2, dirY2);

            GameObject bullet2 = Object.Instantiate(bendingBulletPrefab, boss.transform.position, Quaternion.identity);
            BendingBulletController controller2 = bullet2.GetComponent<BendingBulletController>();
            
            if (controller2 != null)
            {
                controller2.InitializeBending(direction2, context.Grid, bendDelay, bendAngle);
            }

            // 각도 증가 및 대기
            currentAngle += angleStep;
            yield return new WaitForSeconds(fireRate);
        }
    }
}