using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// <see cref="StageDefinition"/> 배열을 순서대로 진행합니다. 첫 스테이지와 보스 처치 후의 다음 스테이지 모두
/// <see cref="RunOrchestrator.BeginRun(StageDefinition)"/>로 맵을 초기 상태에서 새로 만듭니다.
/// (depth 누적으로 인한 float 정밀도 문제를 피하기 위해 스테이지마다 맵 좌표를 초기화합니다.)
/// </summary>
public class RunFlowController : MonoBehaviour
{
    [SerializeField] private RunOrchestrator orchestrator;
    [SerializeField] private StageDefinition[] stages;
    [SerializeField] private UnityEvent onCampaignComplete;

    private int currentStageIndex;

    public int CurrentStageIndex => currentStageIndex;
    public int StageCount => stages != null ? stages.Length : 0;
    public StageDefinition CurrentStage =>
        stages != null && currentStageIndex >= 0 && currentStageIndex < stages.Length
            ? stages[currentStageIndex]
            : null;

    /// <summary>메뉴 등에서 수동으로 캠페인을 시작할 때 호출합니다. RunOrchestrator의 autoStart를 끈 경우에 사용합니다.</summary>
    public void StartFromFirstStage()
    {
        if (!ValidateOrchestratorAndStages())
            return;
        if (stages[0] == null)
        {
            Debug.LogWarning("RunFlowController: stages[0]이 비어 있습니다.");
            return;
        }

        currentStageIndex = 0;
        orchestrator.BeginRun(stages[0]);
    }

    /// <summary><see cref="RunOrchestrator.Start"/>에서 autoStart일 때 호출됩니다.</summary>
    public void NotifyOrchestratorAutoStart(RunOrchestrator caller)
    {
        if (orchestrator == null || caller != orchestrator)
            return;
        StartFromFirstStage();
    }

    /// <summary>
    /// 보스 처치 후 글라이드 연출 등에서 "다음에 들어갈 스테이지 정의"만 미리 살펴볼 때 사용합니다.
    /// 인덱스를 변경하지 않으므로 실제 진행에는 영향이 없습니다. 없으면 null.
    /// </summary>
    public StageDefinition PeekNextStage(RunOrchestrator caller)
    {
        if (orchestrator == null || caller != orchestrator)
            return null;
        if (stages == null || stages.Length == 0)
            return null;
        int nextIndex = currentStageIndex + 1;
        if (nextIndex < 0 || nextIndex >= stages.Length)
            return null;
        return stages[nextIndex];
    }

    /// <summary>
    /// <see cref="RunOrchestrator.ContinueRunAfterBossPresentation"/>에서 호출됩니다.
    /// 다음 스테이지가 있으면 맵을 초기 상태에서 새로 생성해 런을 시작하고,
    /// 다음 스테이지가 없으면 <see cref="onCampaignComplete"/>를 호출합니다.
    /// </summary>
    public void ContinueAfterBossPresentation(RunOrchestrator caller)
    {
        if (orchestrator == null || caller != orchestrator)
            return;
        if (stages == null || stages.Length == 0)
        {
            onCampaignComplete?.Invoke();
            return;
        }

        currentStageIndex++;
        if (currentStageIndex >= stages.Length)
        {
            onCampaignComplete?.Invoke();
            return;
        }

        StageDefinition next = stages[currentStageIndex];
        if (next == null)
        {
            Debug.LogWarning($"RunFlowController: stages[{currentStageIndex}]이 비어 있습니다.");
            onCampaignComplete?.Invoke();
            return;
        }

        orchestrator.BeginRun(next);
    }

    private bool ValidateOrchestratorAndStages()
    {
        if (orchestrator == null)
        {
            Debug.LogWarning("RunFlowController: RunOrchestrator가 없습니다.");
            return false;
        }

        if (stages == null || stages.Length == 0)
        {
            Debug.LogWarning("RunFlowController: stages가 비어 있습니다.");
            return false;
        }

        return true;
    }
}
