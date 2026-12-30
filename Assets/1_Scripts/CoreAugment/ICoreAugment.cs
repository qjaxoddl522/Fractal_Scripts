/// <summary>
/// 핵심 증강의 런타임 행동 인터페이스.
/// <see cref="CoreAugmentRunner"/>가 활성화된 증강 하나를 소유하고,
/// 매 프레임 <see cref="OnUpdate"/>를 호출합니다.
/// </summary>
public interface ICoreAugment
{
    /// <summary>증강이 선택되어 활성화될 때 한 번 호출.</summary>
    void Activate(CoreAugmentContext ctx, CoreAugmentDefinition def);

    /// <summary>런 종료 등으로 증강이 해제될 때 호출.</summary>
    void Deactivate(CoreAugmentContext ctx);

    /// <summary>매 프레임 <see cref="CoreAugmentRunner.Update"/>에서 호출.</summary>
    void OnUpdate(CoreAugmentContext ctx);
}
