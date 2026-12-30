public enum CoreAugmentType
{
    /// <summary>적들과 같은 깊이에 오래 있으면 적이 받는 피해량 증가.</summary>
    Encroachment,

    /// <summary>카다이프 수/발사 각도 축소, 공격력 크게 상승.</summary>
    Sniper,

    /// <summary>N마리 처치 시 체력 회복.</summary>
    TrainingWheels,

    /// <summary>피해를 입지 않으면 이동 속도 점진 증가 (최대 +10).</summary>
    Militia,

    // ── 2스테이지 클리어 후 핵심 증강 ──

    /// <summary>플레이어 피격 판정(콜라이더) 축소.</summary>
    PlayerHitboxShrink,

    /// <summary>적 피격 판정(콜라이더) 확대.</summary>
    EnemyHitboxExpand,

    /// <summary>체력이 꽉 차 있을 때 공격력 증가.</summary>
    FullHpDamageBoost,

    /// <summary>적의 공격을 1회 막아주는 보호막. 20초간 미피격 시 재생성.</summary>
    Shield
}
