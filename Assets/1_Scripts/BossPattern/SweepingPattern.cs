using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SweepingPattern : IBossPattern
{
    [Header("Settings")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int shotCount = 20;
    [SerializeField] private float sweepAngle = 120f;
    [SerializeField] private float fireInterval = 0.05f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 1단계 그리드 쪼개기 + 부채꼴 흩뿌리기");

        if (bulletPrefab == null) yield break;

        CellData playerCellD0 = ctx.GetSubdivideTargetExcludingPlayerAndBoss();
        List<CellData> subCellsD1 = null;

        try
        {
            // 1. 발밑 1단계 그리드 쪼개기
            if (playerCellD0 != null)
            {
                subCellsD1 = ctx.SubdivideTracked(playerCellD0);
            }

            yield return new WaitForSeconds(0.5f);

            // 2. 부채꼴 공격
            Vector2 forwardDir = Vector2.down;
            if (ctx.Player != null)
            {
                forwardDir = ((Vector2)ctx.Player.position - (Vector2)ctx.Boss.position).normalized;
            }

            float baseAngle = Mathf.Atan2(forwardDir.y, forwardDir.x) * Mathf.Rad2Deg;
            float startAngle = baseAngle - (sweepAngle / 2f);
            float angleStep = sweepAngle / (shotCount > 1 ? shotCount - 1 : 1);

            for (int i = 0; i < shotCount; i++)
            {
                float angle = startAngle + (angleStep * i);
                float rad = angle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

                GameObject bulletObj = Object.Instantiate(bulletPrefab, ctx.Boss.position, Quaternion.identity);
                ctx.Track(bulletObj); // 총알 추적

                var bc = bulletObj.GetComponent<BulletController>();
                if (bc != null) bc.Initialize(dir, ctx.Grid);

                yield return new WaitForSeconds(fireInterval);
            }
            
            yield return new WaitForSeconds(5.0f);
        }
        finally
        {
            // 3. 🧹 쪼갠 그리드 1단계만 복구 — 내부에서 이미 충분히 대기했으므로 즉시 복구
            if (playerCellD0 != null && subCellsD1 != null)
            {
                ctx.RevertTracked(playerCellD0, subCellsD1, immediate: true);
            }
        }
    }
}