using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(LineRenderer), typeof(FractalScaler))]
public class ReflectingLaser : MonoBehaviour
{
    [Header("Reflection Settings")]
    [SerializeField] private int maxBounces = 2; // 최대 반사 횟수
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("플레이어, 벽, 거울(Mirror)이 포함된 레이어를 지정하세요.")]
    [SerializeField] private LayerMask hitLayers; 

    [Header("Laser Visual & Timing")]
    [SerializeField] private float baseWidth = 0.5f; 
    [SerializeField] private float warnTime = 1.0f; // 경고선 표시 시간
    [SerializeField] private float fireTime = 0.2f; // 실제 데미지가 들어가는 시간
    
    [SerializeField] private Color warnColor = new Color(1f, 0f, 0f, 0.3f);
    [SerializeField] private Color fireColor = new Color(1f, 0f, 0f, 1f);

    private LineRenderer lineRenderer;
    private FractalScaler fractalScaler; // 🌟 컴파일 에러 해결의 핵심

    public void Initialize(Vector2 startDirection, GridManager gridManager)
    {
        lineRenderer = GetComponent<LineRenderer>();
        fractalScaler = GetComponent<FractalScaler>();

        // 1. 현재 맵의 프랙탈 깊이(Depth)에 맞춰 스케일 즉시 동기화
        if (fractalScaler != null)
        {
            fractalScaler.Initialize(gridManager);
            fractalScaler.SnapToTarget(); 
        }

        // 경고 -> 발사 코루틴 시작
        StartCoroutine(LaserRoutine(startDirection));
    }

    private IEnumerator LaserRoutine(Vector2 startDirection)
    {
        // 2. 프랙탈 깊이에 맞춰 실제 레이저 두께 계산
        float currentScale = fractalScaler != null ? fractalScaler.CurrentMultiplier : 1f;
        float actualWidth = baseWidth * currentScale;

        lineRenderer.startWidth = actualWidth;
        lineRenderer.endWidth = actualWidth;

        // ==========================================
        // [경고 페이즈] 궤적만 그리고 데미지는 주지 않음
        // ==========================================
        lineRenderer.startColor = warnColor;
        lineRenderer.endColor = warnColor;
        
        // applyDamage = false 이므로 맞추기만 하고 데미지는 안 줌
        CalculateAndDrawLaser(transform.position, startDirection, actualWidth, false);

        yield return new WaitForSeconds(warnTime);

        // ==========================================
        // [발사 페이즈] 실제 붉은색으로 변하며 데미지 판정
        // ==========================================
        lineRenderer.startColor = fireColor;
        lineRenderer.endColor = fireColor;

        // applyDamage = true 이므로 플레이어에게 데미지 적용
        CalculateAndDrawLaser(transform.position, startDirection, actualWidth, true);

        yield return new WaitForSeconds(fireTime);

        Destroy(gameObject);
    }

    private void CalculateAndDrawLaser(Vector2 startPos, Vector2 direction, float laserWidth, bool applyDamage)
    {
        List<Vector3> points = new List<Vector3>();
        points.Add(startPos); 

        Vector2 currentPos = startPos;
        Vector2 currentDir = direction.normalized;
        float radius = laserWidth / 2f; 

        for (int i = 0; i <= maxBounces; i++)
        {
            // 🌟 수정: 단일 Cast가 아닌 All로 쏴서 겹쳐있는 모든 것을 찾습니다.
            RaycastHit2D[] hits = Physics2D.CircleCastAll(currentPos, radius, currentDir, maxDistance, hitLayers);
            RaycastHit2D validHit = new RaycastHit2D();
            bool hitSomething = false;

            // 🌟 겹침 방지 로직: 쏜 사람 몸 안에서 부딪힌 판정(거리가 0.1 이하)은 무시!
            foreach (var h in hits)
            {
                if (h.collider != null && h.distance > 0.1f) 
                {
                    validHit = h;
                    hitSomething = true;
                    break; // 가장 먼저 부딪힌 유효한 물체를 찾고 루프 종료
                }
            }

            if (hitSomething)
            {
                points.Add(validHit.point); 

                // 1. 플레이어 피격
                if (validHit.collider.CompareTag("Player"))
                {
                    if (applyDamage)
                    {
                        PlayerFractalHealth playerHealth = validHit.collider.GetComponent<PlayerFractalHealth>();
                        if (playerHealth != null) playerHealth.TakeDamage(1);
                    }
                    break;
                }
                
                // 2. 거울 반사 (태그 무관, 컴포넌트만 확인)
                MirrorSurface mirror = validHit.collider.GetComponent<MirrorSurface>();
                if (mirror != null) 
                {
                    // 거울 규칙대로 반사
                    Vector2 newDir = mirror.GetReflectedDirection(currentDir);
                    
                    // 반사 위치 보정
                    currentPos = validHit.point + (newDir * (radius + 0.05f)); 
                    currentDir = newDir;
                }
                // 3. 거울이 아닌 일반 벽/적
                else
                {
                    break; 
                }
            }
            else
            {
                // 허공으로 날아감
                points.Add(currentPos + currentDir * maxDistance);
                break;
            }
        }

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());
    }
}