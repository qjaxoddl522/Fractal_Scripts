using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class BendingPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bendingBulletPrefab; 
    [SerializeField] private int bulletCount = 30;
    [SerializeField] private float fireRate = 0.1f;

    [Header("Direction Settings")]
    [SerializeField] private float startAngle = 0f;
    [SerializeField] private float angleStep = 15f;

    [Header("Bending Settings")]
    [SerializeField] private float bendDelay = 1.0f;
    [SerializeField] private float bendAngle = 90f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext ctx)
    {
        Debug.Log("패턴 시전: 1단계 그리드 쪼개기 + 벤딩 탄막");

        if (bendingBulletPrefab == null) yield break;

        // 🌟 1단계 쪼개기용 변수만 준비
        CellData playerCellD0 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        try
        {
            // 1. 딱 한 번만 그리드 쪼개기
            if (playerCellD0 != null)
            {
                subCellsD1 = ctx.SubdivideTracked(playerCellD0);
            }

            yield return new WaitForSeconds(0.5f); // 쪼갠 후 대기

            // 2. 원래 패턴 (벤딩 탄막) 실행
            float currentAngle = startAngle;
            for (int i = 0; i < bulletCount; i++)
            {
                float dirX = Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                float dirY = Mathf.Sin(currentAngle * Mathf.Deg2Rad);
                Vector2 direction = new Vector2(dirX, dirY);

                GameObject bulletObj = Object.Instantiate(bendingBulletPrefab, ctx.Boss.position, Quaternion.identity);
                ctx.Track(bulletObj); // 총알 추적

                BendingBulletController bullet = bulletObj.GetComponent<BendingBulletController>();
                if (bullet != null)
                {
                    bullet.InitializeBending(direction, ctx.Grid, bendDelay, bendAngle);
                }

                currentAngle += angleStep;
                yield return new WaitForSeconds(fireRate);
            }
            
            yield return new WaitForSeconds(1.0f); // 탄막 쏘고 잠시 유지
        }
        finally
        {
            // 3. 🧹 클린업 (1단계만 복구)
            if (playerCellD0 != null && subCellsD1 != null)
            {
                ctx.RevertTracked(playerCellD0, subCellsD1);
            }
            Debug.Log("벤딩 패턴 종료 및 그리드 복구 완료");
        }
    }
}