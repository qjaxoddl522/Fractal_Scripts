using System.Collections;
using UnityEngine;

[System.Serializable]
public class TripleChargePattern : IBossPattern
{
    [Header("Charge Count")]
    [Tooltip("연속 돌진 횟수")]
    [SerializeField] private int chargeCount = 3;

    [Header("Charge Settings")]
    [SerializeField] private float chargeSpeed = 80f;
    [SerializeField] private float chargeDrag = 4f;
    [SerializeField] private float stopThreshold = 0.5f;
    [SerializeField] private float maxChargeDuration = 5f;

    [Header("Escalation")]
    [Tooltip("매 돌진마다 속도에 곱해지는 증가 배율 (1.0 = 변화 없음)")]
    [SerializeField] private float speedEscalation = 1.15f;
    [Tooltip("매 돌진마다 인디케이터 너비에 곱해지는 배율")]
    [SerializeField] private float widthEscalation = 1.1f;

    [Header("Bounce Settings")]
    [SerializeField] private float bounceSpeedDecay = 0.7f;
    [SerializeField] private int maxBounces = 2;

    [Header("Indicator Settings")]
    [SerializeField] private float indicatorWidth = 1.2f;
    [SerializeField] private Color indicatorColor = new Color(1f, 0.2f, 0f, 0.8f);

    [Header("Aim Settings")]
    [Tooltip("각가속도 (도/초²) — 0부터 시작하여 점점 빨라짐")]
    [SerializeField] private float aimAngularAcceleration = 200f;
    [Tooltip("최대 각속도 (도/초)")]
    [SerializeField] private float aimMaxAngularSpeed = 360f;

    [Header("Timing")]
    [Tooltip("첫 돌진 전 조준 시간")]
    [SerializeField] private float firstAimDuration = 1.5f;
    [Tooltip("후속 돌진 조준 시간 (짧아서 압박감)")]
    [SerializeField] private float followUpAimDuration = 0.6f;
    [SerializeField] private float lockDuration = 0.4f;
    [SerializeField] private float lockFlashRate = 10f;
    [Tooltip("돌진 간 쉬는 시간")]
    [SerializeField] private float betweenDelay = 0.3f;

    [Header("Drift Bullet")]
    [Tooltip("돌진 중 흩뿌릴 탄막 프리팹 (DriftBullet 포함). null이면 스폰하지 않음")]
    [SerializeField] private GameObject driftBulletPrefab;
    [Tooltip("탄막 스폰 간격 (초)")]
    [SerializeField] private float bulletSpawnInterval = 0.06f;
    [Tooltip("생성 시 부여할 속도")]
    [SerializeField] private float bulletSpeed = 3f;
    [Tooltip("생성 시 부여할 수명")]
    [SerializeField] private float bulletLifetime = 4f;

    [Header("Damage")]
    [SerializeField] private int contactDamage = 1;

    [Header("Sound")]
    [Tooltip("돌진 시작 시 재생할 SFX")]
    [SerializeField] private SoundManager.SFX chargeSfx = SoundManager.SFX.BossCharge;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    public bool IsBlocking => isBlocking;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        if (ctx.Boss == null || ctx.Player == null) yield break;

        Rect bounceRect = ctx.Grid.MapBounds;
        RunOrchestrator orchestrator = Object.FindFirstObjectByType<RunOrchestrator>();
        if (orchestrator != null && orchestrator.IsCombatArenaLocked)
            bounceRect = orchestrator.CurrentArenaWorldRect;

        FractalScaler fractal = ctx.Boss.GetComponent<FractalScaler>();
        float baseMultiplier = fractal != null ? fractal.CurrentMultiplier : 1f;
        float padding = baseMultiplier * 0.4f;

        BossController bossCtrl = ctx.Boss.GetComponent<BossController>();

        float currentChargeSpeed = chargeSpeed;
        float currentWidth = indicatorWidth * baseMultiplier;

        for (int charge = 0; charge < chargeCount; charge++)
        {
            if (ctx.Boss == null || ctx.Player == null) yield break;

            float aimTime = charge == 0 ? firstAimDuration : followUpAimDuration;

            // ==========================================
            // Aim — 인디케이터로 플레이어 추적
            // ==========================================
            GameObject indicatorObj = new GameObject("BossChargeIndicator");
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
            while (aimTimer < aimTime)
            {
                if (ctx.Boss == null || ctx.Player == null) { DestroyObj(indicatorObj); yield break; }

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
                    bounceRect, baseMultiplier, padding, currentWidth, currentChargeSpeed, ctx.Grid);

                aimTimer += Time.deltaTime;
                yield return null;
            }

            // ==========================================
            // Lock — 방향 고정 + 깜빡임
            // ==========================================
            if (ctx.Boss == null || ctx.Player == null) { DestroyObj(indicatorObj); yield break; }

            float lockRad = aimAngle * Mathf.Deg2Rad;
            Vector2 chargeDir = new Vector2(Mathf.Cos(lockRad), Mathf.Sin(lockRad));

            float lockTimer = 0f;
            while (lockTimer < lockDuration)
            {
                if (ctx.Boss == null) { DestroyObj(indicatorObj); yield break; }

                float flash = Mathf.Sin(lockTimer * lockFlashRate * Mathf.PI * 2f);
                float alpha = flash > 0f ? indicatorColor.a : indicatorColor.a * 0.15f;
                Color flashColor = new Color(indicatorColor.r, indicatorColor.g, indicatorColor.b, alpha);

                DrawIndicator(line, ctx.Boss.position, chargeDir, flashColor,
                    bounceRect, baseMultiplier, padding, currentWidth, currentChargeSpeed, ctx.Grid);

                lockTimer += Time.deltaTime;
                yield return null;
            }

            DestroyObj(indicatorObj);

            // ==========================================
            // Charge — 실제 돌진
            // ==========================================
            if (ctx.Boss == null) yield break;

            SoundManager.soundManager?.PlaySFX(chargeSfx);
            if (bossCtrl != null) bossCtrl.SetContactDamage(true);

            float speed = currentChargeSpeed;
            float chargeTimer = 0f;
            Vector2 currentDir = chargeDir;
            float bulletTimer = 0f;

            Quaternion originalRotation = ctx.Boss.rotation;
            float dirAngle = Mathf.Atan2(chargeDir.y, chargeDir.x) * Mathf.Rad2Deg;
            ctx.Boss.rotation = Quaternion.Euler(0f, 0f, dirAngle);

            while (chargeTimer < maxChargeDuration && speed > stopThreshold)
            {
                if (ctx.Boss == null) break;

                float dt = Time.deltaTime;
                float frameDist = ExactStepDistance(speed, baseMultiplier, dt);
                Vector2 bossPos = ctx.Boss.position;
                Vector2 delta = currentDir * frameDist;

                float hitT = RaycastPaddedRect(bossPos, delta, bounceRect, padding);
                if (hitT < 1f)
                {
                    Vector2 hitPos = bossPos + delta * hitT;
                    ReflectOffWall(ref currentDir, hitPos, bounceRect, padding);
                    float remaining = frameDist * (1f - hitT);
                    ctx.Boss.position = (Vector3)ClampInsidePaddedRect(
                        hitPos + currentDir * remaining, bounceRect, padding);
                    speed *= bounceSpeedDecay;

                    dirAngle = Mathf.Atan2(currentDir.y, currentDir.x) * Mathf.Rad2Deg;
                    ctx.Boss.rotation = Quaternion.Euler(0f, 0f, dirAngle);
                }
                else
                {
                    ctx.Boss.position = (Vector3)ClampInsidePaddedRect(
                        bossPos + delta, bounceRect, padding);
                }

                speed *= Mathf.Exp(-chargeDrag * dt);

                if (driftBulletPrefab != null)
                {
                    bulletTimer += dt;
                    while (bulletTimer >= bulletSpawnInterval)
                    {
                        bulletTimer -= bulletSpawnInterval;
                        GameObject obj = Object.Instantiate(driftBulletPrefab,
                            ctx.Boss.position, Quaternion.identity);
                        ctx.Track(obj);
                        DriftBullet drift = obj.GetComponent<DriftBullet>();
                        if (drift != null)
                            drift.Initialize(ctx.Grid, bulletSpeed, bulletLifetime);
                        else
                        {
                            ChargeBullet cb = obj.GetComponent<ChargeBullet>();
                            if (cb != null)
                                cb.Initialize(ctx.Grid);
                        }
                    }
                }

                if (ctx.Player != null)
                {
                    float hitRadius = padding + baseMultiplier * 0.1f;
                    if (SegmentIntersectsCircle(bossPos, ctx.Boss.position, ctx.Player.position, hitRadius))
                    {
                        PlayerFractalHealth health = ctx.Player.GetComponent<PlayerFractalHealth>();
                        if (health != null) health.TakeDamage(contactDamage);
                    }
                }

                chargeTimer += dt;
                yield return null;
            }

            if (ctx.Boss != null)
                ctx.Boss.rotation = originalRotation;

            if (bossCtrl != null) bossCtrl.SetContactDamage(false);

            currentChargeSpeed *= speedEscalation;
            currentWidth *= widthEscalation;

            if (charge < chargeCount - 1 && betweenDelay > 0f)
                yield return new WaitForSeconds(betweenDelay);
        }
    }

    private float ExactStepDistance(float speed, float multiplier, float dt)
    {
        if (chargeDrag < 0.001f)
            return speed * multiplier * dt;
        return speed * multiplier / chargeDrag * (1f - Mathf.Exp(-chargeDrag * dt));
    }

    private void DrawIndicator(LineRenderer line, Vector3 ownerPos,
        Vector2 dir, Color color, Rect bounceRect,
        float multiplier, float padding, float width, float speed,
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

        float simSpeed = speed;
        Vector2 pos = ownerPos;
        Vector2 simDir = dir;
        float totalDist = 0f;
        int bounces = 0;

        for (float t = 0f; t < maxChargeDuration && simSpeed > stopThreshold && count < maxSamples - 1; t += simStep)
        {
            float stepDist = ExactStepDistance(simSpeed, multiplier, simStep);
            Vector2 delta = simDir * stepDist;

            float hitT = RaycastPaddedRect(pos, delta, bounceRect, padding);

            if (hitT < 1f && bounces < maxBounces)
            {
                Vector2 hitPos = pos + delta * hitT;
                totalDist += stepDist * hitT;

                positions[count] = (Vector3)hitPos;
                cumDist[count] = totalDist;
                isBouncePoint[count] = true;
                count++;

                ReflectOffWall(ref simDir, hitPos, bounceRect, padding);
                simSpeed *= bounceSpeedDecay;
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

            simSpeed *= Mathf.Exp(-chargeDrag * simStep);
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
            widths[i] = width * Mathf.Pow(3f, enemyDepth - depth);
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
}
