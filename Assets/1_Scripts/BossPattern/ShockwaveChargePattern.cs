using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class ShockwaveChargePattern : IBossPattern
{
    [Header("Fractal Setup")]
    [Tooltip("패턴 시작 시 분할할 셀 수 (중앙/보스/플레이어 제외)")]
    [SerializeField] private int subdivideCount = 3;
    [Tooltip("분할 깊이 단계 (1 = 1차 분할만, 2 = 2차까지)")]
    [SerializeField] private int subdivideDepthLevels = 1;
    [Tooltip("분할 후 돌진 전까지 대기 시간")]
    [SerializeField] private float subdivideDelay = 0.5f;

    [Header("Charge Settings")]
    [Tooltip("돌진 속도 (등속, 벽에 닿을 때까지 감속 없음)")]
    [SerializeField] private float chargeSpeed = 80f;
    [Tooltip("돌진 최대 지속 시간 (안전장치)")]
    [SerializeField] private float maxChargeDuration = 10f;

    [Header("Shockwave")]
    [Tooltip("보스 충격파 프리팹 (BossShockwaveController 포함)")]
    [SerializeField] private GameObject shockwavePrefab;
    [Tooltip("외벽 충돌 시 충격파 기본 반경")]
    [SerializeField] private float baseShockwaveRadius = 8f;
    [Tooltip("depth당 충격파 축소 비율 (3 = 프랙탈 스케일)")]
    [SerializeField] private float shockwaveDepthScale = 3f;
    [Tooltip("충격파 데미지")]
    [SerializeField] private int shockwaveDamage = 1;

    [Header("Wall Stun")]
    [Tooltip("벽 충돌 후 보스가 멈추는 시간 (반격 기회)")]
    [SerializeField] private float wallStunDuration = 1.5f;
    [Tooltip("스턴 중 보스에 표시할 이펙트 프리팹")]
    [SerializeField] private GameObject stunEffectPrefab;

    [Header("Camera Shake")]
    [Tooltip("벽 충돌 시 화면 비율 기준 흔들림 크기 (0.05 = 화면 5%)")]
    [SerializeField] private float wallShakeScreenRatio = 0.04f;
    [Tooltip("흔들림 지속 시간")]
    [SerializeField] private float wallShakeDuration = 0.25f;
    [Tooltip("초당 흔들림 횟수")]
    [SerializeField] private float wallShakeFrequency = 30f;

    [Header("Indicator Settings")]
    [SerializeField] private float indicatorWidth = 1.2f;
    [SerializeField] private Color indicatorColor = new Color(1f, 0.3f, 0f, 0.8f);

    [Header("Aim Settings")]
    [SerializeField] private float aimAngularAcceleration = 200f;
    [SerializeField] private float aimMaxAngularSpeed = 360f;

    [Header("Timing")]
    [SerializeField] private float aimDuration = 1.5f;
    [SerializeField] private float lockDuration = 0.4f;
    [SerializeField] private float lockFlashRate = 10f;

    [Header("Damage")]
    [SerializeField] private int contactDamage = 1;

    [Header("Sound")]
    [Tooltip("돌진 시작 시 재생할 SFX")]
    [SerializeField] private SoundManager.SFX chargeSfx = SoundManager.SFX.BossShockwaveCharge;
    [Tooltip("충격파 발생 시 재생할 SFX")]
    [SerializeField] private SoundManager.SFX shockwaveSfx = SoundManager.SFX.BossShockwave;

    [Header("Flow")]
    [SerializeField] private float postPatternKeepTime = 3.0f;
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        if (ctx.Boss == null || ctx.Player == null) yield break;

        Rect arenaRect = ctx.Grid.MapBounds;
        RunOrchestrator orchestrator = Object.FindFirstObjectByType<RunOrchestrator>();
        if (orchestrator != null && orchestrator.IsCombatArenaLocked)
            arenaRect = orchestrator.CurrentArenaWorldRect;

        FractalScaler fractal = ctx.Boss.GetComponent<FractalScaler>();
        float baseMultiplier = fractal != null ? fractal.CurrentMultiplier : 1f;
        float padding = baseMultiplier * 0.4f;
        float baseWidth = indicatorWidth * baseMultiplier;
        int baseDepth = ctx.CenterCell != null ? ctx.CenterCell.Depth : 0;

        BossController bossCtrl = ctx.Boss.GetComponent<BossController>();

        // ==========================================
        // Phase 0 — 프랙탈 셀 사전 분할
        // ==========================================
        List<CellData> dividedParents = new List<CellData>();
        List<List<CellData>> dividedChildLists = new List<List<CellData>>();
        List<CellData> subDividedParents = new List<CellData>();
        List<List<CellData>> subDividedChildLists = new List<List<CellData>>();

        if (ctx.CenterCell != null)
        {
            List<CellData> roomCells = ctx.Grid.GetCellsInParentBounds(
                ctx.CenterCell.ParentBounds, ctx.CenterCell.Depth);

            CellData[] orderedCells = new CellData[9];
            Rect parent = ctx.CenterCell.ParentBounds;
            float subW = parent.width / 3f;
            float subH = parent.height / 3f;

            foreach (var cell in roomCells)
            {
                int col = Mathf.Clamp(Mathf.FloorToInt((cell.Bounds.center.x - parent.xMin) / subW), 0, 2);
                int row = Mathf.Clamp(Mathf.FloorToInt((cell.Bounds.center.y - parent.yMin) / subH), 0, 2);
                orderedCells[row * 3 + col] = cell;
            }

            CellData currentBossCell = ctx.Grid.GetCellAtPosition(ctx.Boss.position);
            CellData currentPlayerCell = ctx.Player != null
                ? ctx.Grid.GetCellAtPosition(ctx.Player.position) : null;

            List<int> validIndices = new List<int>();
            for (int i = 0; i < 9; i++)
            {
                if (i == 4) continue;
                if (orderedCells[i] == null) continue;
                if (orderedCells[i] == currentBossCell) continue;
                if (orderedCells[i] == currentPlayerCell) continue;
                validIndices.Add(i);
            }

            int toSubdivide = Mathf.Min(subdivideCount, validIndices.Count);
            ShuffleList(validIndices);

            for (int i = 0; i < toSubdivide; i++)
            {
                CellData chosen = orderedCells[validIndices[i]];
                List<CellData> children = ctx.SubdivideTracked(chosen);
                if (children == null) continue;

                dividedParents.Add(chosen);
                dividedChildLists.Add(children);

                if (subdivideDepthLevels >= 2)
                {
                    List<int> subIndices = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
                    ShuffleList(subIndices);
                    int subCount = Mathf.Min(3, subIndices.Count);
                    for (int j = 0; j < subCount; j++)
                    {
                        CellData subChild = children[subIndices[j]];
                        List<CellData> grandChildren = ctx.SubdivideTracked(subChild);
                        if (grandChildren != null)
                        {
                            subDividedParents.Add(subChild);
                            subDividedChildLists.Add(grandChildren);
                        }
                    }
                }
            }
        }

        if (subdivideDelay > 0f)
            yield return new WaitForSeconds(subdivideDelay);

        // ==========================================
        // Phase 1 — 조준 (Aim): 가속 선회로 플레이어 추적
        // ==========================================
        if (ctx.Boss == null || ctx.Player == null) { RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists); yield break; }

        GameObject indicatorObj = new GameObject("ShockwaveChargeIndicator");
        ctx.Track(indicatorObj);

        LineRenderer line = indicatorObj.AddComponent<LineRenderer>();
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.useWorldSpace = true;
        line.sortingOrder = 1;
        line.numCornerVertices = 5;
        line.numCapVertices = 0;

        Vector2 toPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Boss.position).normalized;
        float aimAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
        float angularSpeed = 0f;

        float aimTimer = 0f;
        while (aimTimer < aimDuration)
        {
            if (ctx.Boss == null || ctx.Player == null)
            {
                DestroyObj(indicatorObj);
                RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists);
                yield break;
            }

            toPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Boss.position).normalized;
            float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            float angleDiff = Mathf.DeltaAngle(aimAngle, targetAngle);
            float sign = Mathf.Sign(angleDiff);

            angularSpeed = Mathf.Min(
                angularSpeed + aimAngularAcceleration * Time.deltaTime,
                aimMaxAngularSpeed);

            float step = angularSpeed * Time.deltaTime;
            if (step >= Mathf.Abs(angleDiff))
            {
                aimAngle = targetAngle;
                angularSpeed = 0f;
            }
            else
            {
                aimAngle += sign * step;
            }

            float rad = aimAngle * Mathf.Deg2Rad;
            Vector2 aimDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            ctx.Boss.rotation = Quaternion.Euler(0f, 0f, aimAngle);

            DrawIndicator(line, ctx.Boss.position, aimDir, indicatorColor,
                arenaRect, baseMultiplier, padding, baseWidth, ctx.Grid, baseDepth);

            aimTimer += Time.deltaTime;
            yield return null;
        }

        // ==========================================
        // Phase 2 — 방향 고정 + 깜빡임 (Lock)
        // ==========================================
        if (ctx.Boss == null || ctx.Player == null)
        {
            DestroyObj(indicatorObj);
            RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists);
            yield break;
        }

        float lockRad = aimAngle * Mathf.Deg2Rad;
        Vector2 chargeDir = new Vector2(Mathf.Cos(lockRad), Mathf.Sin(lockRad));

        float lockTimer = 0f;
        while (lockTimer < lockDuration)
        {
            if (ctx.Boss == null)
            {
                DestroyObj(indicatorObj);
                RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists);
                yield break;
            }

            float flash = Mathf.Sin(lockTimer * lockFlashRate * Mathf.PI * 2f);
            float alpha = flash > 0f ? indicatorColor.a : indicatorColor.a * 0.15f;
            Color flashColor = new Color(indicatorColor.r, indicatorColor.g, indicatorColor.b, alpha);

            DrawIndicator(line, ctx.Boss.position, chargeDir, flashColor,
                arenaRect, baseMultiplier, padding, baseWidth, ctx.Grid, baseDepth);

            lockTimer += Time.deltaTime;
            yield return null;
        }

        DestroyObj(indicatorObj);

        // ==========================================
        // Phase 3 — 돌진 (벽까지 직진, 충돌 시 정지 + 충격파)
        // ==========================================
        if (ctx.Boss == null)
        {
            RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists);
            yield break;
        }

        SoundManager.soundManager?.PlaySFX(chargeSfx);
        if (bossCtrl != null) bossCtrl.SetContactDamage(true);

        float chargeTimer = 0f;
        bool hitWall = false;
        int hitDepth = baseDepth;
        Vector2 hitPosition = ctx.Boss.position;

        Quaternion originalRotation = ctx.Boss.rotation;
        float dirAngle = Mathf.Atan2(chargeDir.y, chargeDir.x) * Mathf.Rad2Deg;
        ctx.Boss.rotation = Quaternion.Euler(0f, 0f, dirAngle);

        while (chargeTimer < maxChargeDuration && !hitWall)
        {
            if (ctx.Boss == null) break;

            float dt = Time.deltaTime;
            float frameDist = chargeSpeed * baseMultiplier * dt;
            Vector2 bossPos = ctx.Boss.position;
            Vector2 delta = chargeDir * frameDist;

            CellData currentCell = ctx.Grid.GetCellAtPosition(bossPos);
            float cellHitT;
            int cellHitDepth;
            RaycastCellWall(bossPos, delta, currentCell, arenaRect, padding, baseDepth, out cellHitT, out cellHitDepth);

            if (cellHitT < 1f)
            {
                hitPosition = bossPos + delta * cellHitT;
                ctx.Boss.position = (Vector3)hitPosition;

                hitDepth = fractal != null && fractal.CurrentCell != null
                    ? fractal.CurrentCell.Depth : baseDepth;

                hitWall = true;
            }
            else
            {
                ctx.Boss.position = (Vector3)(bossPos + delta);
            }

            if (!hitWall && ctx.Player != null)
            {
                float hitRadius = padding + baseMultiplier * 0.1f;
                if (Vector2.Distance(ctx.Boss.position, ctx.Player.position) < hitRadius)
                {
                    PlayerFractalHealth health = ctx.Player.GetComponent<PlayerFractalHealth>();
                    if (health != null) health.TakeDamage(contactDamage);
                }
            }

            chargeTimer += dt;
            yield return null;
        }

        if (bossCtrl != null) bossCtrl.SetContactDamage(false);

        if (ctx.Boss != null)
            ctx.Boss.rotation = originalRotation;

        // ==========================================
        // 카메라 흔들림 — orthographicSize 기준으로 직접 흔들기
        // ==========================================
        if (hitWall)
        {
            runner.StartCoroutine(WallShakeCoroutine(wallShakeScreenRatio, wallShakeDuration, wallShakeFrequency));
        }

        // ==========================================
        // 충격파 발생
        // ==========================================
        if (hitWall && shockwavePrefab != null && ctx.Boss != null)
        {
            SoundManager.soundManager?.PlaySFX(shockwaveSfx);

            int depthDiff = hitDepth - baseDepth;
            float radius = baseShockwaveRadius * Mathf.Pow(1f / shockwaveDepthScale, depthDiff);
            radius *= baseMultiplier;

            GameObject swObj = Object.Instantiate(shockwavePrefab, hitPosition, Quaternion.identity);
            ctx.Track(swObj);

            BossShockwaveController bossSw = swObj.GetComponent<BossShockwaveController>();
            if (bossSw != null)
            {
                bossSw.Initialize(radius, shockwaveDamage);
            }
        }

        // ==========================================
        // Phase 4 — 벽 스턴 (반격 기회) + 정리
        // ==========================================
        GameObject stunFx = null;
        if (hitWall && stunEffectPrefab != null && ctx.Boss != null)
        {
            stunFx = Object.Instantiate(stunEffectPrefab, ctx.Boss.position, Quaternion.identity, ctx.Boss);
        }

        if (hitWall && wallStunDuration > 0f)
            yield return new WaitForSeconds(wallStunDuration);

        if (postPatternKeepTime > 0f)
            yield return new WaitForSeconds(postPatternKeepTime);

        if (stunFx != null)
            Object.Destroy(stunFx);

        RevertAll(ctx, dividedParents, dividedChildLists, subDividedParents, subDividedChildLists);
    }

    // ==========================================
    // 카메라 직접 흔들기 — orthographicSize 비례로 depth 무관 동일 체감
    // ==========================================
    private IEnumerator WallShakeCoroutine(float screenRatio, float duration, float frequency)
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;

        Transform camT = cam.transform;
        Vector3 originalPos = camT.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float magnitude = cam.orthographicSize * screenRatio;
            float decay = 1f - (elapsed / duration);
            float offset = Mathf.Sin(elapsed * frequency * Mathf.PI * 2f) * magnitude * decay;

            Vector3 pos = camT.position;
            pos.x = originalPos.x + offset;
            pos.y = originalPos.y + offset * 0.7f;
            camT.position = pos;

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    // ==========================================
    // 벽 충돌 감지: 아레나 외벽만 판정, 내부 경계는 모두 통과
    // ==========================================
    private void RaycastCellWall(Vector2 pos, Vector2 delta, CellData currentCell,
        Rect arenaRect, float padding, int baseDepth,
        out float hitT, out int hitDepth)
    {
        hitT = RaycastPaddedRect(pos, delta, arenaRect, padding);
        hitDepth = baseDepth;
    }

    // ==========================================
    // 인디케이터: 보스 위치에서 벽까지의 등속 직선
    // ==========================================
    private void DrawIndicator(LineRenderer line, Vector3 ownerPos,
        Vector2 dir, Color color, Rect arenaRect,
        float multiplier, float padding, float width,
        GridManager grid, int baseDepth)
    {
        CellData ownerCell = grid.GetCellAtPosition(ownerPos);
        int enemyDepth = ownerCell != null ? ownerCell.Depth : 0;

        Vector2 pos = ownerPos;
        float maxDist = chargeSpeed * multiplier * maxChargeDuration;
        Vector2 delta = dir * maxDist;

        float cellHitT;
        int cellHitDepth;
        RaycastCellWall(pos, delta, ownerCell, arenaRect, padding, baseDepth, out cellHitT, out cellHitDepth);

        Vector2 endPos = pos + delta * Mathf.Min(cellHitT, 1f);
        float totalDist = Vector2.Distance(pos, endPos);
        if (totalDist < 0.001f) totalDist = 0.001f;

        const int segments = 16;
        int count = segments + 1;

        line.positionCount = count;
        line.startColor = color;
        line.endColor = color;
        line.widthMultiplier = 1f;

        Keyframe[] keys = new Keyframe[count];
        for (int i = 0; i < count; i++)
        {
            float frac = (float)i / segments;
            Vector3 p = Vector3.Lerp(ownerPos, (Vector3)endPos, frac);
            line.SetPosition(i, p);

            CellData cell = grid.GetCellAtPosition(p);
            int depth = cell != null ? cell.Depth : 0;
            float w = (i == count - 1) ? 0f : width * Mathf.Pow(3f, enemyDepth - depth);

            keys[i] = new Keyframe(frac, w);
        }

        line.widthCurve = new AnimationCurve(keys);
    }

    private static float RaycastPaddedRect(Vector2 pos, Vector2 delta, Rect rect, float padding)
    {
        float t = 1f;
        float xMin = rect.xMin + padding;
        float xMax = rect.xMax - padding;
        float yMin = rect.yMin + padding;
        float yMax = rect.yMax - padding;

        if (delta.x > 0.0001f)
        {
            float tx = (xMax - pos.x) / delta.x;
            if (tx > 0f && tx < t) t = tx;
        }
        else if (delta.x < -0.0001f)
        {
            float tx = (xMin - pos.x) / delta.x;
            if (tx > 0f && tx < t) t = tx;
        }

        if (delta.y > 0.0001f)
        {
            float ty = (yMax - pos.y) / delta.y;
            if (ty > 0f && ty < t) t = ty;
        }
        else if (delta.y < -0.0001f)
        {
            float ty = (yMin - pos.y) / delta.y;
            if (ty > 0f && ty < t) t = ty;
        }

        return t;
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private static void RevertAll(BossContext ctx,
        List<CellData> parents, List<List<CellData>> childLists,
        List<CellData> subParents, List<List<CellData>> subChildLists)
    {
        for (int i = 0; i < subParents.Count; i++)
            ctx.RevertTracked(subParents[i], subChildLists[i], immediate: true);
        for (int i = 0; i < parents.Count; i++)
            ctx.RevertTracked(parents[i], childLists[i], immediate: true);
    }

    private static void DestroyObj(GameObject obj)
    {
        if (obj != null) Object.Destroy(obj);
    }
}
