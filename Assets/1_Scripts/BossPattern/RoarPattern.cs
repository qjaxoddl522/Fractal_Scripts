using System.Collections;
using UnityEngine;

// [핵심 1] 일반 C# 클래스 위에 [System.Serializable]을 꼭 붙여야 유니티 인스펙터에 보입니다.
[System.Serializable] 
public class RoarPattern : IBossPattern // [핵심 2] IBossPattern 인터페이스를 반드시 상속받습니다.
{
    // ==========================================
    // 1. 인스펙터에서 조절할 변수들 (자유롭게 추가 가능)
    // ==========================================
    [Header("Roar Settings")]
    [Tooltip("파괴할 방의 비율 (0.5 = 절반)")]
    [SerializeField] private float shatterRatio = 0.5f;
    [Tooltip("파괴된 방이 복구되는 시간")]
    [SerializeField] private float recoveryTime = 8f;
    [Tooltip("포효 전 기를 모으는 시간")]
    [SerializeField] private float prepareDelay = 1.5f;

    [Header("Flow")]
    [SerializeField] private bool isBlocking = true;
    
    // [핵심 3] 이 패턴이 끝날 때까지 보스가 다음 패턴을 안 쓰고 기다릴지 결정합니다.
    public bool IsBlocking => isBlocking; 

    // ==========================================
    // 2. 실제 패턴 작동 로직
    // ==========================================
    // runner: 코루틴을 실행해 줄 보스 컨트롤러 / ctx: 정보가 담긴 택배 상자
    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        Debug.Log("패턴 시전: 장력 파괴 포효!");

        // 1. 포효하기 전 딜레이 (시각적 연출 대기)
        yield return new WaitForSeconds(prepareDelay);

        // 2. ctx(택배 상자) 안에 있는 GridManager를 꺼내서 방을 깨버립니다!
        // Depth 0의 방들을 절반(shatterRatio)만큼 균열 상태로 만듭니다.
        ctx.Grid.ShatterRandomCells(0, shatterRatio, recoveryTime, ctx.CenterCell);

        // 3. 포효 직후 약간의 휴식 (바로 패턴이 이어지면 플레이어가 불리하므로)
        yield return new WaitForSeconds(0.5f);
        
        Debug.Log("포효 패턴 종료");
    }
}