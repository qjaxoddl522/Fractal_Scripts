using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RotatingXPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 0.1f;         // 탄 발사 간격

    [Header("Rotation Settings")]
    [SerializeField] private float waitBeforeRotation = 2f; // 회전 시작 전 대기 시간 (초)
    [SerializeField] private int rotationCount = 2;         // 총 회전 횟수 (바퀴 수)
    [SerializeField] private float rotationSpeed = 90f;     // 초당 회전 각도

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (bulletPrefab == null) yield break;

        // 🌟 1단계 쪼개기 변수
        CellData playerCellD0 = context.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        try
        {
            if (playerCellD0 != null)
            {
                subCellsD1 = context.SubdivideTracked(playerCellD0);
            }
            yield return new WaitForSeconds(0.5f);

            float elapsed = 0f;
            float currentRotationAngle = 0f;
            
            float totalRotationTime = (360f / rotationSpeed) * rotationCount;
            float totalPatternTime = waitBeforeRotation + totalRotationTime;

            while (elapsed < totalPatternTime)
            {
                if (elapsed > waitBeforeRotation)
                {
                    currentRotationAngle += rotationSpeed * fireRate;
                }

                for (int i = 0; i < 4; i++)
                {
                    float finalAngle = (i * 90f) + 45f + currentRotationAngle;
                    float dirX = Mathf.Cos(finalAngle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(finalAngle * Mathf.Deg2Rad);
                    Vector2 direction = new Vector2(dirX, dirY);

                    GameObject bulletObj = Object.Instantiate(bulletPrefab, boss.transform.position, Quaternion.identity);
                    context.Track(bulletObj); // 🌟 트래킹 등록

                    BulletController bullet = bulletObj.GetComponent<BulletController>();
                    if (bullet != null) bullet.Initialize(direction, context.Grid);
                }

                yield return new WaitForSeconds(fireRate);
                elapsed += fireRate;
            }
        }
        finally
        {
            // 🧹 1단계 쪼개기 복구
            if (playerCellD0 != null && subCellsD1 != null)
            {
                context.RevertTracked(playerCellD0, subCellsD1);
            }
        }
    }
}