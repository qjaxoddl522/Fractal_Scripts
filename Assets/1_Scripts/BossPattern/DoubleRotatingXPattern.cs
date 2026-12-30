using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DoubleRotatingXPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 0.1f;         // 탄 발사 간격

    [Header("Rotation Settings")]
    [SerializeField] private float waitBeforeRotation = 2f; // 회전 시작 전 대기 시간 (초)
    [SerializeField] private int rotationCount = 3;         // 총 회전 횟수 (바퀴 수)
    [SerializeField] private float rotationSpeed = 90f;     // 초당 회전 각도

    [Header("Second Cross Settings")]
    [Tooltip("두 번째 십자가를 반대 방향으로 회전시킬지 여부")]
    [SerializeField] private bool reverseSecondCross = true; 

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
            float currentRotationA = 0f;
            float currentRotationB = 0f;
            
            float totalRotationTime = (360f / rotationSpeed) * rotationCount;
            float totalPatternTime = waitBeforeRotation + totalRotationTime;

            while (elapsed < totalPatternTime)
            {
                bool isPhase2 = elapsed > waitBeforeRotation;

                if (isPhase2)
                {
                    currentRotationA += rotationSpeed * fireRate;
                    if (reverseSecondCross) currentRotationB -= rotationSpeed * fireRate;
                    else currentRotationB += rotationSpeed * fireRate;
                }

                FireCross(boss, context, 45f + currentRotationA);

                if (isPhase2)
                {
                    FireCross(boss, context, 0f + currentRotationB);
                }

                yield return new WaitForSeconds(fireRate);
                elapsed += fireRate; 
            }

            yield return new WaitForSeconds(2f);
        }
        finally
        {
            // 🧹 1단계 쪼개기 복구 — 내부에서 이미 충분히 대기했으므로 즉시 복구
            if (playerCellD0 != null && subCellsD1 != null)
            {
                context.RevertTracked(playerCellD0, subCellsD1, immediate: true);
            }
        }
    }

    private void FireCross(MonoBehaviour boss, BossContext context, float baseAngle)
    {
        // 4발이 한 프레임에 동시 발사되므로 같은 SFX 4번을 한꺼번에 재생하면 채널이 잠식된다.
        // 첫 총알만 SFX를 재생하고 나머지 3발은 suppress한다.
        for (int i = 0; i < 4; i++)
        {
            float finalAngle = (i * 90f) + baseAngle;
            float dirX = Mathf.Cos(finalAngle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(finalAngle * Mathf.Deg2Rad);
            Vector2 direction = new Vector2(dirX, dirY);

            GameObject bulletObj = UnityEngine.Object.Instantiate(bulletPrefab, boss.transform.position, Quaternion.identity);
            context.Track(bulletObj); // 🌟 총알 트래킹 등록

            BulletController bullet = bulletObj.GetComponent<BulletController>();
            if (bullet != null) bullet.Initialize(direction, context.Grid, playSfx: i == 0);
        }
    }
}