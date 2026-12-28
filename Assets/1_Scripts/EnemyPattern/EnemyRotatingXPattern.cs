using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 일반 몬스터용 회전 X자 탄막 패턴 (보스 패턴 다운그레이드 버전)
/// </summary>
[System.Serializable]
public class EnemyRotatingXPattern : IEnemyPattern
{
    [Header("Base Settings")]
    [SerializeField] private GameObject bulletPrefab;
    
    // 보스(0.1f)보다 발사 간격을 늘려 탄막 밀도를 낮춤 (난이도 하향)
    [SerializeField] private float fireRate = 0.25f;

    [Header("Rotation Settings")]
    // 일반 몹이므로 공격 전 대기 시간을 짧게 줌
    [SerializeField] private float waitBeforeRotation = 0.5f; 
    
    // 일반 몹 패턴이 너무 길어지지 않도록 1바퀴만 돌도록 하향 조정
    [SerializeField] private int rotationCount = 1;         
    
    // 초당 회전 각도 (회전 속도를 약간 낮춰 피하기 쉽게 유도 가능)
    [SerializeField] private float rotationSpeed = 60f;     

    public IEnumerator Execute(MonoBehaviour runner, EnemyContext ctx)
    {
        // 프리팹이 없으면 즉시 종료
        if (bulletPrefab == null) yield break;

        try
        {
            // 발사 전 대기
            yield return new WaitForSeconds(waitBeforeRotation);

            float elapsed = 0f;
            float currentRotationAngle = 0f;
            
            // 총 패턴 지속 시간 계산
            float totalRotationTime = (360f / rotationSpeed) * rotationCount;

            while (elapsed < totalRotationTime)
            {
                // 회전 각도 누적 적용
                currentRotationAngle += rotationSpeed * fireRate;

                // X자 형태(4방향)로 탄막 발사
                for (int i = 0; i < 4; i++)
                {
                    // 45도 기울어진 X자 형태에서 회전각을 더함
                    float finalAngle = (i * 90f) + 45f + currentRotationAngle;
                    float dirX = Mathf.Cos(finalAngle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(finalAngle * Mathf.Deg2Rad);
                    Vector2 direction = new Vector2(dirX, dirY);

                    // 몹의 현재 위치(ctx.Owner)에서 총알 생성
                    GameObject bulletObj = Object.Instantiate(bulletPrefab, ctx.Owner.position, Quaternion.identity);
                    
                    // 🌟 몹 사망 시 일괄 삭제를 위한 트래킹 등록 (규격화 준수)
                    ctx.Track(bulletObj); 

                    BulletController bullet = bulletObj.GetComponent<BulletController>();
                    if (bullet != null) 
                    {
                        // 투사체 초기화
                        bullet.Initialize(direction, ctx.Grid);
                    }
                }

                // 다음 탄 발사까지 대기
                yield return new WaitForSeconds(fireRate);
                elapsed += fireRate;
            }
        }
        finally
        {
            // 일반 몹은 그리드 조작(Subdivide)을 하지 않도록 스케일링 되었으므로,
            // Track된 오브젝트들은 몬스터가 죽을 때 Context를 통해 일괄 파괴됨.
            // 추가적인 코루틴 종료 및 해제 로직이 필요하다면 이곳에 작성
        }
    }
}