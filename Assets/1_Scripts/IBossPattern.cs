using System.Collections;
using UnityEngine;

// 모든 보스 패턴이 구현하는 공통 인터페이스.
// [SerializeReference]로 리스트에 담으면 인스펙터에서 타입 선택 + 인라인 편집 가능.
public interface IBossPattern
{
    // true면 끝날 때까지 다음 패턴 대기, false면 발사 후 즉시 다음 패턴 진행.
    bool IsBlocking { get; }

    // runner: 코루틴을 돌려줄 MonoBehaviour(보통 BossController).
    // ctx:    런타임 의존성 + 스폰 추적.
    IEnumerator Execute(MonoBehaviour runner, BossContext ctx);
}
