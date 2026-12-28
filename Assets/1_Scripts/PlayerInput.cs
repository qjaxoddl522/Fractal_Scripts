using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어 입력을 한 곳에 모아 이벤트/프로퍼티로 노출합니다.
/// 키보드·게임패드 등 디바이스 구분 없이 InputActionReference 하나로 받습니다.
/// PlayerController 같은 소비자는 Keyboard.current를 직접 읽지 말고 이 컴포넌트를 구독하세요.
/// </summary>
[DisallowMultipleComponent]
public class PlayerInput : MonoBehaviour
{
    [Header("Bindings")]
    [Tooltip("Vector2 타입의 이동 액션 (예: WASD, 방향키, 좌 스틱, D-Pad)")]
    [SerializeField] private InputActionReference moveAction;

    [Tooltip("Button 타입의 차지/대시 액션 (예: Space, 패드 South 버튼)")]
    [SerializeField] private InputActionReference chargeAction;

    /// <summary>정규화되지 않은 원본 Move 입력(-1~1 범위).</summary>
    public Vector2 Move { get; private set; }

    /// <summary>Charge 버튼이 현재 눌려 있는지.</summary>
    public bool ChargeHeld { get; private set; }

    /// <summary>Charge 버튼이 눌린 프레임에 1회 발생.</summary>
    public event Action OnChargePressed;

    /// <summary>Charge 버튼이 떼진 프레임에 1회 발생.</summary>
    public event Action OnChargeReleased;

    private void OnEnable()
    {
        if (moveAction != null && moveAction.action != null)
        {
            moveAction.action.performed += HandleMove;
            moveAction.action.canceled  += HandleMove;
            moveAction.action.Enable();
        }

        if (chargeAction != null && chargeAction.action != null)
        {
            chargeAction.action.started  += HandleChargeStarted;
            chargeAction.action.canceled += HandleChargeCanceled;
            chargeAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (moveAction != null && moveAction.action != null)
        {
            moveAction.action.performed -= HandleMove;
            moveAction.action.canceled  -= HandleMove;
            moveAction.action.Disable();
        }

        if (chargeAction != null && chargeAction.action != null)
        {
            chargeAction.action.started  -= HandleChargeStarted;
            chargeAction.action.canceled -= HandleChargeCanceled;
            chargeAction.action.Disable();
        }

        // 컴포넌트가 꺼질 때는 입력 상태를 중립으로 초기화해 이동이 이어지는 버그를 막습니다.
        Move = Vector2.zero;
        ChargeHeld = false;
    }

    private void HandleMove(InputAction.CallbackContext ctx)
    {
        Move = ctx.ReadValue<Vector2>();
    }

    private void HandleChargeStarted(InputAction.CallbackContext ctx)
    {
        ChargeHeld = true;
        OnChargePressed?.Invoke();
    }

    private void HandleChargeCanceled(InputAction.CallbackContext ctx)
    {
        ChargeHeld = false;
        OnChargeReleased?.Invoke();
    }
}
