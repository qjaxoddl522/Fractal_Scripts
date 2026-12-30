using System;
using UnityEngine;

/// <summary>
/// 플레이어 하트(소량 정수 단위) 체력. 
/// 유니티 Collider2D 트리거(적 투사체, 보스 패턴 등)에서 직접 TakeDamage를 호출하여 연동합니다.
/// UI/게임오버/리스폰은 이벤트로만 알리고, 이 컴포넌트는 수치와 무적 시간만 담당합니다.
/// </summary>
[RequireComponent(typeof(PlayerController))] // 대시 상태 확인용
[DisallowMultipleComponent]
public class PlayerFractalHealth : MonoBehaviour
{
    [Header("하트")]
    [SerializeField][Min(1)] private int maxHearts = 5;
    [SerializeField][Min(0)] private int startingHearts = -1;

    [Header("무적")]
    [SerializeField][Min(0f)] private float invincibilitySeconds = 0.6f;

    [Header("회복 이펙트")]
    [Tooltip("RestoreHearts로 실제 체력이 증가했을 때 플레이어 위치에 재생할 이펙트. None이면 비활성.")]
    [SerializeField] private EffectId healEffectId = EffectId.PlayerHeal;

    private PlayerController _playerController;
    [Header("현재 하트")]
    [SerializeField]
    private int _currentHearts;
    private bool _hasInitializedHearts;
    private float _invincibleUntil;

    // ── 보호막 ──
    private bool _shieldActive;

    // ── 히트박스 스케일 ──
    private Collider2D _cachedCollider;
    private float _originalColliderRadius = -1f;
    private Vector2 _originalColliderBoxSize;
    private float _hitboxScaleMultiplier = 1f;

    public int CurrentHearts => _currentHearts;
    public int MaxHearts => maxHearts;
    public bool IsInvincible => Time.time < _invincibleUntil;
    public float InvincibilitySeconds => invincibilitySeconds;
    public bool HasShield => _shieldActive;

    /// <summary>현재 하트, 최대 하트 변경 시 발생</summary>
    public event Action<int, int> OnHeartsChanged;

    /// <summary>하트가 0이 된 직후 한 번 발생</summary>
    public event Action OnDepleted;

    /// <summary>피격이 확정되어 하트가 감소한 직후 발생 (사망 시에는 발생하지 않음). (remainingHearts, maxHearts)</summary>
    public event Action<int, int> OnDamageTaken;

    /// <summary>보호막이 적의 공격을 흡수해 깨진 직후 발생. OnDamageTaken은 방출되지 않는다.</summary>
    public event Action OnShieldBroken;

    /// <summary>보호막이 재생성된 직후 발생.</summary>
    public event Action OnShieldRestored;

    /// <summary>실제로 체력이 증가했을 때 발생. (회복량). 흡혈/킬힐 등 외부 시스템이 사운드/UI 연동에 사용.</summary>
    public event Action<int> OnHealed;

    private void Awake()
    {
        _playerController = GetComponent<PlayerController>();
        CacheCollider();
    }

    private void Start()
    {
        int start = startingHearts >= 0 ? Mathf.Min(startingHearts, maxHearts) : maxHearts;
        SetHearts(start, forceNotify: true);
        _hasInitializedHearts = true;
    }

    // ==========================================
    // 외부(Collider OnTriggerEnter 등)에서 데미지를 줄 때 호출
    // ==========================================
    public void TakeDamage(int amount)
    {
        if (IsInvincible || (_playerController != null && _playerController.IsDashing))
            return;

        if (amount <= 0 || _currentHearts <= 0)
            return;

        if (_shieldActive)
        {
            _shieldActive = false;
            _invincibleUntil = Time.time + invincibilitySeconds;
            OnShieldBroken?.Invoke();
            Debug.Log("[Shield] 보호막이 적의 공격을 흡수했습니다!");
            return;
        }

        _invincibleUntil = Time.time + invincibilitySeconds;
        SetHearts(_currentHearts - amount, forceNotify: false);

        OnDamageTaken?.Invoke(_currentHearts, maxHearts);

        Debug.Log($"플레이어 피격! 남은 하트: {_currentHearts} / {maxHearts}");
    }

    /// <summary>회복(하트 픽업 등). 최대를 넘기지 않습니다.</summary>
    public void RestoreHearts(int amount)
    {
        if (amount <= 0)
            return;

        int prev = _currentHearts;
        SetHearts(_currentHearts + amount, forceNotify: false);
        int delta = _currentHearts - prev;
        if (delta <= 0) return;

        if (healEffectId != EffectId.None)
        {
            // 플레이어의 자식으로 붙여 부모(FractalScaler) 스케일을 hierarchy로 자동 상속받게 한다.
            EffectManager.SpawnAsChild(healEffectId, transform);
        }
        SoundManager.soundManager?.PlaySFX(SoundManager.SFX.PlayerHeal);
        OnHealed?.Invoke(delta);
    }

    /// <summary>런 시작·리셋 시 전부 채우기</summary>
    public void Refill()
    {
        SetHearts(maxHearts, forceNotify: false);
    }

    public void SetMaxHearts(int newMax, bool refillToMax)
    {
        int prevMax = maxHearts;
        maxHearts = Mathf.Max(1, newMax);
        bool maxChanged = prevMax != maxHearts;

        int target = refillToMax ? maxHearts : Mathf.Min(_currentHearts, maxHearts);
        SetHearts(target, forceNotify: maxChanged);
    }

    // ── 보호막 API (ShieldCore에서 호출) ──

    public void ActivateShield()
    {
        if (_shieldActive) return;
        _shieldActive = true;
        OnShieldRestored?.Invoke();
    }

    public void DeactivateShield()
    {
        _shieldActive = false;
    }

    // ── 히트박스 스케일 API (PlayerHitboxShrinkCore에서 호출) ──

    public void SetHitboxScale(float multiplier)
    {
        _hitboxScaleMultiplier = Mathf.Max(0.01f, multiplier);
        ApplyHitboxScale();
    }

    public void ResetHitboxScale()
    {
        _hitboxScaleMultiplier = 1f;
        ApplyHitboxScale();
    }

    // ── 내부 ──

    /// <param name="forceNotify">시작 시 첫 값 전달 등 동일 값이어도 이벤트를 쏠 때</param>
    private void SetHearts(int value, bool forceNotify)
    {
        value = Mathf.Clamp(value, 0, maxHearts);
        int prev = _currentHearts;
        if (!forceNotify && value == _currentHearts)
            return;

        _currentHearts = value;
        OnHeartsChanged?.Invoke(_currentHearts, maxHearts);

        if (prev > 0 && _currentHearts <= 0 && _hasInitializedHearts)
            OnDepleted?.Invoke();
    }

    private void CacheCollider()
    {
        _cachedCollider = GetComponent<Collider2D>();
        if (_cachedCollider is CircleCollider2D circle)
            _originalColliderRadius = circle.radius;
        else if (_cachedCollider is BoxCollider2D box)
            _originalColliderBoxSize = box.size;
    }

    private void ApplyHitboxScale()
    {
        if (_cachedCollider == null) return;
        if (_cachedCollider is CircleCollider2D circle && _originalColliderRadius > 0f)
            circle.radius = _originalColliderRadius * _hitboxScaleMultiplier;
        else if (_cachedCollider is BoxCollider2D box)
            box.size = _originalColliderBoxSize * _hitboxScaleMultiplier;
    }
}