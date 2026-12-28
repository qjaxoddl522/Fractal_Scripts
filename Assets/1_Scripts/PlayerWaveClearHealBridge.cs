using UnityEngine;

/// <summary>
/// 잡몹 웨이브 전멸 시 하트 1을 회복하는 얇은 브릿지.
/// Player 프리팹에 부착하며, <see cref="RunOrchestrator.OnMobWaveCleared"/>를 구독합니다.
/// </summary>
[RequireComponent(typeof(PlayerFractalHealth))]
[DisallowMultipleComponent]
public class PlayerWaveClearHealBridge : MonoBehaviour
{
    [SerializeField, Min(1)] private int healAmount = 1;

    private RunOrchestrator _orchestrator;
    private PlayerFractalHealth _health;

    private void Start()
    {
        _health = GetComponent<PlayerFractalHealth>();
        _orchestrator = FindFirstObjectByType<RunOrchestrator>();

        if (_orchestrator != null)
            _orchestrator.OnMobWaveCleared += OnWaveCleared;
    }

    private void OnDestroy()
    {
        if (_orchestrator != null)
            _orchestrator.OnMobWaveCleared -= OnWaveCleared;
    }

    private void OnWaveCleared()
    {
        if (_health != null)
            _health.RestoreHearts(healAmount);
    }
}
