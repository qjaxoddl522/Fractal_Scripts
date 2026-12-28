using UnityEngine;

/// <summary>
/// 한 개의 증강 선택지 정의. 스테이지 선택 시 프랙탈 중앙에 <see cref="displayLabel"/>이 표시되고,
/// 해당 전투를 클리어하면 <see cref="type"/>과 <see cref="amount"/>가 플레이어에 적용됩니다.
/// <see cref="StageDefinition"/>과 동일한 ScriptableObject 기반으로 풀을 구성합니다.
/// </summary>
[CreateAssetMenu(fileName = "AugmentDefinition", menuName = "Game/Augment Definition", order = 1)]
public class AugmentDefinition : ScriptableObject
{
    [Tooltip("이 증강이 적용할 스탯 종류.")]
    [SerializeField] private AugmentType type = AugmentType.MoveSpeed;

    [Tooltip("프랙탈 중앙에 띄울 문구. 예) '이동속도 +1', '파편 +3', '파편 데미지 +1'.")]
    [SerializeField] private string displayLabel = "이동속도 +1";

    [Tooltip("적용 수치. 정수 계열(파편 개수/데미지)은 반올림되어 사용됩니다.")]
    [SerializeField] private float amount = 1f;

    public AugmentType Type => type;
    public string DisplayLabel => displayLabel;
    public float Amount => amount;
}
