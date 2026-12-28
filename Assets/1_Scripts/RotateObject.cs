using UnityEngine;

public sealed class RotateObject : MonoBehaviour
{
    [Header("회전 설정")]
    [Tooltip("초당 회전할 속도입니다.")]
    public float rotationSpeed = 100f;

    [Tooltip("회전 방향 (시계 방향은 음수, 반시계 방향은 양수)")]
    public bool clockwise = true;

    void Update()
    {
        // 방향 결정
        float direction = clockwise ? -1f : 1f;
        
        // 회전 연산: Z축을 기준으로 회전 (2D 게임 기준)
        transform.Rotate(0, 0, direction * rotationSpeed * Time.deltaTime);
    }
}