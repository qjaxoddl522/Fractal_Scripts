using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// GridManager.OnWallBroken을 구독해 게임패드 진동을 발생시킵니다.
/// 플레이어·입력 로직과 완전히 분리되어 있어, 이 컴포넌트를 꺼도 게임 로직엔 영향이 없습니다.
/// </summary>
[DisallowMultipleComponent]
public class GamepadRumble : MonoBehaviour
{
    [Header("References")]
    [Tooltip("비우면 씬에서 자동 탐색합니다.")]
    [SerializeField] private GridManager gridManager;

    [Header("Wall Break Rumble")]
    [Tooltip("저주파 모터 세기 (묵직한 울림)")]
    [Range(0f, 1f)][SerializeField] private float lowFrequency = 0.6f;

    [Tooltip("고주파 모터 세기 (날카로운 떨림)")]
    [Range(0f, 1f)][SerializeField] private float highFrequency = 0.8f;

    [Tooltip("진동 지속 시간 (초)")]
    [SerializeField] private float duration = 0.15f;

    private Coroutine rumbleRoutine;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();
    }

    private void Start()
    {
        gridManager.OnWallBroken += HandleWallBroken;
    }

    private void OnDestroy()
    {
        gridManager.OnWallBroken -= HandleWallBroken;

        StopRumble();
    }

    private void HandleWallBroken(CellData cell, WallDirection dir)
    {
        Debug.Log("Rumble started.");
        if (Gamepad.current == null)
            return;

        if (rumbleRoutine != null)
            StopCoroutine(rumbleRoutine);

        rumbleRoutine = StartCoroutine(RumbleRoutine());
    }

    private IEnumerator RumbleRoutine()
    {
        Gamepad pad = Gamepad.current;
        pad.SetMotorSpeeds(lowFrequency, highFrequency);

        // 히트스탑(Time.timeScale = 0) 동안에도 진동이 끊기지 않도록 Realtime으로 대기합니다.
        yield return new WaitForSecondsRealtime(duration);

        // 진동 직후 다른 기기로 current가 바뀌었을 수도 있으니 다시 가져와 안전하게 해제합니다.
        if (Gamepad.current != null)
            Gamepad.current.SetMotorSpeeds(0f, 0f);

        rumbleRoutine = null;
    }

    private void StopRumble()
    {
        if (rumbleRoutine != null)
        {
            StopCoroutine(rumbleRoutine);
            rumbleRoutine = null;
        }

        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(0f, 0f);
            Gamepad.current.ResetHaptics();
        }
    }
}
