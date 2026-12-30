using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DualStraightBendingPattern : IBossPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bendingBulletPrefab;
    [SerializeField] private int initialCountPerWave = 10;
    [SerializeField] private float timeBetweenWaves = 1.0f;
    [SerializeField] private float timeBetweenBullets = 0.1f;

    [Header("Bending Settings")]
    [SerializeField] private float bendDelay = 1.0f;
    [SerializeField] private float bendAngle = 90f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 양방향 직선 후 직각 꺾임");

        if (bendingBulletPrefab == null) yield break;

        // 🌟 1단계 쪼개기 변수
        CellData playerCellD0 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        try
        {
            if (playerCellD0 != null)
            {
                subCellsD1 = ctx.SubdivideTracked(playerCellD0);
            }
            yield return new WaitForSeconds(0.5f);

            Vector2 bossPos = ctx.Boss.position;

            // 1. 왼쪽 발사
            for (int i = 0; i < initialCountPerWave; i++)
            {
                Vector2 direction = Vector2.left;
                GameObject bulletObj = Object.Instantiate(bendingBulletPrefab, bossPos, Quaternion.identity);
                ctx.Track(bulletObj); // 🌟 트래킹 등록

                var bullet = bulletObj.GetComponent<BendingBulletController>();
                if (bullet != null) bullet.InitializeBending(direction, ctx.Grid, bendDelay, bendAngle);

                yield return new WaitForSeconds(timeBetweenBullets);
            }

            yield return new WaitForSeconds(timeBetweenWaves);

            // 2. 오른쪽 발사
            for (int i = 0; i < initialCountPerWave; i++)
            {
                Vector2 direction = Vector2.right;
                GameObject bulletObj = Object.Instantiate(bendingBulletPrefab, bossPos, Quaternion.identity);
                ctx.Track(bulletObj); // 🌟 트래킹 등록

                var bullet = bulletObj.GetComponent<BendingBulletController>();
                if (bullet != null) bullet.InitializeBending(direction, ctx.Grid, bendDelay, bendAngle);

                yield return new WaitForSeconds(timeBetweenBullets);
            }
            
            yield return new WaitForSeconds(1.0f);
        }
        finally
        {
            // 🧹 1단계 쪼개기 복구
            if (playerCellD0 != null && subCellsD1 != null)
            {
                ctx.RevertTracked(playerCellD0, subCellsD1);
            }
        }
    }
}