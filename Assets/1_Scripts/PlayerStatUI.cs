using UnityEngine;
using TMPro;

public class PlayerStatUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerFractalHealth playerHealth;
    [SerializeField] private PlayerFragmentCritSettings playerCritSettings;

    [Header("UI Texts")]
    [SerializeField] private TMP_Text moveSpeedText;
    [SerializeField] private TMP_Text bulletCountText;
    [SerializeField] private TMP_Text bulletDamageText;
    [SerializeField] private TMP_Text maxHealthText;
    // 💡 [추가] 크리티컬 UI 텍스트
    [SerializeField] private TMP_Text critChanceText;
    [SerializeField] private TMP_Text critDamageText;

    private float lastMoveSpeed = -1f;
    private int lastBulletCount = -1;
    private int lastBulletDamage = -1;
    private int lastMaxHealth = -1;
    private float lastCritChance = -1f;
    private float lastCritDamage = -1f;

    private void Start()
    {
        if (playerCritSettings == null && player != null)
        {
            playerCritSettings = player.GetComponent<PlayerFragmentCritSettings>();
        }
    }

    private void Update()
    {
        if (player == null || playerHealth == null) return;

        // 1. 이동 속도
        if (moveSpeedText != null && lastMoveSpeed != player.MoveSpeed)
        {
            lastMoveSpeed = player.MoveSpeed;
            moveSpeedText.text = $"이동 속도: {lastMoveSpeed:F1}"; 
        }

        // 2. 파편 개수
        if (bulletCountText != null && lastBulletCount != player.WaveBulletCount)
        {
            lastBulletCount = player.WaveBulletCount;
            bulletCountText.text = $"파편 수: {lastBulletCount}";
        }

        // 3. 파편 데미지
        int currentDamage = 1 + player.WaveBulletDamageBonus;
        if (bulletDamageText != null && lastBulletDamage != currentDamage)
        {
            lastBulletDamage = currentDamage;
            bulletDamageText.text = $"파편 피해: {lastBulletDamage}";
        }

        // 4. 최대 체력
        if (maxHealthText != null && lastMaxHealth != playerHealth.MaxHearts)
        {
            lastMaxHealth = playerHealth.MaxHearts;
            maxHealthText.text = $"최대 체력: {lastMaxHealth}";
        }

        // 5. 크리티컬 확률 (0.05 -> 5% 로 변환해서 표시)
        if (playerCritSettings != null && critChanceText != null && lastCritChance != playerCritSettings.CritChance)
        {
            lastCritChance = playerCritSettings.CritChance;
            critChanceText.text = $"치명타 확률: {lastCritChance * 100f:F0}%";
        }

        // 6. 크리티컬 배율
        if (playerCritSettings != null && critDamageText != null && lastCritDamage != playerCritSettings.CritDamageMultiplier)
        {
            lastCritDamage = playerCritSettings.CritDamageMultiplier;
            critDamageText.text = $"치명타 배율: x{lastCritDamage:F1}";
        }
    }
}