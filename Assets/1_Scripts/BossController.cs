using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(FractalScaler), typeof(Collider2D), typeof(Rigidbody2D))]
public class BossController : MonoBehaviour
{
    [Header("Boss Stats")]
    [SerializeField] private int maxHp = 50;

    [Header("Boss Settings")]
    [SerializeField] private float startupDelay = 2f;

    [Header("Phases")]
    [Tooltip("HP 임계값 내림차순으로 배치 (1.0 → 0.7 → 0.4 …). 현재 HP 비율 이하인 가장 낮은 임계값 페이즈가 선택됨")]
    [SerializeField] private List<BossPhase> phases = new List<BossPhase>();

    private int currentPhaseIndex = -1;
    private string currentPatternName = "";

    /// <summary>현재 실행 중인 보스 패턴의 타입 이름. 패턴 미실행 시 빈 문자열.</summary>
    public string CurrentPatternName => currentPatternName;

    [Header("Hit Feedback")]
    [SerializeField] private Color hitFlashColor = new Color(5f, 5f, 5f, 1f);
    [SerializeField] private float hitFlashDuration = 0.05f;
    [SerializeField] private float hitShakeIntensity = 0.2f;
    [SerializeField] private float hitShakeDuration = 0.15f;

    [Header("UI & Feedback")]
    [SerializeField] private DamageFloatingText damageTextPrefab;
    [SerializeField] private SpriteOffScreenIndicator indicatorPrefab;

    [Header("Floating Text Offset")]
    [SerializeField] private float textOffsetXMin = -0.2f;
    [SerializeField] private float textOffsetXMax = 0.2f;
    [SerializeField] private float textOffsetYMin = 0.0f;
    [SerializeField] private float textOffsetYMax = 0.3f;

    [Header("Death Effect")]
    [Tooltip("사망 시 EffectManager 에서 재생할 이펙트 키. None 이면 이펙트 없음. 보스마다 개별 설정 가능.")]
    [SerializeField] private EffectId deathEffectId = EffectId.BossDeath;

    [Header("Encroach Effect")]
    [Tooltip("잠식 이펙트 최대 스케일 보정. 자동 측정한 스프라이트 크기에 곱해진다. (1 = 자동값 그대로)")]
    [SerializeField] private float encroachScaleMultiplier = 1f;

    public event Action<int, int> OnHpChanged;

    /// <summary>패턴이 끝나거나 보스가 죽을 때 발생. (patternName, attackCount)</summary>
    public static event Action<string, int> OnPatternAttackCounted;

    private GridManager gridManager;
    private CellData bossCenterCell;
    private FractalScaler fractalScaler;
    private Transform playerTransform;

    private CameraController camController;
    private BossContext ctx;

    private int currentHp;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalSpriteColors;
    private HostileRegistry hostileRegistry;

    private bool isContactDamageActive = false;
    private Coroutine flashCoroutine;

    private GameObject encroachEffectInstance;
    private float encroachTimer;
    private float encroachBaseScale = 1f;

    private int _patternAttackCount;
    private readonly HashSet<int> _seenAttackIds = new HashSet<int>();
    private bool isDying;

    public void Initialize(GridManager manager, CellData centerCell, Transform player, HostileRegistry registry = null)
    {
        gridManager = manager;
        bossCenterCell = centerCell;
        playerTransform = player;
        hostileRegistry = registry;

        currentHp = maxHp;

        spriteRenderers = GetComponentsInChildren<SpriteRenderer>();
        originalSpriteColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
            originalSpriteColors[i] = spriteRenderers[i].color;

        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(gridManager);
        fractalScaler.SetExternalScaleMultiplier(EnemyController.GlobalHitboxScaleMultiplier);

        encroachBaseScale = ComputeSpriteSizeUnits() * encroachScaleMultiplier;

        camController = FindFirstObjectByType<CameraController>();

        BossHealthBarUI hpBarUI = FindFirstObjectByType<BossHealthBarUI>();
        if (hpBarUI != null) hpBarUI.BindBoss(this);

        ctx = new BossContext
        {
            Grid = gridManager,
            Boss = transform,
            Player = playerTransform,
            CenterCell = bossCenterCell
        };

        hostileRegistry?.Register(gameObject);

        if (indicatorPrefab != null && playerTransform != null)
        {
            SpriteOffScreenIndicator indicator = Instantiate(indicatorPrefab);
            indicator.Initialize(transform, playerTransform);
        }

        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        StartCoroutine(BossAI_Routine());
    }

    private void OnDestroy()
    {
        hostileRegistry?.Unregister(gameObject);
    }

    public void SetContactDamage(bool active) => isContactDamageActive = active;

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (isContactDamageActive && collision.CompareTag("Player"))
        {
            PlayerFractalHealth playerHealth = collision.GetComponent<PlayerFractalHealth>();
            if (playerHealth != null) playerHealth.TakeDamage(1);
        }
    }

    public void RegisterPlayerAttack(int attackId)
    {
        if (_seenAttackIds.Add(attackId))
            _patternAttackCount++;
    }

    public void TakeDamage(int damage)
    {
        // Destroy(gameObject)는 프레임 끝에 실제 파괴되므로 같은 프레임에 다중 피격이 들어오면
        // currentHp가 음수로 더 떨어지면서 Die()가 중복 호출되는 것을 막는다.
        if (isDying) return;

        if (EncroachmentCore.Active != null)
            damage = EncroachmentCore.Active.ApplyTo(damage, encroachTimer);

        currentHp -= damage;
        OnHpChanged?.Invoke(currentHp, maxHp);

        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.EnemyHit);

        if (spriteRenderers != null && spriteRenderers.Length > 0)
        {
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (damageTextPrefab != null)
        {
            float textScale = DamageFloatingText.GetDamageTextDisplayScale(
                fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f);
            Vector3 scaledOffset = new Vector3(
                UnityEngine.Random.Range(textOffsetXMin, textOffsetXMax) * textScale,
                UnityEngine.Random.Range(textOffsetYMin, textOffsetYMax) * textScale, 0f);

            DamageFloatingText floatingText = Instantiate(damageTextPrefab, transform.position + scaledOffset, Quaternion.identity);
            floatingText.Initialize(damage, gridManager, textScale);
        }

        if (camController != null) camController.AddShake(hitShakeIntensity, hitShakeDuration);

        if (currentHp <= 0) Die();
    }

    private IEnumerator HitFlashRoutine()
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
            if (spriteRenderers[i] != null) spriteRenderers[i].color = hitFlashColor;

        yield return new WaitForSeconds(hitFlashDuration);

        flashCoroutine = null;
        // 플래시 종료 즉시 인크로치 색조로 복귀(Update 한 프레임 지연 회피).
        ApplyEncroachTint();
    }

    private void Update()
    {
        // 사망 후 시네마틱 동안에는 보스가 시각적으로 비활성 상태이므로 어떤 갱신도 하지 않는다.
        if (isDying) return;
        // 플래시 중에는 HitFlashRoutine이 색을 들고 있으니 양보.
        if (flashCoroutine != null) return;
        ApplyEncroachTint();
    }

    private void ApplyEncroachTint()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0) return;

        EncroachmentCore active = EncroachmentCore.Active;
        if (active == null)
        {
            encroachTimer = 0f;
            for (int i = 0; i < spriteRenderers.Length; i++)
                if (spriteRenderers[i] != null) spriteRenderers[i].color = originalSpriteColors[i];
            DestroyEncroachEffect();
            return;
        }

        int playerDepth = active.GetPlayerDepth();
        CellData myCell = gridManager != null ? gridManager.GetCellAtPosition(transform.position) : null;
        int myDepth = myCell != null ? myCell.Depth : -2;

        if (playerDepth >= 0 && myDepth == playerDepth)
            encroachTimer += Time.deltaTime;
        else
            encroachTimer = Mathf.Max(0f, encroachTimer - Time.deltaTime * active.DecayRate);

        float t = Mathf.Clamp01(encroachTimer / active.RampUpSeconds);
        // 색지(필터) 느낌: tint를 흰색 쪽으로 약화시킨 뒤 원본 컬러에 곱셈으로 얹는다.
        // 곱셈이라 텍스처 명도/디테일은 보존되고 색조만 입혀진다.
        Color filter = Color.Lerp(Color.white, active.VisualColor, t * active.TintStrength);

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] == null) continue;
            spriteRenderers[i].color = originalSpriteColors[i] * filter;
        }

        ApplyEncroachEffect(t);
    }

    private void ApplyEncroachEffect(float t)
    {
        EncroachmentCore active = EncroachmentCore.Active;
        if (active == null || active.EffectPrefab == null) return;

        if (t <= 0f)
        {
            DestroyEncroachEffect();
            return;
        }

        if (encroachEffectInstance == null)
        {
            encroachEffectInstance = Instantiate(active.EffectPrefab, transform);
            encroachEffectInstance.transform.localPosition = Vector3.zero;
        }

        encroachEffectInstance.transform.rotation = Quaternion.identity;
        encroachEffectInstance.transform.localScale =
            Vector3.one * (Mathf.Clamp01(t) * encroachBaseScale * active.EffectScaleMultiplier);
    }

    private void DestroyEncroachEffect()
    {
        if (encroachEffectInstance != null)
        {
            Destroy(encroachEffectInstance);
            encroachEffectInstance = null;
        }
    }

    private float ComputeSpriteSizeUnits()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0) return 1f;

        bool hasAny = false;
        Bounds combined = default;
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer r = spriteRenderers[i];
            if (r == null || !r.enabled || r.sprite == null) continue;
            if (!hasAny) { combined = r.bounds; hasAny = true; }
            else combined.Encapsulate(r.bounds);
        }
        if (!hasAny) return 1f;

        float worldScale = Mathf.Abs(transform.lossyScale.x);
        if (worldScale <= 0.0001f) return 1f;

        float maxExtent = Mathf.Max(combined.size.x, combined.size.y);
        return maxExtent / worldScale;
    }

    private void FlushPatternAttackCount()
    {
        if (_patternAttackCount > 0 && !string.IsNullOrEmpty(currentPatternName))
            OnPatternAttackCounted?.Invoke(currentPatternName, _patternAttackCount);
        _patternAttackCount = 0;
        _seenAttackIds.Clear();
    }

    private void Die()
    {
        if (isDying) return;
        isDying = true;

        Debug.Log("보스가 처치되었습니다!");
        FlushPatternAttackCount();
        currentPatternName = "";
        StopAllCoroutines();
        if (ctx != null) ctx.ClearSpawns();

        Vector3 deathPosition = transform.position;

        if (deathEffectId != EffectId.None)
        {
            float multiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
            EffectManager.Spawn(deathEffectId, deathPosition, multiplier);
        }

        // 보스 본체는 즉시 시각적으로 사라지되, GameObject 파괴(=HostileRegistry 등록 해제 → 보상 게이트/증강 흐름)는
        // 슬로우 모션이 끝난 뒤로 미뤄 시네마틱 도중 게이트나 라벨이 등장하지 않게 한다.
        HideForDeathCinematic();

        if (camController != null)
            camController.PlayBossDeathCinematic(deathPosition, () => Destroy(gameObject));
        else
            Destroy(gameObject);
    }

    private void HideForDeathCinematic()
    {
        if (spriteRenderers != null)
        {
            for (int i = 0; i < spriteRenderers.Length; i++)
                if (spriteRenderers[i] != null) spriteRenderers[i].enabled = false;
        }

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        DestroyEncroachEffect();
    }

    private int EvaluatePhaseIndex()
    {
        if (phases == null || phases.Count == 0) return -1;

        float hpRatio = (float)currentHp / maxHp;
        int best = 0;
        for (int i = 1; i < phases.Count; i++)
        {
            if (hpRatio <= phases[i].hpThreshold)
                best = i;
        }
        return best;
    }

    private IEnumerator BossAI_Routine()
    {
        yield return new WaitForSeconds(startupDelay);

        foreach (var phase in phases) phase.ResetState();

        while (currentHp > 0)
        {
            if (phases == null || phases.Count == 0)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            int nextPhaseIndex = EvaluatePhaseIndex();
            if (nextPhaseIndex < 0)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            BossPhase phase = phases[nextPhaseIndex];

            if (nextPhaseIndex != currentPhaseIndex)
            {
                ctx.ClearSpawns();
                currentPhaseIndex = nextPhaseIndex;
                ctx.CrackMaintainTime = phase.crackMaintainTime;

                if (!phase.hasTransitioned && phase.transitionDelay > 0f)
                {
                    phase.hasTransitioned = true;
                    yield return new WaitForSeconds(phase.transitionDelay);
                    if (currentHp <= 0) yield break;
                }
                phase.hasTransitioned = true;
            }

            IBossPattern pattern = phase.PickPattern();
            if (pattern == null)
            {
                yield return new WaitForSeconds(phase.patternCooldown);
                continue;
            }

            FlushPatternAttackCount();
            currentPatternName = pattern.GetType().Name;

            if (pattern.IsBlocking)
                yield return StartCoroutine(pattern.Execute(this, ctx));
            else
                StartCoroutine(pattern.Execute(this, ctx));

            yield return new WaitForSeconds(phase.patternCooldown);
        }
    }
}