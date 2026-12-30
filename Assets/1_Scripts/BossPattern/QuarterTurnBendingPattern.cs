using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class QuarterTurnBendingPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bendingBulletPrefab; 
    [SerializeField] private int totalBulletLimit = 60;
    [SerializeField] private float fireRate = 0.08f;

    [Header("Rotation Settings")]
    [SerializeField] private float startAngle = 0f;
    [SerializeField] private float angleStep = 10f;

    [Header("Bending Settings")]
    [SerializeField] private float bendDelay = 1.0f;
    [SerializeField] private float bendAngle = 90f;

    [Header("Quarter Burst (8-Way)")]
    [Tooltip("90도마다 뻗어나가는 갈래 수 (예: 8)")]
    [SerializeField] private int burstWays = 8;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext ctx)
    {
        Debug.Log("패턴 시전: 90도마다 8갈래 발사 벤딩 패턴");

        if (bendingBulletPrefab == null) yield break;

        CellData playerCellD0 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        try
        {
            // 1단계 가두기
            if (playerCellD0 != null)
            {
                subCellsD1 = ctx.SubdivideTracked(playerCellD0);
            }
            yield return new WaitForSeconds(0.5f);

            float currentAngle = startAngle;
            float rotatedAmount = 0f;

            for (int i = 0; i < totalBulletLimit; i++)
            {
                // A. 기본 회전 벤딩 발사
                FireBendingBullet(ctx, currentAngle);

                // B. 90도 회전 시 8갈래 발사
                if (rotatedAmount >= 90f)
                {
                    FireEightWayBurst(ctx, currentAngle);
                    
                    rotatedAmount -= 90f; // 누적 각도 리셋
                    Debug.Log("90도 도달: 8갈래 탄막 발사!");
                }

                currentAngle += angleStep;
                rotatedAmount += Mathf.Abs(angleStep);
                
                yield return new WaitForSeconds(fireRate);
            }
            
            yield return new WaitForSeconds(1.5f);
        }
        finally
        {
            // 클린업
            if (playerCellD0 != null && subCellsD1 != null)
            {
                ctx.RevertTracked(playerCellD0, subCellsD1);
            }
        }
    }

    // 기본 벤딩 발사
    private void FireBendingBullet(BossContext ctx, float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        GameObject obj = Object.Instantiate(bendingBulletPrefab, ctx.Boss.position, Quaternion.identity);
        ctx.Track(obj);

        var bullet = obj.GetComponent<BendingBulletController>();
        if (bullet != null)
        {
            // 기존 컨트롤러 구조에 맞춰 정확히 4개의 인자만 전달합니다.
            bullet.InitializeBending(dir, ctx.Grid, bendDelay, bendAngle);
        }
    }

    // 8갈래 발사 (Burst)
    private void FireEightWayBurst(BossContext ctx, float baseAngle)
    {
        float step = 360f / burstWays; 

        for (int i = 0; i < burstWays; i++)
        {
            float finalAngle = baseAngle + (i * step);
            float rad = finalAngle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            GameObject obj = Object.Instantiate(bendingBulletPrefab, ctx.Boss.position, Quaternion.identity);
            ctx.Track(obj);

            var bullet = obj.GetComponent<BendingBulletController>();
            if (bullet != null)
            {
                // 버스트 탄은 꺾이지 않고 직선으로 날아가도록 각도를 0으로 줍니다. (4개 인자 사용)
                bullet.InitializeBending(dir, ctx.Grid, 0f, 0f);
            }
        }
    }
}