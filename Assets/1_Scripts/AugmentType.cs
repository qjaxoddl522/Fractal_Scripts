/// <summary>
/// 스테이지 선택 시 제공되는 증강(Augment)의 종류.
/// </summary>
public enum AugmentType
{
    /// <summary>플레이어 기본 이동속도(baseMoveSpeed) 증가.</summary>
    MoveSpeed,

    /// <summary>대시 종료 시 생성되는 파편(PlayerWaveBullet) 개수 증가.</summary>
    BulletCount,

    /// <summary>파편이 적/보스에게 입히는 데미지 증가.</summary>
    BulletDamage,

    /// <summary>최대 하트 수 증가(현재 체력은 유지). amount는 반올림 정수로 적용.</summary>
    MaxHealth,

    /// <summary>현재 하트를 최대치까지 즉시 회복. amount는 무시.</summary>
    FullHeal,
    
    /// <summary>파편 크리티컬 확률 증가 (0.05 = 5%)</summary>
    CritChance,
    
    /// <summary>크리티컬 발생 시 데미지 배율 증가 (정수 단위)</summary>
    CritDamageMultiplier,

    /// <summary>파편 평균 비행 속도 배율 증가 (0.2 = +20%).</summary>
    BulletSpeed,

    /// <summary>파편 평균 크기 배율 증가 (0.2 = +20%).</summary>
    BulletScale
}
