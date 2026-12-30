using System.Collections;
using UnityEngine;

public enum ChargeAimMode
{
    Instant,
    Gradual,
    Accelerating
}

[System.Serializable]
public class ChargePattern : IEnemyPattern
{
    [Header("Aim Mode")]
    [Tooltip("Instant: 매 프레임 즉시 플레이어를 가리킴. Gradual: 일정 각속도로 선회. Accelerating: 각속도가 점점 빨라지는 가속 선회")]
    [SerializeField] private ChargeAimMode aimMode = ChargeAimMode.Instant;
    [Tooltip("Gradual 모드의 조준 선회 속도 (도/초)")]
    [SerializeField] private float aimRotationSpeed = 180f;
    [Tooltip("Accelerating 모드의 각가속도 (도/초²)")]
    [SerializeField] private float aimAngularAcceleration = 200f;
    [Tooltip("Accelerating 모드의 최대 각속도 (도/초)")]
    [SerializeField] private float aimMaxAngularSpeed = 360f;

    [Header("Charge Settings")]
    [Tooltip("돌진 초기 속도")]
    [SerializeField] private float chargeSpeed = 100f;
    [Tooltip("감속 계수 (높을수록 빨리 멈춤)")]
    [SerializeField] private float chargeDrag = 4f;
    [Tooltip("이 속도 이하면 돌진 정지")]
    [SerializeField] private float stopThreshold = 0.5f;
    [Tooltip("돌진 최대 지속 시간 (안전장치)")]
    [SerializeField] private float maxChargeDuration = 10f;

    [Header("Bounce Settings")]
    [Tooltip("아레나 경계(빨간 벽) 충돌 시 속도 감쇠 비율")]
    [SerializeField] private float bounceSpeedDecay = 0.7f;
    [Tooltip("최대 반사 횟수")]
    [SerializeField] private int maxBounces = 3;

    [Header("Indicator Settings")]
    [Tooltip("인디케이터/공격 너비")]
    [SerializeField] private float indicatorWidth = 0.8f;
    [Tooltip("인디케이터 색상")]
    [SerializeField] private Color indicatorColor = new Color(1f, 0f, 0f, 1f);

    [Header("Timing")]
    [Tooltip("플레이어 추적(조준) 시간")]
    [SerializeField] private float aimDuration = 2.0f;
    [Tooltip("방향 고정 후 발사까지 대기 시간")]
    [SerializeField] private float lockDuration = 0.5f;
    [Tooltip("고정 시 깜빡임 주파수 (Hz)")]
    [SerializeField] private float lockFlashRate = 8f;

    [Header("Drift Bullet")]
    [Tooltip("돌진 중 흩뿌릴 탄막 프리팹 (DriftBullet 포함). null이면 스폰하지 않음")]
    [SerializeField] private GameObject driftBulletPrefab;
    [Tooltip("탄막 스폰 간격 (초)")]
    [SerializeField] private float bulletSpawnInterval = 0.08f;
    [Tooltip("생성 시 부여할 속도")]
    [SerializeField] private float bulletSpeed = 3f;
    [Tooltip("생성 시 부여할 수명")]
    [SerializeField] private float bulletLifetime = 4f;

    [Header("Damage")]
    [Tooltip("돌진 접촉 데미지")]
    [SerializeField] private int contactDamage = 1;

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        if (ctx.Player == null || ctx.Owner == null) yield break;

        Rect bounceRect = ctx.Grid.MapBounds;
        RunOrchestrator orchestrator = Object.FindFirstObjectByType<RunOrchestrator>();
        if (orchestrator != null && orchestrator.IsCombatArenaLocked)
            bounceRect = orchestrator.CurrentArenaWorldRect;

        float fixedMultiplier = ctx.Entity != null ? ctx.Entity.CurrentMultiplier : 1f;
        float fixedPadding = fixedMultiplier * 0.4f;
        float baseWidth = indicatorWidth * fixedMultiplier;

        GameObject indicatorObj = new GameObject("ChargeIndicator");
        ctx.Track(indicatorObj);

        LineRenderer line = indicatorObj.AddComponent<LineRenderer>();
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = indicatorColor;
        line.endColor = indicatorColor;
        line.startWidth = baseWidth;
        line.endWidth = baseWidth;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.sortingOrder = 1;
        line.numCornerVertices = 5;
        line.numCapVertices = 0;

        EnemyAimAtPlayer aimComp = ctx.Owner.GetComponent<EnemyAimAtPlayer>();

        Vector2 toPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Owner.position).normalized;
        float currentAimAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
        float currentAngularSpeed = 0f;

        // ==========================================
        // Phase 1 — 조준: 인디케이터가 플레이어를 추적
        // ==========================================
        float aimTimer = 0f;
        while (aimTimer < aimDuration)
        {
            if (ctx.Owner == null || ctx.Player == null) yield break;

            Vector2 aimDir;
            toPlayer = ((Vector2)ctx.Player.position - (Vector2)ctx.Owner.position).normalized;

            if (aimMode == ChargeAimMode.Instant)
            {
                aimDir = toPlayer;
                currentAimAngle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
            }
            else if (aimMode == ChargeAimMode.Gradual)
            {
                float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                currentAimAngle = Mathf.MoveTowardsAngle(
                    currentAimAngle, targetAngle, aimRotationSpeed * Time.deltaTime);
                float rad = currentAimAngle * Mathf.Deg2Rad;
                aimDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }
            else
            {
                float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                float angleDiff = Mathf.DeltaAngle(currentAimAngle, targetAngle);
                float sign = Mathf.Sign(angleDiff);

                currentAngularSpeed = Mathf.Min(
                    currentAngularSpeed + aimAngularAcceleration * Time.deltaTime,
                    aimMaxAngularSpeed);

                float step = currentAngularSpeed * Time.deltaTime;
                if (step >= Mathf.Abs(angleDiff))
                {
                    currentAimAngle = targetAngle;
                    currentAngularSpeed = 0f;
                }
                else
                {
                    currentAimAngle += sign * step;
                }

                float rad = currentAimAngle * Mathf.Deg2Rad;
                aimDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }

            ctx.Owner.rotation = Quaternion.Euler(0f, 0f, currentAimAngle);

            SimulateIndicator(line, ctx.Owner.position, aimDir, indicatorColor,
                bounceRect, fixedMultiplier, fixedPadding, baseWidth, ctx.Grid);

            aimTimer += Time.deltaTime;
            yield return null;
        }

        // ==========================================
        // Phase 2 — 방향 고정 + 깜빡임 경고
        // ==========================================
        if (ctx.Owner == null || ctx.Player == null)
        {
            DestroyObj(indicatorObj);
            RestoreAim(aimComp);
            yield break;
        }

        // Phase 1 종료 시점의 조준 각도를 돌진 방향으로 사용
        float lockRad = currentAimAngle * Mathf.Deg2Rad;
        Vector2 chargeDir = new Vector2(Mathf.Cos(lockRad), Mathf.Sin(lockRad));
        if (aimComp != null) aimComp.CanAim = false;

        float lockTimer = 0f;
        while (lockTimer < lockDuration)
        {
            if (ctx.Owner == null)
            {
                DestroyObj(indicatorObj);
                RestoreAim(aimComp);
                yield break;
            }

            float flash = Mathf.Sin(lockTimer * lockFlashRate * Mathf.PI * 2f);
            float alpha = flash > 0f ? indicatorColor.a : indicatorColor.a * 0.1f;
            Color flashColor = new Color(indicatorColor.r, indicatorColor.g, indicatorColor.b, alpha);

            SimulateIndicator(line, ctx.Owner.position, chargeDir, flashColor,
                bounceRect, fixedMultiplier, fixedPadding, baseWidth, ctx.Grid);

            lockTimer += Time.deltaTime;
            yield return null;
        }

        DestroyObj(indicatorObj);

        // ==========================================
        // Phase 3 — 돌진 (정적분 감속 + 경계 반사)
        // ==========================================
        if (ctx.Owner == null)
        {
            RestoreAim(aimComp);
            yield break;
        }

        float currentSpeed = chargeSpeed;
        float chargeTimer = 0f;
        Vector2 currentDir = chargeDir;
        float bulletTimer = 0f;

        Quaternion originalRotation = ctx.Owner.rotation;
        float dirAngle = Mathf.Atan2(chargeDir.y, chargeDir.x) * Mathf.Rad2Deg;
        ctx.Owner.rotation = Quaternion.Euler(0f, 0f, dirAngle);

        while (chargeTimer < maxChargeDuration && currentSpeed > stopThreshold)
        {
            if (ctx.Owner == null) break;

            float dt = Time.deltaTime;
            float frameDist = ExactStepDistance(currentSpeed, fixedMultiplier, dt);
            Vector2 ownerPos = ctx.Owner.position;
            Vector2 delta = currentDir * frameDist;

            float hitT = RaycastPaddedRect(ownerPos, delta, bounceRect, fixedPadding);
            if (hitT < 1f)
            {
                Vector2 hitPos = ownerPos + delta * hitT;
                ReflectOffWall(ref currentDir, hitPos, bounceRect, fixedPadding);
                float remaining = frameDist * (1f - hitT);
                ctx.Owner.position = (Vector3)ClampInsidePaddedRect(
                    hitPos + currentDir * remaining, bounceRect, fixedPadding);
                currentSpeed *= bounceSpeedDecay;

                dirAngle = Mathf.Atan2(currentDir.y, currentDir.x) * Mathf.Rad2Deg;
                ctx.Owner.rotation = Quaternion.Euler(0f, 0f, dirAngle);
            }
            else
            {
                ctx.Owner.position = (Vector3)ClampInsidePaddedRect(
                    ownerPos + delta, bounceRect, fixedPadding);
            }

            currentSpeed *= Mathf.Exp(-chargeDrag * dt);

            if (driftBulletPrefab != null)
            {
                bulletTimer += dt;
                while (bulletTimer >= bulletSpawnInterval)
                {
                    bulletTimer -= bulletSpawnInterval;
                    GameObject obj = Object.Instantiate(driftBulletPrefab,
                        ctx.Owner.position, Quaternion.identity);
                    ctx.Track(obj);
                    DriftBullet drift = obj.GetComponent<DriftBullet>();
                    if (drift != null)
                        drift.Initialize(ctx.Grid, bulletSpeed, bulletLifetime);
                    else
                    {
                        ChargeBullet charge = obj.GetComponent<ChargeBullet>();
                        if (charge != null)
                            charge.Initialize(ctx.Grid);
                    }
                }
            }

            if (ctx.Player != null)
            {
                float hitRadius = fixedPadding + fixedMultiplier * 0.1f;
                if (SegmentIntersectsCircle(ownerPos, ctx.Owner.position, ctx.Player.position, hitRadius))
                {
                    PlayerFractalHealth health = ctx.Player.GetComponent<PlayerFractalHealth>();
                    if (health != null) health.TakeDamage(contactDamage);
                }
            }

            chargeTimer += dt;
            yield return null;
        }

        if (ctx.Owner != null)
            ctx.Owner.rotation = originalRotation;

        RestoreAim(aimComp);
    }

    private float ExactStepDistance(float speed, float multiplier, float dt)
    {
        if (chargeDrag < 0.001f)
            return speed * multiplier * dt;
        return speed * multiplier / chargeDrag * (1f - Mathf.Exp(-chargeDrag * dt));
    }

    /// <summary>
    /// 돌진 경로를 정적분 기반으로 시뮬레이션.
    /// 반사 시 Ray-AABB 교차점에 정확한 꼭짓점을 삽입하여 깨끗한 한 번 꺾임을 보장.
    /// </summary>
    private void SimulateIndicator(LineRenderer line, Vector3 ownerPos,
        Vector2 dir, Color color, Rect bounceRect,
        float fixedMultiplier, float padding, float baseWidth,
        GridManager grid)
    {
        const float simStep = 0.02f;
        const int maxSamples = 64;

        Vector3[] positions = new Vector3[maxSamples];
        float[] cumDist = new float[maxSamples];
        bool[] isBouncePoint = new bool[maxSamples];
        positions[0] = ownerPos;
        cumDist[0] = 0f;
        int count = 1;

        CellData ownerCell = grid.GetCellAtPosition(ownerPos);
        int enemyDepth = ownerCell != null ? ownerCell.Depth : 0;

        float speed = chargeSpeed;
        Vector2 pos = ownerPos;
        Vector2 simDir = dir;
        float totalDist = 0f;
        int bounces = 0;

        for (float t = 0f; t < maxChargeDuration && speed > stopThreshold && count < maxSamples - 1; t += simStep)
        {
            float stepDist = ExactStepDistance(speed, fixedMultiplier, simStep);
            Vector2 delta = simDir * stepDist;

            float hitT = RaycastPaddedRect(pos, delta, bounceRect, padding);

            if (hitT < 1f && bounces < maxBounces)
            {
                Vector2 hitPos = pos + delta * hitT;
                float preDist = stepDist * hitT;
                totalDist += preDist;

                positions[count] = (Vector3)hitPos;
                cumDist[count] = totalDist;
                isBouncePoint[count] = true;
                count++;

                ReflectOffWall(ref simDir, hitPos, bounceRect, padding);
                speed *= bounceSpeedDecay;
                bounces++;

                float postDist = stepDist * (1f - hitT);
                pos = ClampInsidePaddedRect(hitPos + simDir * postDist, bounceRect, padding);
                totalDist += postDist;

                if (count < maxSamples)
                {
                    positions[count] = (Vector3)pos;
                    cumDist[count] = totalDist;
                    count++;
                }
            }
            else
            {
                pos = ClampInsidePaddedRect(pos + delta, bounceRect, padding);
                totalDist += stepDist;

                positions[count] = (Vector3)pos;
                cumDist[count] = totalDist;
                count++;
            }

            speed *= Mathf.Exp(-chargeDrag * simStep);
        }

        if (count < 2)
        {
            positions[1] = ownerPos + (Vector3)(dir * 0.01f);
            cumDist[1] = 0.01f;
            count = 2;
        }

        float[] widths = new float[count];
        for (int i = 0; i < count; i++)
        {
            CellData cell = grid.GetCellAtPosition(positions[i]);
            int depth = cell != null ? cell.Depth : 0;
            widths[i] = baseWidth * Mathf.Pow(3f, enemyDepth - depth);
        }

        for (int pass = 0; pass < 3; pass++)
        {
            float first = widths[0], last = widths[count - 1];
            float prev = first;
            for (int i = 1; i < count - 1; i++)
            {
                float cur = widths[i];
                widths[i] = prev * 0.25f + cur * 0.5f + widths[i + 1] * 0.25f;
                prev = cur;
            }
            widths[0] = first;
            widths[count - 1] = last;
        }

        for (int i = 0; i < count; i++)
        {
            if (isBouncePoint[i])
                widths[i] *= 0.15f;
        }
        widths[count - 1] = 0f;

        float totalD = cumDist[count - 1];
        if (totalD < 0.001f) totalD = 0.001f;

        line.positionCount = count;
        line.startColor = color;
        line.endColor = color;
        line.widthMultiplier = 1f;

        Keyframe[] keys = new Keyframe[count];
        for (int i = 0; i < count; i++)
        {
            line.SetPosition(i, positions[i]);
            keys[i] = new Keyframe(cumDist[i] / totalD, widths[i]);
        }

        line.widthCurve = new AnimationCurve(keys);
    }

    /// <summary>
    /// pos에서 pos+delta 방향으로 패딩 적용된 Rect 경계까지의 파라메트릭 t [0,1]을 반환.
    /// 경계에 닿지 않으면 1 반환.
    /// </summary>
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

    /// <summary>
    /// hitPos가 접촉한 벽의 법선을 기준으로 dir를 반사한다.
    /// </summary>
    private static void ReflectOffWall(ref Vector2 dir, Vector2 hitPos, Rect rect, float padding)
    {
        float xMin = rect.xMin + padding;
        float xMax = rect.xMax - padding;
        float yMin = rect.yMin + padding;
        float yMax = rect.yMax - padding;

        const float eps = 0.01f;
        if (hitPos.x <= xMin + eps || hitPos.x >= xMax - eps)
            dir.x = -dir.x;
        if (hitPos.y <= yMin + eps || hitPos.y >= yMax - eps)
            dir.y = -dir.y;

        dir.Normalize();
    }

    private static Vector2 ClampInsidePaddedRect(Vector2 pos, Rect rect, float padding)
    {
        pos.x = Mathf.Clamp(pos.x, rect.xMin + padding, rect.xMax - padding);
        pos.y = Mathf.Clamp(pos.y, rect.yMin + padding, rect.yMax - padding);
        return pos;
    }

    private static bool SegmentIntersectsCircle(Vector2 segStart, Vector2 segEnd, Vector2 center, float radius)
    {
        Vector2 ab = segEnd - segStart;
        float abLenSq = Vector2.Dot(ab, ab);
        if (abLenSq < 0.0001f)
            return Vector2.Distance(segStart, center) < radius;
        float t = Mathf.Clamp01(Vector2.Dot(center - segStart, ab) / abLenSq);
        Vector2 closest = segStart + t * ab;
        return Vector2.Distance(closest, center) < radius;
    }

    private static void DestroyObj(GameObject obj)
    {
        if (obj != null) Object.Destroy(obj);
    }

    private static void RestoreAim(EnemyAimAtPlayer aimComp)
    {
        if (aimComp != null) aimComp.CanAim = true;
    }
}
