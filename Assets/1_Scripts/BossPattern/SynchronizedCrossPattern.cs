using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SynchronizedCrossPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int shotCountPerArm = 15;   // 한 가닥(팔)당 발사할 탄환 수
    [SerializeField] private float fireRate = 0.1f;      // 발사 간격

    [Header("Movement Settings")]
    [Tooltip("십자 모양의 시작 각도")]
    [SerializeField] private float baseAngle = 0f;       
    [SerializeField] private float waitTime = 1.2f;      // 첫 발사 후 정지까지 걸리는 시간
    [SerializeField] private float rotateAngle = 90f;    // 정지 후 틀어버릴 각도
    [SerializeField] private float stopDuration = 0.5f;  // 정지해 있는 시간

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (bulletPrefab == null) yield break;

        // 🌟 1단계 그리드 가두기 준비
        CellData playerCellD0 = context.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;
        List<BendingBulletController> spawnedBullets = new List<BendingBulletController>();

        try
        {
            // 1. 발밑 가두기 연출
            if (playerCellD0 != null)
            {
                subCellsD1 = context.SubdivideTracked(playerCellD0);
            }
            yield return new WaitForSeconds(0.5f);

            // 2. 십자(Cross) 모양 탄환 발사 단계
            // 4개 방향(0, 90, 180, 270)으로 동시에 루틴 실행
            Coroutine spawnRoutine = boss.StartCoroutine(SpawnRoutine(boss, context, spawnedBullets));
            
            // 모든 탄환이 발사될 때까지 기다리지 않고, 이동 시간에 맞춰 대기
            yield return new WaitForSeconds(waitTime);

            // 3. 동기화 액션: 모든 탄환 일시 정지
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.IsMoving = false;
            }

            // 4. 잠시 멈춘 상태에서 각도 변경 (위협 연출)
            yield return new WaitForSeconds(stopDuration);
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.ChangeDirection(rotateAngle);
            }

            // 5. 다시 이동 시작 (플레이어를 향해 덮침)
            foreach (var bullet in spawnedBullets)
            {
                if (bullet != null) bullet.IsMoving = true;
            }
            
            yield return new WaitForSeconds(2.0f); // 탄막이 화면 밖으로 나갈 시간 대기
        }
        finally
        {
            // 🧹 보스 사망 시에도 그리드는 반드시 원래대로 복구
            if (playerCellD0 != null && subCellsD1 != null)
            {
                context.RevertTracked(playerCellD0, subCellsD1);
            }
            Debug.Log("십자 동기화 패턴 종료 및 클린업 완료");
        }
    }

    private IEnumerator SpawnRoutine(MonoBehaviour boss, BossContext context, List<BendingBulletController> list)
    {
        for (int i = 0; i < shotCountPerArm; i++)
        {
            // 0도, 90도, 180도, 270도 방향으로 4개씩 동시에 생성
            list.Add(CreateBullet(boss, context, baseAngle));
            list.Add(CreateBullet(boss, context, baseAngle + 90f));
            list.Add(CreateBullet(boss, context, baseAngle + 180f));
            list.Add(CreateBullet(boss, context, baseAngle + 270f));
            
            yield return new WaitForSeconds(fireRate);
        }
    }

    private BendingBulletController CreateBullet(MonoBehaviour boss, BossContext context, float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        GameObject obj = Object.Instantiate(bulletPrefab, boss.transform.position, Quaternion.identity);
        
        // 🌟 [핵심] 보스가 죽으면 총알이 다 지워지도록 컨텍스트에 등록
        context.Track(obj); 

        var bullet = obj.GetComponent<BendingBulletController>();
        if (bullet != null)
        {
            // 초기 발사 시에는 자동 꺾임을 0으로 설정하여 수동 제어 모드로 초기화
            bullet.InitializeBending(dir, context.Grid, 0f, 0f);
        }
        
        return bullet;
    }
}