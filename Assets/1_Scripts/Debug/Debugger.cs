using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Services.Analytics;
using Unity.Services.Core;

/// <summary>
/// 게임 이벤트를 구독해 UGS Analytics로 전송합니다.
/// <see cref="RunOrchestrator.OnStaticEvent"/> (스테이지 흐름) 및
/// <see cref="PlayerFractalHealth"/> (피격·사망) 이벤트를 모두 처리합니다.
/// 씬에 빈 오브젝트로 배치하세요.
/// </summary>
[DefaultExecutionOrder(-50)]
public class Debugger : MonoBehaviour
{
    [SerializeField] private bool startDataCollection = true;
    [SerializeField] private bool logToDebug = true;

    private bool _initialized;
    private readonly Queue<RunOrchestratorDebugPayload> _pending = new Queue<RunOrchestratorDebugPayload>();

    private float _combatStartUnscaled = -1f;
    private bool _awaitingCombatClear;
    private bool _combatUnscaledSet;
    private bool _combatWasBoss;

    private PlayerFractalHealth _playerHealth;
    private RunOrchestrator _orchestrator;
    private RunFlowController _flowController;

    private async void Awake()
    {
        try
        {
            await UnityServices.InitializeAsync();
            if (startDataCollection && AnalyticsService.Instance != null)
            {
#pragma warning disable CS0618
                AnalyticsService.Instance.StartDataCollection();
#pragma warning restore CS0618
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Debugger: Unity Services 초기화 실패 — {e.Message}");
        }
        finally
        {
            _initialized = true;
            while (_pending.Count > 0)
                HandlePayload(_pending.Dequeue());
        }
    }

    private void Start()
    {
        _playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
        _orchestrator = FindFirstObjectByType<RunOrchestrator>();
        _flowController = FindFirstObjectByType<RunFlowController>();

        if (_playerHealth != null)
        {
            _playerHealth.OnDamageTaken += HandlePlayerHit;
            _playerHealth.OnDepleted += HandlePlayerDeath;
        }
    }

    private void OnEnable()
    {
        RunOrchestrator.OnStaticEvent += OnOrchestratorStatic;
        AugmentManager.OnAugmentChosen += HandleAugmentChosen;
        AugmentManager.OnCoreAugmentChosen += HandleCoreAugmentChosen;
        BossController.OnPatternAttackCounted += HandlePatternAttackCounted;
    }

    private void OnDisable()
    {
        RunOrchestrator.OnStaticEvent -= OnOrchestratorStatic;
        AugmentManager.OnAugmentChosen -= HandleAugmentChosen;
        AugmentManager.OnCoreAugmentChosen -= HandleCoreAugmentChosen;
        BossController.OnPatternAttackCounted -= HandlePatternAttackCounted;

        if (_playerHealth != null)
        {
            _playerHealth.OnDamageTaken -= HandlePlayerHit;
            _playerHealth.OnDepleted -= HandlePlayerDeath;
        }
    }

    private void OnOrchestratorStatic(RunOrchestratorDebugPayload p)
    {
        if (!_initialized)
        {
            _pending.Enqueue(p);
            return;
        }

        HandlePayload(p);
    }

    private void HandlePayload(RunOrchestratorDebugPayload p)
    {
        if (logToDebug)
            Debug.Log($"[Debugger] {p.Kind} stage={p.StageName} floor={p.DungeonFloor} boss={p.IsBoss} detail={p.Detail}");

        switch (p.Kind)
        {
            case RunOrchestratorDebugKind.CombatStarted:
                _awaitingCombatClear = true;
                _combatStartUnscaled = p.UnscaledTime;
                _combatUnscaledSet = true;
                _combatWasBoss = p.IsBoss;
                break;

            case RunOrchestratorDebugKind.FractalChoicePresented:
                if (p.Detail == "after_failed_combat_setup")
                {
                    ResetCombatTracking();
                    break;
                }

                if (p.Detail == "after_mob_clear" && _awaitingCombatClear && _combatUnscaledSet)
                {
                    float elapsed = p.UnscaledTime - _combatStartUnscaled;
                    SendStageCleared(p.StageName, p.DungeonFloor, false, elapsed);
                    ResetCombatTracking();
                }
                break;

            case RunOrchestratorDebugKind.BossDefeated:
                if (_awaitingCombatClear && _combatUnscaledSet)
                {
                    float elapsed = p.UnscaledTime - _combatStartUnscaled;
                    SendStageCleared(p.StageName, p.DungeonFloor, true, elapsed);
                }
                else
                {
                    SendStageCleared(p.StageName, p.DungeonFloor, true, -1f);
                }
                ResetCombatTracking();
                break;
        }
    }

    private void ResetCombatTracking()
    {
        _awaitingCombatClear = false;
        _combatUnscaledSet = false;
        _combatStartUnscaled = -1f;
        _combatWasBoss = false;
    }

    private void SendStageCleared(string stageName, int dungeonFloor, bool isBoss, float clearSeconds)
    {
        if (logToDebug)
            Debug.Log($"[Debugger] stage_cleared | stage={stageName} floor={dungeonFloor} boss={isBoss} clear_time={clearSeconds:F2}s");

        try
        {
            var e = new CustomEvent("stage_cleared");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = dungeonFloor;
            e["is_boss_stage"] = isBoss;
            e["clear_time_seconds"] = clearSeconds;
            AnalyticsService.Instance.RecordEvent(e);
            AnalyticsService.Instance.Flush();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: stage_cleared 전송 실패 — {ex.Message}");
        }
    }

    // ==========================================
    // 보스 패턴별 공격 횟수
    // ==========================================

    private void HandlePatternAttackCounted(string patternName, int attackCount)
    {
        string stageName = GetStageName();
        int floor = GetDungeonFloor();

        if (logToDebug)
            Debug.Log($"[Debugger] boss_pattern_attack | stage={stageName} floor={floor} pattern={patternName} attacks={attackCount}");

        try
        {
            var e = new CustomEvent("boss_pattern_attack");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = floor;
            e["boss_pattern"] = patternName;
            e["attack_count"] = attackCount;
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: boss_pattern_attack 전송 실패 — {ex.Message}");
        }
    }

    // ==========================================
    // 증강 선택
    // ==========================================

    private void HandleAugmentChosen(AugmentType type, string displayLabel, IReadOnlyList<string> offeredTypes)
    {
        string stageName = GetStageName();
        int floor = GetDungeonFloor();
        int remainingHearts = _playerHealth != null ? _playerHealth.CurrentHearts : 0;
        int maxHearts = _playerHealth != null ? _playerHealth.MaxHearts : 0;

        string offeredStr = offeredTypes != null ? string.Join(",", offeredTypes) : "";
        if (logToDebug)
            Debug.Log($"[Debugger] augment_chosen | stage={stageName} floor={floor} type={type} offered=[{offeredStr}] hearts={remainingHearts}/{maxHearts}");

        try
        {
            var e = new CustomEvent("augment_chosen");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = floor;
            e["augment_type"] = type.ToString();
            e["remaining_hearts"] = remainingHearts;
            e["max_hearts"] = maxHearts;
            for (int i = 0; i < offeredTypes.Count && i < 3; i++)
                e[$"offered_{i}"] = offeredTypes[i];
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: augment_chosen 전송 실패 — {ex.Message}");
        }
    }

    // ==========================================
    // 핵심 증강 선택
    // ==========================================

    private void HandleCoreAugmentChosen(CoreAugmentType type, string displayLabel, IReadOnlyList<string> offeredTypes)
    {
        string stageName = GetStageName();
        int floor = GetDungeonFloor();
        int remainingHearts = _playerHealth != null ? _playerHealth.CurrentHearts : 0;
        int maxHearts = _playerHealth != null ? _playerHealth.MaxHearts : 0;

        string offeredStr = offeredTypes != null ? string.Join(",", offeredTypes) : "";
        if (logToDebug)
            Debug.Log($"[Debugger] core_augment_chosen | stage={stageName} floor={floor} type={type} offered=[{offeredStr}] hearts={remainingHearts}/{maxHearts}");

        try
        {
            var e = new CustomEvent("core_augment_chosen");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = floor;
            e["augment_type"] = type.ToString();
            e["remaining_hearts"] = remainingHearts;
            e["max_hearts"] = maxHearts;
            for (int i = 0; i < offeredTypes.Count && i < 3; i++)
                e[$"offered_{i}"] = offeredTypes[i];
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: core_augment_chosen 전송 실패 — {ex.Message}");
        }
    }

    // ==========================================
    // 플레이어 피격 · 사망
    // ==========================================

    private void HandlePlayerHit(int remainingHearts, int maxHearts)
    {
        string stageName = GetStageName();
        int floor = GetDungeonFloor();
        bool isBoss = _orchestrator != null && _orchestrator.IsBossCombatPhase;
        string patternName = isBoss ? GetCurrentBossPatternName() : "";

        if (logToDebug)
            Debug.Log($"[Debugger] player_hit | stage={stageName} floor={floor} boss={isBoss} pattern={patternName} hearts={remainingHearts}/{maxHearts}");

        try
        {
            var e = new CustomEvent("player_hit");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = floor;
            e["is_boss_stage"] = isBoss;
            e["boss_pattern"] = patternName;
            e["remaining_hearts"] = remainingHearts;
            e["max_hearts"] = maxHearts;
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: player_hit 전송 실패 — {ex.Message}");
        }
    }

    private void HandlePlayerDeath()
    {
        string stageName = GetStageName();
        int floor = GetDungeonFloor();
        bool isBoss = _orchestrator != null && _orchestrator.IsBossCombatPhase;
        string patternName = isBoss ? GetCurrentBossPatternName() : "";
        int maxHearts = _playerHealth != null ? _playerHealth.MaxHearts : 0;

        if (logToDebug)
            Debug.Log($"[Debugger] player_death | stage={stageName} floor={floor} boss={isBoss} pattern={patternName} maxHearts={maxHearts}");

        try
        {
            var e = new CustomEvent("player_death");
            e["stage_name"] = stageName;
            e["dungeon_floor"] = floor;
            e["is_boss_stage"] = isBoss;
            e["boss_pattern"] = patternName;
            e["max_hearts"] = maxHearts;
            AnalyticsService.Instance.RecordEvent(e);
            AnalyticsService.Instance.Flush();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Debugger: player_death 전송 실패 — {ex.Message}");
        }
    }

    private string GetStageName()
    {
        if (_flowController != null && _flowController.CurrentStage != null)
            return _flowController.CurrentStage.name;
        return "";
    }

    private int GetDungeonFloor()
    {
        return _orchestrator != null ? _orchestrator.DungeonFloor : 0;
    }

    private static string GetCurrentBossPatternName()
    {
        BossController boss = FindFirstObjectByType<BossController>();
        return boss != null ? boss.CurrentPatternName : "";
    }
}
