using System.Collections;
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
    [SerializeField] private TMP_Text critChanceText;
    [SerializeField] private TMP_Text critDamageText;

    [Header("Flash")]
    [SerializeField] private Color flashColor = new Color(1f, 0.9f, 0.3f, 1f);
    [SerializeField] private float flashDuration = 0.4f;

    private float lastMoveSpeed = -1f;
    private int lastBulletCount = -1;
    private int lastBulletDamage = -1;
    private int lastMaxHealth = -1;
    private float lastCritChance = -1f;
    private float lastCritDamage = -1f;
    private bool initialized;

    private void Start()
    {
        if (playerCritSettings == null && player != null)
            playerCritSettings = player.GetComponent<PlayerFragmentCritSettings>();

        StartCoroutine(EnableFlashNextFrame());
    }

    private IEnumerator EnableFlashNextFrame()
    {
        yield return null;
        initialized = true;
    }

    private void Update()
    {
        if (player == null || playerHealth == null) return;

        if (moveSpeedText != null && lastMoveSpeed != player.MoveSpeed)
        {
            lastMoveSpeed = player.MoveSpeed;
            moveSpeedText.text = $"이동 속도: {lastMoveSpeed:F1}";
            Flash(moveSpeedText);
        }

        if (bulletCountText != null && lastBulletCount != player.WaveBulletCount)
        {
            lastBulletCount = player.WaveBulletCount;
            bulletCountText.text = $"파편 수: {lastBulletCount}";
            Flash(bulletCountText);
        }

        int currentDamage = 1 + player.WaveBulletDamageBonus;
        if (bulletDamageText != null && lastBulletDamage != currentDamage)
        {
            lastBulletDamage = currentDamage;
            bulletDamageText.text = $"파편 피해: {lastBulletDamage}";
            Flash(bulletDamageText);
        }

        if (maxHealthText != null && lastMaxHealth != playerHealth.MaxHearts)
        {
            lastMaxHealth = playerHealth.MaxHearts;
            maxHealthText.text = $"최대 체력: {lastMaxHealth}";
            Flash(maxHealthText);
        }

        if (playerCritSettings != null && critChanceText != null && lastCritChance != playerCritSettings.CritChance)
        {
            lastCritChance = playerCritSettings.CritChance;
            critChanceText.text = $"치명타 확률: {lastCritChance * 100f:F0}%";
            Flash(critChanceText);
        }

        if (playerCritSettings != null && critDamageText != null && lastCritDamage != playerCritSettings.CritDamageMultiplier)
        {
            lastCritDamage = playerCritSettings.CritDamageMultiplier;
            critDamageText.text = $"치명타 배율: x{lastCritDamage:F1}";
            Flash(critDamageText);
        }
    }

    private void Flash(TMP_Text text)
    {
        if (!initialized || text == null) return;
        StartCoroutine(FlashRoutine(text));
    }

    private IEnumerator FlashRoutine(TMP_Text text)
    {
        Color original = text.color;
        text.color = flashColor;

        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.unscaledDeltaTime;
            text.color = Color.Lerp(flashColor, original, Mathf.Clamp01(t / flashDuration));
            yield return null;
        }

        text.color = original;
    }
}
