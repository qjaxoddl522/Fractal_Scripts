using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class PrisonPattern : IBossPattern
{
    [Header("Prison")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float prepareDelay = 0.5f;
    [SerializeField] private float prisonLifeTime = 4f;

    [Tooltip("플레이어가 보스 셀 위에 있어 감옥을 못 만들 때 대신 실행할 패턴")]
    [SerializeReference] private IBossPattern fallbackPattern;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 차원 감옥!");

        if (ctx.Player == null) yield break;

        CellData playerCell = ctx.Grid.GetPlayerCurrentCell(ctx.Player);

        if (playerCell == null || playerCell == ctx.CenterCell)
        {
            if (fallbackPattern != null)
                yield return runner.StartCoroutine(fallbackPattern.Execute(runner, ctx));
            yield break;
        }

        List<CellData> subCells = ctx.SubdivideTracked(playerCell);
        yield return new WaitForSeconds(prepareDelay);

        FirePrisonBullets(ctx, playerCell.Bounds);
        yield return new WaitForSeconds(prisonLifeTime);

        ctx.RevertTracked(playerCell, subCells);
    }

    private void FirePrisonBullets(BossContext ctx, Rect bounds)
    {
        if (bulletPrefab == null) return;

        Vector2 center = bounds.center;
        Vector2[] spawnPoints = new Vector2[]
        {
            new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMax, bounds.yMin),
            new Vector2(bounds.xMin, bounds.yMax), new Vector2(bounds.xMax, bounds.yMax),
            new Vector2(center.x, bounds.yMin),    new Vector2(center.x, bounds.yMax),
            new Vector2(bounds.xMin, center.y),    new Vector2(bounds.xMax, center.y)
        };

        foreach (Vector2 point in spawnPoints)
        {
            Vector2 dir = (center - point).normalized;
            GameObject bulletObj = Object.Instantiate(bulletPrefab, point, Quaternion.identity);
            ctx.Track(bulletObj);
            BulletController bullet = bulletObj.GetComponent<BulletController>();
            if (bullet != null) bullet.Initialize(dir, ctx.Grid);
        }
    }
}
