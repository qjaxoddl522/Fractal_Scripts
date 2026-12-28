using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// <see cref="PlayerFractalHealth"/>의 이벤트를 구독해 하트 UI를 역동적으로 표현합니다.
/// 피격 시: Punch Scale → 빨간 플래시 → Destroy + 전체 UI Shake
/// 회복 시: Pop-in Bounce + 초록 글로우 플래시
/// </summary>
[DisallowMultipleComponent]
public class PlayerHealthView : MonoBehaviour
{
    [SerializeField] private PlayerFractalHealth health;

    [Header("하트 프리팹")]
    [Tooltip("Image 컴포넌트를 가진 하트 한 칸 프리팹")]
    [SerializeField] private GameObject heartPrefab;

    [Header("부모")]
    [SerializeField] private Transform backgroundParent;
    [SerializeField] private Transform foregroundParent;

    [Header("색")]
    [SerializeField] private Color backgroundColor = new Color(1f, 1f, 1f, 0.25f);
    [SerializeField] private Color foregroundColor = Color.red;

    [Header("피격 연출")]
    [SerializeField] private Color damageFlashColor = Color.white;
    [SerializeField] private float damagePunchScale = 1.6f;
    [SerializeField] private float damagePunchDuration = 0.15f;
    [SerializeField] private float damageFlashDuration = 0.1f;
    [SerializeField] private float shakeIntensity = 8f;
    [SerializeField] private float shakeDuration = 0.25f;

    [Header("회복 연출")]
    [SerializeField] private Color healGlowColor = new Color(0.2f, 1f, 0.4f, 1f);
    [SerializeField] private float healBounceOvershoot = 1.35f;
    [SerializeField] private float healBounceDuration = 0.3f;
    [SerializeField] private float healGlowDuration = 0.25f;

    private int _current;
    private int _max;
    private bool _isDepleted;
    private bool _initialized;

    private readonly List<GameObject> _backgroundHearts = new List<GameObject>();
    private readonly List<GameObject> _foregroundHearts = new List<GameObject>();

    private Coroutine _shakeCoroutine;
    private Vector3 _foregroundParentOrigin;

    public int Current => _current;
    public int Max => _max;
    public int Missing => Mathf.Max(0, _max - _current);
    public float Ratio => _max > 0 ? (float)_current / _max : 0f;
    public bool IsDepleted => _isDepleted;

    /// <summary>현재, 최대, 비율</summary>
    public event Action<int, int, float> OnChanged;

    /// <summary>체력이 0이 된 직후 한 번</summary>
    public event Action OnDepleted;

    private void Awake()
    {
        if (health == null)
            health = GetComponent<PlayerFractalHealth>();
    }

    private void OnEnable()
    {
        if (health == null)
            return;

        health.OnHeartsChanged += HandleHeartsChanged;
        health.OnDepleted += HandleDepleted;

        if (foregroundParent != null)
            _foregroundParentOrigin = foregroundParent.localPosition;

        _initialized = false;
        HandleHeartsChanged(health.CurrentHearts, health.MaxHearts);
        StartCoroutine(EnableEffectsNextFrame());
    }

    private IEnumerator EnableEffectsNextFrame()
    {
        yield return null;
        _initialized = true;
    }

    private void OnDisable()
    {
        if (health == null)
            return;

        health.OnHeartsChanged -= HandleHeartsChanged;
        health.OnDepleted -= HandleDepleted;

        if (_shakeCoroutine != null)
        {
            StopCoroutine(_shakeCoroutine);
            _shakeCoroutine = null;
            if (foregroundParent != null)
                foregroundParent.localPosition = _foregroundParentOrigin;
        }
    }

    private void HandleHeartsChanged(int current, int max)
    {
        int prevCurrent = _current;
        bool maxChanged = _max != max;
        _current = current;
        _max = max;
        _isDepleted = current <= 0;

        if (maxChanged)
            RebuildBackground();

        if (_initialized && current < prevCurrent)
            SyncForegroundWithDamageEffect(prevCurrent);
        else if (_initialized && current > prevCurrent)
            SyncForegroundWithHealEffect(prevCurrent);
        else
            SyncForegroundImmediate();

        OnChanged?.Invoke(_current, _max, Ratio);
    }

    private void HandleDepleted()
    {
        _isDepleted = true;
        OnDepleted?.Invoke();
    }

    // ──────────────────────────────────────
    // 배경 (max 슬롯)
    // ──────────────────────────────────────

    private void RebuildBackground()
    {
        if (heartPrefab == null || backgroundParent == null)
            return;

        for (int i = _backgroundHearts.Count - 1; i >= 0; i--)
        {
            if (_backgroundHearts[i] != null)
                Destroy(_backgroundHearts[i]);
        }
        _backgroundHearts.Clear();

        for (int i = 0; i < _max; i++)
        {
            GameObject go = Instantiate(heartPrefab, backgroundParent);
            ApplyColor(go, backgroundColor);
            _backgroundHearts.Add(go);
        }
    }

    // ──────────────────────────────────────
    // 전경 (current 슬롯) — 즉시 동기화
    // ──────────────────────────────────────

    private void SyncForegroundImmediate()
    {
        if (heartPrefab == null || foregroundParent == null)
            return;

        while (_foregroundHearts.Count < _current)
        {
            GameObject go = Instantiate(heartPrefab, foregroundParent);
            ApplyColor(go, foregroundColor);
            _foregroundHearts.Add(go);
        }

        while (_foregroundHearts.Count > _current)
        {
            int last = _foregroundHearts.Count - 1;
            if (_foregroundHearts[last] != null)
                Destroy(_foregroundHearts[last]);
            _foregroundHearts.RemoveAt(last);
        }
    }

    // ──────────────────────────────────────
    // 피격 연출: Punch Scale → Flash → Destroy + Shake
    // ──────────────────────────────────────

    private void SyncForegroundWithDamageEffect(int prevCount)
    {
        if (heartPrefab == null || foregroundParent == null)
        {
            SyncForegroundImmediate();
            return;
        }

        int toRemove = prevCount - _current;
        for (int i = 0; i < toRemove; i++)
        {
            int idx = _foregroundHearts.Count - 1;
            if (idx < 0) break;

            GameObject target = _foregroundHearts[idx];
            _foregroundHearts.RemoveAt(idx);

            if (target != null)
                StartCoroutine(DamageHeartCoroutine(target));
        }

        if (_shakeCoroutine != null)
            StopCoroutine(_shakeCoroutine);
        _shakeCoroutine = StartCoroutine(ShakeCoroutine());
    }

    private IEnumerator DamageHeartCoroutine(GameObject heart)
    {
        RectTransform rt = heart.GetComponent<RectTransform>();
        Image img = heart.GetComponent<Image>();

        // Punch Scale: 1 → damagePunchScale → 0
        if (rt != null)
        {
            Vector3 originalScale = rt.localScale;
            float t = 0f;
            while (t < damagePunchDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / damagePunchDuration);
                float s = Mathf.Lerp(damagePunchScale, 0f, u * u);
                rt.localScale = originalScale * s;
                yield return null;
            }
        }

        // Flash: 빨간 → 흰색 번쩍
        if (img != null)
        {
            img.color = damageFlashColor;
            float t = 0f;
            while (t < damageFlashDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / damageFlashDuration);
                img.color = Color.Lerp(damageFlashColor, Color.clear, u);
                yield return null;
            }
        }

        Destroy(heart);
    }

    private IEnumerator ShakeCoroutine()
    {
        if (foregroundParent == null)
            yield break;

        float t = 0f;
        while (t < shakeDuration)
        {
            t += Time.unscaledDeltaTime;
            float decay = 1f - Mathf.Clamp01(t / shakeDuration);
            float offsetX = UnityEngine.Random.Range(-1f, 1f) * shakeIntensity * decay;
            float offsetY = UnityEngine.Random.Range(-1f, 1f) * shakeIntensity * decay;
            foregroundParent.localPosition = _foregroundParentOrigin + new Vector3(offsetX, offsetY, 0f);
            yield return null;
        }

        foregroundParent.localPosition = _foregroundParentOrigin;
        _shakeCoroutine = null;
    }

    // ──────────────────────────────────────
    // 회복 연출: Pop-in Bounce + 초록 Glow
    // ──────────────────────────────────────

    private void SyncForegroundWithHealEffect(int prevCount)
    {
        if (heartPrefab == null || foregroundParent == null)
        {
            SyncForegroundImmediate();
            return;
        }

        while (_foregroundHearts.Count < _current)
        {
            GameObject go = Instantiate(heartPrefab, foregroundParent);
            ApplyColor(go, foregroundColor);
            _foregroundHearts.Add(go);

            bool isNewlyHealed = _foregroundHearts.Count > prevCount;
            if (isNewlyHealed)
                StartCoroutine(HealHeartCoroutine(go));
        }
    }

    private IEnumerator HealHeartCoroutine(GameObject heart)
    {
        RectTransform rt = heart.GetComponent<RectTransform>();
        Image img = heart.GetComponent<Image>();

        Vector3 targetScale = rt != null ? rt.localScale : Vector3.one;

        // Pop-in: 0 → overshoot → 1 (ease-out bounce feel)
        if (rt != null)
        {
            rt.localScale = Vector3.zero;
            float t = 0f;
            while (t < healBounceDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / healBounceDuration);
                float s = BounceEaseOut(u, healBounceOvershoot);
                rt.localScale = targetScale * s;
                yield return null;
            }
            rt.localScale = targetScale;
        }

        // Glow: 초록 → 원래 색
        if (img != null)
        {
            img.color = healGlowColor;
            float t = 0f;
            while (t < healGlowDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / healGlowDuration);
                img.color = Color.Lerp(healGlowColor, foregroundColor, u);
                yield return null;
            }
            img.color = foregroundColor;
        }
    }

    /// <summary>0→overshoot→1 형태의 바운스 커브</summary>
    private static float BounceEaseOut(float t, float overshoot)
    {
        if (t < 0.5f)
        {
            float u = t / 0.5f;
            return Mathf.Lerp(0f, overshoot, u);
        }
        else
        {
            float u = (t - 0.5f) / 0.5f;
            return Mathf.Lerp(overshoot, 1f, u * u);
        }
    }

    // ──────────────────────────────────────

    private static void ApplyColor(GameObject go, Color color)
    {
        if (go == null)
            return;
        Image image = go.GetComponent<Image>();
        if (image != null)
            image.color = color;
    }
}
