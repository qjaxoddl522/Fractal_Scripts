using UnityEngine;

public class EnemyAimAtPlayer : MonoBehaviour
{
    [Header("Target Settings")]
    [Tooltip("플레이어의 Transform을 직접 넣거나 비워두면 태그로 찾습니다.")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private string playerTag = "Player";

    [Header("Rotation Settings")]
    [Tooltip("회전 속도 (수치가 높을수록 플레이어를 더 빨리 따라갑니다)")]
    [SerializeField] private float rotationSpeed = 8f;

    [Tooltip("스프라이트 방향 보정값 (스프라이트가 기본적으로 오른쪽(0도)을 보지 않는다면 조절하세요. 주로 -90 또는 90)")]
    [SerializeField] private float angleOffset = 0f;

    // 🌟 바로 이 부분이 추가되었습니다! 외부에서 조준을 켜고 끌 수 있게 해주는 스위치입니다.
    public bool CanAim { get; set; } = true; 

    private void Start()
    {
        // 인스펙터에서 플레이어를 연결하지 않았다면 태그로 자동 검색
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
        }
    }

    private void Update()
    {
        // 플레이어가 없거나 죽었거나, 조준이 정지된 상태(CanAim == false)라면 회전하지 않음
        if (playerTransform == null || !CanAim) return;

        AimAtTarget();
    }

    private void AimAtTarget()
    {
        // 1. 플레이어를 향하는 방향 벡터 계산
        Vector2 direction = playerTransform.position - transform.position;

        // 2. 방향 벡터를 각도(Degree)로 변환
        float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        // 스프라이트 이미지의 기본 방향에 맞춰 오프셋 더하기
        targetAngle += angleOffset;

        // 3. 목표 회전값(Quaternion) 생성
        Quaternion targetRotation = Quaternion.Euler(0, 0, targetAngle);

        // 4. 현재 회전값에서 목표 회전값으로 부드럽게 보간(Slerp)하며 회전
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }
}