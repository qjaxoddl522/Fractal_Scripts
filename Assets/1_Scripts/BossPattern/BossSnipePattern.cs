using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SnipePattern : IBossPattern
{
    [Header("Snipe Settings")]
    [SerializeField] private GameObject snipeBulletPrefab;
    [SerializeField] private float aimDelay = 1.5f;
    [SerializeField] private float laserWidth = 0.05f;

    [Header("Multi-Shot Settings")]
    [Tooltip("연속 발사 횟수")]
    [SerializeField] private int shotCount = 3;
    [Tooltip("연속 발사 사이의 간격 (초)")]
    [SerializeField] private float shotInterval = 0.3f;

    [Header("Revert Timing")]
    [SerializeField] private float bossRevealDelay = 0.5f;
    [Tooltip("보스가 튀어나온 후, 나머지 안전지대가 유지되는 시간 (다음 패턴 지연)")]
    [SerializeField] private float fullRevertDelay = 4.0f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log($"패턴 시전: 초정밀 저격 ({shotCount}연발 텔레포트 저격)");

        Rect parent = ctx.CenterCell.ParentBounds;
        float subW = parent.width / 3f;
        float subH = parent.height / 3f;

        Vector2[] corners = new Vector2[4] {
            new Vector2(parent.xMin + subW * 0.5f, parent.yMin + subH * 0.5f),
            new Vector2(parent.xMax - subW * 0.5f, parent.yMin + subH * 0.5f),
            new Vector2(parent.xMin + subW * 0.5f, parent.yMax - subH * 0.5f),
            new Vector2(parent.xMax - subW * 0.5f, parent.yMax - subH * 0.5f)
        };

        Vector2[][] adjacents = new Vector2[4][] {
            new Vector2[] { new Vector2(parent.center.x, corners[0].y), new Vector2(corners[0].x, parent.center.y) },
            new Vector2[] { new Vector2(parent.center.x, corners[1].y), new Vector2(corners[1].x, parent.center.y) },
            new Vector2[] { new Vector2(parent.center.x, corners[2].y), new Vector2(corners[2].x, parent.center.y) },
            new Vector2[] { new Vector2(parent.center.x, corners[3].y), new Vector2(corners[3].x, parent.center.y) }
        };

        int bestCornerIdx = -1;
        float maxDist = -1f;

        Vector2 playerPos = ctx.Player != null ? (Vector2)ctx.Player.position : ctx.CenterCell.Bounds.center;

        for (int i = 0; i < 4; i++)
        {
            float dist = Vector2.Distance(playerPos, corners[i]);
            if (dist > maxDist)
            {
                maxDist = dist;
                bestCornerIdx = i;
            }
        }

        if (bestCornerIdx == -1) bestCornerIdx = Random.Range(0, 4);

        CellData targetCornerCell = ctx.Grid.GetCellAtPosition(corners[bestCornerIdx]);
        CellData targetAdj1Cell = ctx.Grid.GetCellAtPosition(adjacents[bestCornerIdx][0]);
        CellData targetAdj2Cell = ctx.Grid.GetCellAtPosition(adjacents[bestCornerIdx][1]);

        if (targetCornerCell == null || targetAdj1Cell == null || targetAdj2Cell == null) yield break;

        // 1단계 차원 분할
        List<CellData> d2_Corner = ctx.SubdivideTracked(targetCornerCell);
        List<CellData> d2_Adj1 = ctx.SubdivideTracked(targetAdj1Cell);
        List<CellData> d2_Adj2 = ctx.SubdivideTracked(targetAdj2Cell);

        // 2단계 차원 분할
        CellData centerOfCornerD2 = d2_Corner[4];
        List<CellData> d3_Corner = ctx.SubdivideTracked(centerOfCornerD2);

        CellData centerOfAdj1D2 = d2_Adj1[4];
        List<CellData> d3_Adj1 = ctx.SubdivideTracked(centerOfAdj1D2);

        CellData centerOfAdj2D2 = d2_Adj2[4];
        List<CellData> d3_Adj2 = ctx.SubdivideTracked(centerOfAdj2D2);

        CellData bossHideCell = d3_Corner[4];
        // [변경 전] ctx.Boss.position = bossHideCell.Bounds.center;
        // [변경 후] 지정된 시간(0.3초) 동안 목표를 향해 빠르게 슉! 이동합니다.
        yield return runner.StartCoroutine(MoveBossRoutine(ctx.Boss, bossHideCell.Bounds.center, 0.3f));

        // (이하 레이저 조준 로직 시작...)

        GameObject laserObj = new GameObject("SnipeAimLaser");
        LineRenderer line = laserObj.AddComponent<LineRenderer>();
        line.material = new Material(Shader.Find("Sprites/Default"));
        Color laserColor = new Color(1f, 0f, 0f, 0.4f);
        line.startColor = laserColor;
        line.endColor = laserColor;
        line.startWidth = laserWidth;
        line.endWidth = laserWidth;
        line.positionCount = 2;

        float aimTimer = 0f;
        while (aimTimer < aimDelay)
        {
            if (ctx.Player != null)
            {
                line.SetPosition(0, ctx.Boss.position);
                line.SetPosition(1, ctx.Player.position);
            }
            aimTimer += Time.deltaTime;
            yield return null;
        }
        Object.Destroy(laserObj);

        for (int i = 0; i < shotCount; i++)
        {
            if (snipeBulletPrefab != null && ctx.Player != null)
            {
                Vector2 dirToPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Boss.position).normalized;
                GameObject bulletObj = Object.Instantiate(snipeBulletPrefab, ctx.Boss.position, Quaternion.identity);
                bulletObj.GetComponent<BulletController>()?.Initialize(dirToPlayer, ctx.Grid);
            }

            if (i < shotCount - 1)
            {
                yield return new WaitForSeconds(shotInterval);
            }
        }

        yield return new WaitForSeconds(bossRevealDelay);

        // ==========================================
        // [핵심 변경] 보스가 튀어나올 때 2중 하위(Depth 3)와 바로 하위(Depth 2)를 동시에 해제합니다.
        // ==========================================
        ctx.RevertTracked(centerOfCornerD2, d3_Corner, immediate: true);
        ctx.RevertTracked(targetCornerCell, d2_Corner, immediate: true);

        if (fullRevertDelay > 0f) yield return new WaitForSeconds(fullRevertDelay);

        // 나머지 인접 타일(함정) 복구
        ctx.RevertTracked(centerOfAdj1D2, d3_Adj1, immediate: true);
        ctx.RevertTracked(centerOfAdj2D2, d3_Adj2, immediate: true);

        ctx.RevertTracked(targetAdj1Cell, d2_Adj1, immediate: true);
        ctx.RevertTracked(targetAdj2Cell, d2_Adj2, immediate: true);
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