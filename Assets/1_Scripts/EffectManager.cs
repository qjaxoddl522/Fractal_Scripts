using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임에 쓰이는 모든 이펙트 프리팹을 한 곳에서 관리하는 싱글톤.
/// 호출부는 EffectId enum 만 알면 되고, 실제 프리팹 스왑·튜닝은 이 매니저 한 곳에서만 한다.
///
/// 사용 예시:
///     EffectManager.Instance.Play(EffectId.EnemyDeath, transform.position, fractalScaler.CurrentMultiplier);
///
/// 씬에 반드시 하나 존재해야 한다 (GameManager 와 같은 스타일).
/// </summary>
public class EffectManager : MonoBehaviour
{
    public static EffectManager Instance { get; private set; }

    [System.Serializable]
    private struct Entry
    {
        public EffectId id;
        public FractalEffect prefab;
    }

    [Header("Registered Effects")]
    [Tooltip("EffectId ↔ 프리팹 매핑. 중복 id는 뒤에 등록된 것이 우선.")]
    [SerializeField] private Entry[] entries;

    private Dictionary<EffectId, FractalEffect> lookup;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        BuildLookup();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildLookup()
    {
        int capacity = entries != null ? entries.Length : 0;
        lookup = new Dictionary<EffectId, FractalEffect>(capacity);

        if (entries == null) return;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry e = entries[i];
            if (e.id == EffectId.None || e.prefab == null) continue;

            if (lookup.ContainsKey(e.id))
            {
                Debug.LogWarning($"[EffectManager] Duplicate EffectId: {e.id} — overriding with later entry.");
            }
            lookup[e.id] = e.prefab;
        }
    }

    /// <summary>
    /// 지정된 위치에 이펙트를 스폰하고 프랙탈 배율을 주입한다.
    /// id 가 None 이거나 등록되지 않은 경우 조용히 null 반환(경고 로그는 남김).
    /// </summary>
    public FractalEffect Play(EffectId id, Vector3 position, float fractalMultiplier = 1f)
    {
        return Play(id, position, Quaternion.identity, fractalMultiplier);
    }

    /// <summary>회전값까지 지정하는 오버로드.</summary>
    public FractalEffect Play(EffectId id, Vector3 position, Quaternion rotation, float fractalMultiplier = 1f)
    {
        if (id == EffectId.None) return null;
        if (lookup == null) BuildLookup();

        if (!lookup.TryGetValue(id, out FractalEffect prefab) || prefab == null)
        {
            Debug.LogWarning($"[EffectManager] Effect not registered: {id}");
            return null;
        }

        FractalEffect fx = Instantiate(prefab, position, rotation);
        fx.Play(fractalMultiplier);
        return fx;
    }

    /// <summary>
    /// 호출부 편의용 static wrapper. Instance 가 없으면 조용히 무시(씬 전환 타이밍 방어).
    /// </summary>
    public static FractalEffect Spawn(EffectId id, Vector3 position, float fractalMultiplier = 1f)
    {
        if (Instance == null)
        {
            Debug.LogWarning("[EffectManager] Instance is null — effect skipped.");
            return null;
        }
        return Instance.Play(id, position, fractalMultiplier);
    }

    /// <summary>
    /// 이펙트를 지정한 부모 transform의 자식으로 스폰한다.
    /// 부모 hierarchy의 lossyScale이 자식 파티클(Scaling Mode = Hierarchy)에 자동 반영되므로,
    /// FractalEffect 내부에서 transform.localScale / startSpeed / gravity에 추가 multiplier를 곱하지 않는다(=1f 전달).
    /// 부모가 FractalScaler 등으로 스케일링되는 엔티티(플레이어 등)에 붙는 이펙트에 사용.
    /// </summary>
    public FractalEffect PlayAsChild(EffectId id, Transform parent, Vector3 localPosition = default)
    {
        if (id == EffectId.None) return null;
        if (parent == null)
        {
            Debug.LogWarning($"[EffectManager] PlayAsChild requires non-null parent (id={id}).");
            return null;
        }
        if (lookup == null) BuildLookup();

        if (!lookup.TryGetValue(id, out FractalEffect prefab) || prefab == null)
        {
            Debug.LogWarning($"[EffectManager] Effect not registered: {id}");
            return null;
        }

        FractalEffect fx = Instantiate(prefab, parent);
        fx.transform.localPosition = localPosition;
        fx.transform.localRotation = Quaternion.identity;
        fx.Play(1f);
        return fx;
    }

    /// <summary>PlayAsChild의 static wrapper.</summary>
    public static FractalEffect SpawnAsChild(EffectId id, Transform parent, Vector3 localPosition = default)
    {
        if (Instance == null)
        {
            Debug.LogWarning("[EffectManager] Instance is null — effect skipped.");
            return null;
        }
        return Instance.PlayAsChild(id, parent, localPosition);
    }
}
