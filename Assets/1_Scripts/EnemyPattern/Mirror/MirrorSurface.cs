using UnityEngine;

public class MirrorSurface : MonoBehaviour
{
    public enum ReflectionType
    {
        RelativeAngle, // 들어온 각도에서 X도 만큼 꺾음 (예: +90, -90)
        AbsoluteDirection // 무조건 지정된 방향(예: 아래쪽)으로만 튕김
    }

    [Header("Reflection Settings")]
    public ReflectionType reflectType = ReflectionType.RelativeAngle;

    [Tooltip("RelativeAngle일 경우 더해질 각도 (예: 90, -90)\nAbsoluteDirection일 경우 튕겨나갈 절대 각도 (0: 오른쪽, 90: 위)")]
    public float targetAngle = 90f;

    /// <summary>
    /// 들어온 방향 벡터를 받아, 설정된 규칙에 따라 튕겨나갈 새 방향 벡터를 반환합니다.
    /// </summary>
    public Vector2 GetReflectedDirection(Vector2 incomingDir)
    {
        if (reflectType == ReflectionType.RelativeAngle)
        {
            // 들어온 방향의 현재 각도 구하기
            float currentAngle = Mathf.Atan2(incomingDir.y, incomingDir.x) * Mathf.Rad2Deg;
            
            // 지정된 각도만큼 더해서 꺾기
            float newAngle = currentAngle + targetAngle;
            return new Vector2(Mathf.Cos(newAngle * Mathf.Deg2Rad), Mathf.Sin(newAngle * Mathf.Deg2Rad)).normalized;
        }
        else // AbsoluteDirection
        {
            // 들어온 각도 무시하고 무조건 설정된 각도로 튕기기
            return new Vector2(Mathf.Cos(targetAngle * Mathf.Deg2Rad), Mathf.Sin(targetAngle * Mathf.Deg2Rad)).normalized;
        }
    }
}