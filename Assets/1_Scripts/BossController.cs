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
    private SpriteRenderer spriteRenderer;
    private HostileRegistry hostileRegistry;

    private bool isContactDamageActive = false;
    private Color originalSpriteColor = Color.white;
    private Coroutine flashCoroutine;

    private int _patternAttackCount;
    private readonly HashSet<int> _seenAttackIds = new HashSet<int>();

    public void Initialize(GridManager manager, CellData centerCell, Transform player, HostileRegistry registry = null)
    {
        gridManager = manager;
        bossCenterCell = centerCell;
        playerTransform = player;
        hostileRegistry = registry;

        currentHp = maxHp;
        
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalSpriteColor = spriteRenderer.color;

        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(gridManager);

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
        currentHp -= damage;
        OnHpChanged?.Invoke(currentHp, maxHp);

        if (spriteRenderer != null)
        {
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (damageTextPrefab != null)
        {
            float multiplier = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
            Vector3 scaledOffset = new Vector3(
                UnityEngine.Random.Range(textOffsetXMin, textOffsetXMax) * multiplier,
                UnityEngine.Random.Range(textOffsetYMin, textOffsetYMax) * multiplier, 0f);

            DamageFloatingText floatingText = Instantiate(damageTextPrefab, transform.position + scaledOffset, Quaternion.identity);
            floatingText.Initialize(damage, gridManager, multiplier);
        }

        if (camController != null) camController.AddShake(hitShakeIntensity, hitShakeDuration);

        if (currentHp <= 0) Die();
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);
        if (spriteRenderer != null) spriteRenderer.color = originalSpriteColor;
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
        Debug.Log("보스가 처치되었습니다!");
        FlushPatternAttackCount();
        currentPatternName = "";
        StopAllCoroutines();
        if (ctx != null) ctx.ClearSpawns();
        Destroy(gameObject);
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