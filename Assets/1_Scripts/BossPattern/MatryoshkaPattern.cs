using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class MatryoshkaPattern : IBossPattern
{
    [Header("Matryoshka Settings")]
    [SerializeField] private float prepareDelay = 1.0f;
    [SerializeField] private float patternDuration = 6.0f;
    
    [Header("Web Danmaku")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int webBulletCount = 30;
    [Tooltip("탄막이 생성되는 반경 배율 (값이 클수록 더 멀리서 좁혀옵니다)")]
    [SerializeField] private float spawnRadiusMultiplier = 1.5f;

    // ==========================================
    // [추가] 마트료시카 패턴 전용 탄막 속도 변수
    // ==========================================
    [Tooltip("거미줄 탄막의 이동 속도 (기본 총알보다 훨씬 느리게 설정)")]
    [SerializeField] private float webBulletSpeed = 2.5f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 마트료시카 (다중 차원 붕괴)");

        CellData playerCellD0 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        if (playerCellD0 == null) yield break;

        List<CellData> subCellsD1 = ctx.SubdivideTracked(playerCellD0);
        yield return new WaitForSeconds(0.2f);

        CellData playerCellD1 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD2 = null;

        if (playerCellD1 != null)
        {
            subCellsD2 = ctx.SubdivideTracked(playerCellD1);
        }

        yield return new WaitForSeconds(prepareDelay);

        FireWebDanmaku(ctx, playerCellD0.Bounds);

        yield return new WaitForSeconds(patternDuration);

        if (playerCellD1 != null && subCellsD2 != null)
        {
            ctx.RevertTracked(playerCellD1, subCellsD2);
        }

        ctx.RevertTracked(playerCellD0, subCellsD1);

        Debug.Log("마트료시카 패턴 종료");
    }

    private void FireWebDanmaku(BossContext ctx, Rect bounds)
    {
        if (bulletPrefab == null) return;

        float angleStep = 360f / webBulletCount;
        Vector2 center = bounds.center;
        float radius = bounds.width * spawnRadiusMultiplier;

        for (int i = 0; i < webBulletCount; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            Vector2 spawnPos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            Vector2 dir = (center - spawnPos).normalized;

            GameObject bulletObj = Object.Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
            ctx.Track(bulletObj);
            BulletController bullet = bulletObj.GetComponent<BulletController>();
            if (bullet != null)
            {
                // ==========================================
                // [수정] 방금 만든 customSpeed 자리에 webBulletSpeed를 꽂아줍니다.
                // ==========================================
                bullet.Initialize(dir, ctx.Grid, webBulletSpeed);
            }
        }
    }
}