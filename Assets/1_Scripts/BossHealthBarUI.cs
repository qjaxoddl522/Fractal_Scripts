using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class BossHealthBarUI : MonoBehaviour
{
    [Header("UI Elements")]
    [Tooltip("실제 현재 체력을 나타내는 앞쪽 바 (빨간색 등)")]
    [SerializeField] private Image actualHealthFill;

    [Tooltip("피격 시 서서히 줄어드는 뒤쪽 바 (노란색/흰색 등)")]
    [SerializeField] private Image easeHealthFill;

    [Header("Animation Settings")]
    [Tooltip("뒤쪽 바가 서서히 줄어드는 속도")]
    [SerializeField] private float easeSpeed = 5f;

    private CanvasGroup canvasGroup;
    private float targetFill = 1f;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        // 평소(보스가 없을 때)에는 체력바를 완전히 숨겨둡니다.
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    // BossController가 생성될 때 이 함수를 호출하여 자신을 연결합니다.
    public void BindBoss(BossController boss)
    {
        if (boss == null) return;

        // 보스의 체력 변화 이벤트 구독
        boss.OnHpChanged += HandleHpChanged;

        // 보스가 연결되면 체력바를 화면에 나타냅니다.
        canvasGroup.alpha = 1f;
    }

    private void HandleHpChanged(int currentHp, int maxHp)
    {
        // 체력 비율(0.0 ~ 1.0) 계산
        targetFill = Mathf.Clamp01((float)currentHp / maxHp);

        // 실제 체력바는 데미지를 입는 즉시 줄어듭니다.
        if (actualHealthFill != null)
        {
            actualHealthFill.fillAmount = targetFill;
        }

        // 보스가 죽었을 때 이벤트 구독을 해제하고 체력바를 숨깁니다.
        if (currentHp <= 0)
        {
            canvasGroup.alpha = 0f;
        }
    }

    private void Update()
    {
        // 뒤쪽 바(easeHealthFill)가 앞쪽 바(targetFill)보다 크다면, 서서히 깎아내립니다.
        if (easeHealthFill != null && easeHealthFill.fillAmount > targetFill)
        {
            easeHealthFill.fillAmount = Mathf.Lerp(easeHealthFill.fillAmount, targetFill, easeSpeed * Time.deltaTime);
        }
    }
}