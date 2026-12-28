using System.Collections;
using UnityEngine;

/// <summary>
/// 일반 적 개체를 위한 패턴 인터페이스
/// </summary>
public interface IEnemyPattern
{
    // 패턴 실행 로직
    IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx);
}