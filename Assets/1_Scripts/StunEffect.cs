using UnityEngine;

public class StunEffect : MonoBehaviour
{
    [Tooltip("공전할 Star 오브젝트 (자식)")]
    [SerializeField] private Transform star;
    [Tooltip("공전 기준 Circle 오브젝트 (자식)")]
    [SerializeField] private Transform circle;
    [Tooltip("공전 속도 (도/초)")]
    [SerializeField] private float orbitSpeed = 360f;
    [Tooltip("Star 개수 (자동 배치)")]
    [SerializeField] private int starCount = 3;
    [Tooltip("궤도 중심의 Y 오프셋 (보스 머리 위 등)")]
    [SerializeField] private float yOffset = 0.5f;

    private Transform[] stars;
    private float currentAngle;

    private void Start()
    {
        if (star == null || circle == null) return;

        stars = new Transform[starCount];
        stars[0] = star;

        for (int i = 1; i < starCount; i++)
        {
            stars[i] = Instantiate(star, transform);
        }

        PositionStars();
    }

    private void Update()
    {
        currentAngle += orbitSpeed * Time.deltaTime;
        PositionStars();
    }

    private void PositionStars()
    {
        if (circle == null || stars == null) return;

        float radiusX = circle.lossyScale.x * 0.5f;
        float radiusY = circle.lossyScale.y * 0.5f;
        float angleStep = 360f / stars.Length;

        for (int i = 0; i < stars.Length; i++)
        {
            if (stars[i] == null) continue;

            float angle = (currentAngle + angleStep * i) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * radiusX, Mathf.Sin(angle) * radiusY, 0f);
            stars[i].position = transform.position + new Vector3(0f, yOffset, 0f) + offset;
        }
    }
}
