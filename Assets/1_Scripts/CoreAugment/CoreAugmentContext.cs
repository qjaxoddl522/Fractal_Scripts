/// <summary>
/// <see cref="ICoreAugment"/> 구현체가 접근할 수 있는 게임 오브젝트 참조 묶음.
/// <see cref="CoreAugmentRunner"/>가 초기화 시 한 번 구성하여 넘겨줍니다.
/// </summary>
public class CoreAugmentContext
{
    public PlayerController Player;
    public PlayerFractalHealth Health;
    public GridManager Grid;
    public FractalScaler PlayerScaler;
}
