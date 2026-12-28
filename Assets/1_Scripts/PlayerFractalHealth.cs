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

    private PlayerController _playerController;
    [Header("현재 하트")]
    [SerializeField]
    private int _currentHearts;
    private bool _hasInitializedHearts;
    private float _invincibleUntil;

    public int CurrentHearts => _currentHearts;
    public int MaxHearts => maxHearts;
    public bool IsInvincible => Time.time < _invincibleUntil;
    public float InvincibilitySeconds => invincibilitySeconds;

    /// <summary>현재 하트, 최대 하트 변경 시 발생</summary>
    public event Action<int, int> OnHeartsChanged;

    /// <summary>하트가 0이 된 직후 한 번 발생</summary>
    public event Action OnDepleted;

    /// <summary>피격이 확정되어 하트가 감소한 직후 발생 (사망 시에는 발생하지 않음). (remainingHearts, maxHearts)</summary>
    public event Action<int, int> OnDamageTaken;

    private void Awake()
    {
        // 대시 무적 판정을 위해 컨트롤러를 가져옵니다.
        _playerController = GetComponent<PlayerController>();
    }

    private void Start()
    {
        int start = startingHearts >= 0 ? Mathf.Min(startingHearts, maxHearts) : maxHearts;
        SetHearts(start, forceNotify: true);
        _hasInitializedHearts = true;
    }

    // ==========================================
    // 💡 [핵심] 외부(Collider OnTriggerEnter 등)에서 데미지를 줄 때 호출하는 함수
    // ==========================================
    public void TakeDamage(int amount)
    {
        // 1. 이미 무적 시간이거나
        // 2. 플레이어가 대시 중(대시 무적 판정)이라면 데미지 무시
        if (IsInvincible || (_playerController != null && _playerController.IsDashing))
            return;

        if (amount <= 0 || _currentHearts <= 0)
            return;

        // 무적 시간 부여 후 체력 감소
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
        SetHearts(_currentHearts + amount, forceNotify: false);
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
        // 최대치가 바뀌었다면 current 값이 그대로라도 UI/구독자들이 새 max를 알 수 있도록 강제 통지합니다.
        SetHearts(target, forceNotify: maxChanged);
    }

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
}