using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class UnifiedBendingBossPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bendingBulletPrefab;
    [SerializeField] private int totalBullets = 60; 
    [SerializeField] private float fireRate = 0.01f;

    // 🌟 [수정] 인스펙터에서 슬라이더로 보이게 Range 추가
    [Header("Speed Control")]
    [Tooltip("탄환의 이동 속도입니다.")]
    [Range(0.1f, 20f)]
    [SerializeField] private float bulletSpeed = 5f; 

    [Header("Bending Settings")]
    [SerializeField] private float bendDelay = 1.5f;
    [SerializeField] private bool aimAtPlayer = true;

    [Header("Multi-Grid Settings")]
    [SerializeField] private bool useSubdivision = true;
    [Tooltip("플레이어 셀 외에 추가로 쪼갤 그리드 개수 (기본 1 = 총 2개 쪼갬)")]
    [SerializeField] private int extraSubdivisions = 1; 

    [Header("Sound")]
    [Tooltip("탄막 발사 시 재생할 SFX")]
    [SerializeField] private SoundManager.SFX fireSfx = SoundManager.SFX.BossBending;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour boss, BossContext context)
    {
        if (bendingBulletPrefab == null) yield break;

        List<CellData> parentCells = new List<CellData>();
        List<List<CellData>> subCellsList = new List<List<CellData>>();

        try
        {
            if (useSubdivision)
            {
                // 1. 플레이어 셀 확보
                CellData playerCell = context.GetSubdivideTargetExcludingPlayerAndBoss();
                if (playerCell != null) parentCells.Add(playerCell);

                // 2. 추가 랜덤 셀 확보
                var allActiveCells = context.Grid.AllCells;
                if (allActiveCells != null && allActiveCells.Count > 0)
                {
                    for (int i = 0; i < extraSubdivisions; i++)
                    {
                        CellData candidate = null;
                        for (int retry = 0; retry < 15; retry++)
                        {
                            int randomIndex = Random.Range(0, allActiveCells.Count);
                            candidate = allActiveCells[randomIndex];
                            if (candidate != null && !parentCells.Contains(candidate)) break;
                        }
                        if (candidate != null && !parentCells.Contains(candidate)) parentCells.Add(candidate);
                    }
                }

                // 3. 쪼개기 실행
                foreach (var parent in parentCells)
                {
                    var result = context.SubdivideTracked(parent);
                    if (result != null) subCellsList.Add(result);
                }
                yield return new WaitForSeconds(0.5f);
            }

            SoundManager.soundManager?.PlaySFX(fireSfx);

            float angleStep = 360f / totalBullets;
            for (int i = 0; i < totalBullets; i++)
            {
                float startAngle = i * angleStep;
                Vector2 direction = new Vector2(Mathf.Cos(startAngle * Mathf.Deg2Rad), Mathf.Sin(startAngle * Mathf.Deg2Rad));

                GameObject bulletObj = Object.Instantiate(bendingBulletPrefab, boss.transform.position, Quaternion.identity);
                context.Track(bulletObj); 

                BendingBulletController bullet = bulletObj.GetComponent<BendingBulletController>();
                if (bullet != null)
                {
                    float relativeBendAngle = 0f;
                    if (aimAtPlayer && context.Player != null)
                    {
                        Vector2 toPlayer = (context.Player.position - bulletObj.transform.position).normalized;
                        float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                        relativeBendAngle = Mathf.DeltaAngle(startAngle, targetAngle);
                    }
                    
                    // 🌟 5번째 인자로 bulletSpeed를 정확히 전달합니다.
                    bullet.InitializeBending(direction, context.Grid, bendDelay, relativeBendAngle, bulletSpeed);
                }

                if (i % 5 == 0) yield return new WaitForSeconds(fireRate);
            }

            yield return new WaitForSeconds(bendDelay + 5.0f);
        }
        finally
        {
            // 4. 복구 로직 — 패턴이 이미 bendDelay+2초 대기했으므로 즉시 복구
            for (int i = 0; i < parentCells.Count; i++)
            {
                if (i < subCellsList.Count) context.RevertTracked(parentCells[i], subCellsList[i], immediate: true);
            }
        }
    }
}