using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SynchronizedDualPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int pairCount = 15;        // 총 몇 쌍을 쏠 것인가
    [SerializeField] private float fireRate = 0.1f;     // 발사 간격

    [Header("Movement Settings")]
    [SerializeField] private float baseAngle = 0f;      // 발사 시작 각도 (양옆)
    [SerializeField] private float waitTime = 1.0f;     // 첫 발사 후 정지까지 걸리는 시간
    [SerializeField] private float rotateAngle = 90f;   // 정지 후 꺾일 각도
    [SerializeField] private float stopDuration = 0.5f; // 정지해 있는 시간

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (bulletPrefab == null) yield break;

        // 🌟 1단계 쪼개기 변수
        CellData playerCellD0 = context.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        List<BendingBulletController> spawnedBullets = new List<BendingBulletController>();

        try
        {
            if (playerCellD0 != null)
            {
                subCellsD1 = context.SubdivideTracked(playerCellD0);
            }
            yield return new WaitForSeconds(0.5f);

            // 1. 탄환 발사 단계
            Coroutine spawnRoutine = boss.StartCoroutine(SpawnRoutine(boss, context, spawnedBullets));
            
            yield return new WaitForSeconds(waitTime);

            // 2. 모든 탄환 이동 멈춤
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.IsMoving = false;
            }

            // 3. 잠시 멈춘 상태에서 각도 변경
            yield return new WaitForSeconds(stopDuration);
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.ChangeDirection(rotateAngle);
            }

            // 4. 다시 이동 시작
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.IsMoving = true;
            }
            
            yield return new WaitForSeconds(1.5f); // 탄막 날아갈 시간 대기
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

    private IEnumerator SpawnRoutine(MonoBehaviour boss, BossContext context, List<BendingBulletController> list)
    {
        for (int i = 0; i < pairCount; i++)
        {
            list.Add(CreateBullet(boss, context, baseAngle));
            list.Add(CreateBullet(boss, context, baseAngle + 180f));
            yield return new WaitForSeconds(fireRate);
        }
    }

    private BendingBulletController CreateBullet(MonoBehaviour boss, BossContext context, float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        GameObject obj = Object.Instantiate(bulletPrefab, boss.transform.position, Quaternion.identity);
        context.Track(obj); // 🌟 트래킹 등록

        var bullet = obj.GetComponent<BendingBulletController>();
        if (bullet != null) bullet.InitializeBending(dir, context.Grid, 0f, 0f);
        
        return bullet;
    }
}