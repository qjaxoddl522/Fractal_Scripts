using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적 패턴 실행 시 필요한 런타임 의존성 데이터와 생성물 추적을 관리하는 클래스.
/// </summary>
public class EnemyContext
{
    // [의존성 주입 영역]
    public GridManager Grid;      // 그리드 매니저 참조 (탄환 이동/공간 제어용)
    public Transform Owner;       // 패턴을 실행하는 적 자신 (발사 위치 기준점)
    public Transform Player;      // 플레이어 위치 참조 (조준 탄막 제작용)
    public FractalScaler Entity;  // 적의 프랙탈 스케일러 정보 (깊이에 따른 탄환 스케일 조절용)

    // [생명주기 관리 영역]
    // 🌟 패턴 실행 중 생성된 모든 오브젝트(탄환, 이펙트 등)를 추적합니다.
    public List<GameObject> TrackedSpawns = new List<GameObject>();

    /// <summary>
    /// 생성된 오브젝트를 트래킹 리스트에 등록합니다.
    /// </summary>
    public void Track(GameObject obj)
    {
        if (obj != null) TrackedSpawns.Add(obj);
    }

    /// <summary>
    /// 🌟 몹 사망 시 호출되어 모든 생성물을 삭제합니다 (프랙탈 벤딩 클린업 표준).
    /// </summary>
    public void Cleanup()
    {
        if (TrackedSpawns == null) return;

        foreach (var obj in TrackedSpawns)
        {
            if (obj == null) continue;

            // 빔은 SoundManager 공유 채널에서 루프 사운드를 재생하므로, 단순 Destroy로는
            // 다음 프레임의 OnDestroy까지 한 프레임 사운드가 새어 나간다. Abort로 동기 정지.
            Beam beam = obj.GetComponent<Beam>();
            if (beam != null)
            {
                beam.Abort();
                continue;
            }

            Object.Destroy(obj);
        }
        TrackedSpawns.Clear();
    }
}