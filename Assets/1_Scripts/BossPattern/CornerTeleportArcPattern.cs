using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class CornerTeleportArcPattern : IBossPattern
{
    [Header("Danmaku Settings")]
    [SerializeField] private GameObject bossBulletPrefab;
    [SerializeField] private int arcBulletCount = 15;
    [Tooltip("탄막을 퍼뜨릴 부채꼴 전체 각도 (기본 90도)")]
    [SerializeField] private float arcSpreadAngle = 90f;

    [Header("Timing")]
    [Tooltip("방이 쪼개진 후 탄막 발사 전까지 플레이어에게 주어지는 대피 시간")]
    [SerializeField] private float evasionGraceTime = 1.5f;
    [Tooltip("순간이동 후 탄막을 쏘기 전 아주 짧은 경고 시간")]
    [SerializeField] private float teleportAttackDelay = 0.2f;
    [SerializeField] private float cornerWaitTime = 0.6f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 1 시전: 모서리 순간이동 & 방사 탄막");

        // 중앙 셀을 쪼개서 대피처 생성
        List<CellData> depth5Cells = ctx.SubdivideTracked(ctx.CenterCell);
        Vector2 centerPos = ctx.CenterCell.Bounds.center;

        yield return new WaitForSeconds(evasionGraceTime);

        // 4개의 모서리 좌표 계산 (1, 3, 7, 9번 위치)
        Rect parent = ctx.CenterCell.ParentBounds;
        float subW = parent.width / 3f;
        float subH = parent.height / 3f;
        Vector2[] cornerPositions = new Vector2[4]
        {
            new Vector2(parent.xMin + subW * 0.5f, parent.yMax - subH * 0.5f), // 7
            new Vector2(parent.xMax - subW * 0.5f, parent.yMax - subH * 0.5f), // 9
            new Vector2(parent.xMax - subW * 0.5f, parent.yMin + subH * 0.5f), // 3
            new Vector2(parent.xMin + subW * 0.5f, parent.yMin + subH * 0.5f)  // 1
        };

        // 보스 위치에서 가장 가까운 코너 찾기
        int startIndex = 0;
        float minDistance = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            float dist = Vector2.Distance(ctx.Boss.position, cornerPositions[i]);
            if (dist < minDistance) { minDistance = dist; startIndex = i; }
        }

        bool isClockwise = Random.value > 0.5f;

        for (int i = 0; i < 4; i++)
        {
            int cornerIndex = isClockwise ? (startIndex + i) % 4 : (startIndex - i + 4) % 4;
            Vector2 targetCorner = cornerPositions[cornerIndex];

            // [변경 전] ctx.Boss.position = targetCorner;
            // [변경 후] 각 코너를 향해 0.25초만에 쾌속 이동합니다. (거리 상관없이 시간 고정!)
            yield return runner.StartCoroutine(MoveBossRoutine(ctx.Boss, targetCorner, 0.25f));
            yield return new WaitForSeconds(teleportAttackDelay);

            FireArcDanmaku(ctx, centerPos);
            yield return new WaitForSeconds(cornerWaitTime);
        }

        yield return new WaitForSeconds(1.5f);
        ctx.RevertTracked(ctx.CenterCell, depth5Cells, immediate: true);
    }

    private void FireArcDanmaku(BossContext ctx, Vector2 targetCenter)
    {
        if (bossBulletPrefab == null) return;

        Vector2 dirToTarget = (targetCenter - (Vector2)ctx.Boss.position).normalized;
        float centerAngle = Mathf.Atan2(dirToTarget.y, dirToTarget.x) * Mathf.Rad2Deg;

        float startAngle = centerAngle - (arcSpreadAngle * 0.5f);
        float angleStep = arcBulletCount > 1 ? arcSpreadAngle / (arcBulletCount - 1) : 0f;

        for (int i = 0; i < arcBulletCount; i++)
        {
            float currentAngle = startAngle + (angleStep * i);
            Vector2 bulletDir = new Vector2(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad));

            GameObject bulletObj = Object.Instantiate(bossBulletPrefab, ctx.Boss.position, Quaternion.identity);
            BulletController bullet = bulletObj.GetComponent<BulletController>();
            if (bullet != null) bullet.Initialize(bulletDir, ctx.Grid);
        }
    }

    // ==========================================
    // [도착 시간 고정 이동 로직] 
    // 거리가 멀면 엄청 빠르게, 거리가 짧으면 스무스하게 도착합니다.
    // ==========================================
    private IEnumerator MoveBossRoutine(Transform boss, Vector3 targetPos, float duration)
    {
        Vector3 startPos = boss.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            // SmoothStep을 사용하여 처음과 끝을 부드럽게 가감속 처리 (텔레포트처럼 빠르지만 부드러운 느낌)
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            boss.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        boss.position = targetPos; // 오차 보정
    }
}