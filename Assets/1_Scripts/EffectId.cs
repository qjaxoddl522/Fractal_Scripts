/// <summary>
/// EffectManager 에 등록 가능한 이펙트 종류 키.
/// 새로운 이펙트를 추가할 때는 여기에 이름을 먼저 등록한 뒤 매니저에 프리팹을 할당한다.
///
/// 주의: 값(숫자)은 유지되는 것이 좋음 — 인스펙터에 저장된 직렬화 값이 꼬이지 않도록
/// 기존 항목의 순서 바꾸거나 중간 제거는 피하고, 새 항목은 파일 끝에 추가할 것.
/// </summary>
public enum EffectId
{
    None = 0,

    // 적 관련
    EnemyDeath = 10,
    EnemySniperDeath = 11,

    // 보스 관련
    BossDeath = 20,
    Boss1Death = 21,
    Boss2Death = 22,
    Boss3Death = 23,

    // 플레이어 관련
    PlayerHit = 30,
    PlayerHeal = 31,
}
