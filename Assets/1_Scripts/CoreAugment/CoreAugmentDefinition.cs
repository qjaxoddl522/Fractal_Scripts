using UnityEngine;

/// <summary>
/// 핵심 증강의 공통 기반 ScriptableObject.
/// 각 증강별 구체 파라미터는 파생 클래스에서 직관적인 이름으로 정의합니다.
/// </summary>
public abstract class CoreAugmentDefinition : ScriptableObject
{
    [Tooltip("핵심 증강 종류.")]
    [SerializeField] private CoreAugmentType type;

    [Tooltip("선택지 프랙탈 위에 표시할 짧은 문구.")]
    [SerializeField] private string displayLabel = "핵심 증강";

    [Tooltip("증강 상세 설명 (UI 확장 시 사용).")]
    [TextArea(2, 4)]
    [SerializeField] private string description = "";

    [Tooltip("증강 아이콘 (UI 확장 시 사용).")]
    [SerializeField] private Sprite icon;

    public CoreAugmentType Type => type;
    public string DisplayLabel => displayLabel;
    public string Description => description;
    public Sprite Icon => icon;
}
