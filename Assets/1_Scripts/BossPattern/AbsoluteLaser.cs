using UnityEngine;
using System.Collections;

[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class AbsoluteLaser : MonoBehaviour
{
    [Header("Color Settings")]
    [Tooltip("경고 상태일 때의 색상 및 투명도 (알파값을 낮춰 반투명하게 설정하세요)")]
    [SerializeField] private Color warnColor = new Color(1f, 0f, 0f, 0.3f);

    [Tooltip("실제 타격(발사) 상태일 때의 색상 및 투명도")]
    [SerializeField] private Color fireColor = new Color(1f, 0f, 0f, 1f);

    private SpriteRenderer sr;
    private BoxCollider2D col;

    public void Initialize(Vector2 size, float warnTime, float fireTime, bool isFill = false, bool hasCollider = true)
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<BoxCollider2D>();

        col.isTrigger = true;
        col.enabled = false; // 발사 전까지는 무조건 비활성화

        // Fill 모드가 아니라면 처음부터 꽉 찬 스케일 적용
        if (!isFill) transform.localScale = new Vector3(size.x, size.y, 1f);

        StartCoroutine(LaserRoutine(size, warnTime, fireTime, isFill, hasCollider));
    }

    private IEnumerator LaserRoutine(Vector2 size, float warnTime, float fireTime, bool isFill, bool hasCollider)
    {
        // 1. [경고 페이즈] - 투명도 0부터 시작
        Color startWarnColor = new Color(warnColor.r, warnColor.g, warnColor.b, 0f);
        sr.color = startWarnColor;

        float timer = 0f;

        // 스케일 변화를 위한 변수 설정 (isFill이 true일 때 사용)
        bool isHorizontal = size.x > size.y;
        Vector3 startScale = isHorizontal ? new Vector3(size.x, 0f, 1f) : new Vector3(0f, size.y, 1f);
        Vector3 endScale = new Vector3(size.x, size.y, 1f);

        if (isFill)
        {
            transform.localScale = startScale;
        }

        // warnTime 동안 투명도(Alpha)와 두께(isFill)가 동시에 서서히 차오름
        while (timer < warnTime)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / warnTime);

            // 알파값 Lerp (isFill 여부와 상관없이 항상 실행)
            sr.color = Color.Lerp(startWarnColor, warnColor, t);

            // 스케일 Lerp (isFill 옵션이 켜져 있을 때만 실행)
            if (isFill)
            {
                transform.localScale = Vector3.Lerp(startScale, endScale, t);
            }

            yield return null;
        }

        // 경고 페이즈 종료 시 목표치로 정확히 보정
        sr.color = warnColor;
        if (isFill) transform.localScale = endScale;

        // 2. [발사 페이즈]
        sr.color = fireColor;
        if (hasCollider) col.enabled = true;

        yield return new WaitForSeconds(fireTime);

        // 3. [종료]
        Destroy(gameObject);
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PlayerFractalHealth playerHealth = collision.GetComponent<PlayerFractalHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(1);
            }
        }
    }
}