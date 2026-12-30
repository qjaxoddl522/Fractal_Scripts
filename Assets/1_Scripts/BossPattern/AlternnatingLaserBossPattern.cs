using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스용 교차 레이저 패턴: 3갈래와 2갈래를 번갈아 가며 발사합니다.
/// </summary>
[System.Serializable]
public class AlternatingLaserBossPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject laserPrefab;
    [SerializeField] private int totalBurstCount = 6; // 총 발사 횟수 (A-B-A-B...)
    [SerializeField] private float timeBetweenBursts = 1.0f;

    [Header("Fire Type A (3-Way 추천)")]
    [SerializeField] private int countA = 3;
    [SerializeField] private float spreadAngleA = 40f;
    [SerializeField] private float angleOffsetA = 0f;

    [Header("Fire Type B (2-Way 추천)")]
    [SerializeField] private int countB = 2;
    [SerializeField] private float spreadAngleB = 30f;
    [SerializeField] private float angleOffsetB = 0f;

    [Header("Fractal Grid Settings")]
    [SerializeField] private bool useSubdivision = true;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (laserPrefab == null) yield break;

        // 1. 그리드 조작 (보스 전용 기믹)
        CellData playerCell = context.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCells = null;

        try
        {
            if (useSubdivision && playerCell != null)
            {
                subCells = context.SubdivideTracked(playerCell);
                yield return new WaitForSeconds(0.5f);
            }

            for (int i = 0; i < totalBurstCount; i++)
            {
                // 홀수/짝수에 따라 발사 타입 결정
                bool isTypeA = (i % 2 == 0);
                int currentCount = isTypeA ? countA : countB;
                float currentSpread = isTypeA ? spreadAngleA : spreadAngleB;
                float currentOffset = isTypeA ? angleOffsetA : angleOffsetB;

                // 플레이어 방향 계산
                Vector2 dirToPlayer = (context.Player.position - boss.transform.position).normalized;
                float baseAngle = Mathf.Atan2(dirToPlayer.y, dirToPlayer.x) * Mathf.Rad2Deg + currentOffset;

                // 부채꼴 형태로 레이저 발사
                float startAngle = baseAngle - (currentSpread / 2f);
                float angleStep = currentCount > 1 ? currentSpread / (currentCount - 1) : 0f;

                for (int j = 0; j < currentCount; j++)
                {
                    float finalAngle = startAngle + (angleStep * j);
                    Quaternion rotation = Quaternion.Euler(0, 0, finalAngle);

                    // 레이저 생성
                    GameObject laserObj = Object.Instantiate(laserPrefab, boss.transform.position, rotation);
                    
                    // 🌟 클린업 등록: 보스 사망 시 레이저도 즉시 삭제
                    context.Track(laserObj);

                    // 레이저 초기화 (스크립트가 있을 경우)
                    // AbsoluteLaser laser = laserObj.GetComponent<AbsoluteLaser>();
                    // if (laser != null) laser.Initialize(context.Grid);
                }

                yield return new WaitForSeconds(timeBetweenBursts);
            }
        }
        finally
        {
            // 2. 패턴 종료 혹은 사망 시 그리드 복구
            if (useSubdivision && playerCell != null && subCells != null)
            {
                context.RevertTracked(playerCell, subCells);
            }
        }
    }
}