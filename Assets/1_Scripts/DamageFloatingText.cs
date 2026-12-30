using UnityEngine;
using TMPro;

[RequireComponent(typeof(FractalScaler), typeof(TextMeshPro))]
public class DamageFloatingText : MonoBehaviour
{
    [Header("Damage Visuals")]
    [Tooltip("기준이 되는 최소 데미지")]
    [SerializeField] private int minDamageRef = 1;
    [Tooltip("기준이 되는 최대 데미지")]
    [SerializeField] private int maxDamageRef = 10;

    [Tooltip("최소 데미지일 때의 색상 (기본 흰색)")]
    [SerializeField] private Color minColor = Color.white;
    [Tooltip("최대 데미지일 때의 색상 (기본 주황색)")]
    [SerializeField] private Color maxColor = new Color(1f, 0.5f, 0f);

    [Tooltip("최대 데미지일 때 커질 배율 (기본 크기의 몇 배?)")]
    [SerializeField] private float maxSizeMultiplier = 2.0f;

    [Header("Juicy Animation Settings")]
    [Tooltip("텍스트가 튀어오를 때의 힘 (X: 좌우 분산, Y: 위로 솟구치는 힘)")]
    [SerializeField] private Vector2 popVelocityX = new Vector2(-3.5f, 3.5f); // 좌우 퍼짐을 넓힘
    [SerializeField] private Vector2 popVelocityY = new Vector2(4f, 7f);      // 위로 솟구치는 힘 강화
    
    [Tooltip("공기 저항 (값이 클수록 위로 솟구친 뒤 금방 멈춥니다)")]
    [SerializeField] private float drag = 5f;

    [Tooltip("텍스트가 유지되는 시간")]
    [SerializeField] private float lifeTime = 0.8f;

    [Header("Curves")]
    [Tooltip("크기 변화 (기본값: 0 -> 확 커짐 -> 원래 크기 -> 살짝 작아짐)")]
    [SerializeField] private AnimationCurve scaleCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 15f), 
        new Keyframe(0.15f, 1.4f, 0f, 0f), 
        new Keyframe(0.3f, 1f, 0f, 0f), 
        new Keyframe(1f, 0.6f, -1f, 0f)
    );

    [Tooltip("알파(투명도) 페이드아웃 커브 (마지막에 스르륵 사라짐)")]
    [SerializeField] private AnimationCurve alphaCurve = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.7f, 1f),
        new Keyframe(1f, 0f)
    );

    private TextMeshPro textMesh;
    private FractalScaler fractalScaler;
    private float timer = 0f;
    private Color currentColor;

    private Vector3 velocity;
    private float targetBaseScale;
    private float fixedMultiplier;

    private void Awake()
    {
        textMesh = GetComponent<TextMeshPro>();
        fractalScaler = GetComponent<FractalScaler>();
    }

    public void Initialize(int damage, GridManager gridManager)
    {
        Initialize(damage, gridManager, -1f);
    }

    /// <summary>플레이어가 서 있는 깊이에 따른 <see cref="FractalScaler.CurrentMultiplier"/>. 없으면 false.</summary>
    public static bool TryGetPlayerFractalMultiplier(out float multiplier)
    {
        multiplier = 1f;
        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) return false;
        FractalScaler fs = player.GetComponent<FractalScaler>();
        if (fs == null) return false;
        multiplier = fs.CurrentMultiplier;
        return multiplier > 0f;
    }

    /// <summary>데미지 텍스트의 튀는 거리·최종 스케일에 쓰는 값. <b>플레이어 Fractal(depth) 배율이 있으면 그걸</b> 쓰고, 없으면 ownerFallback, 그다음 1.</summary>
    public static float GetDamageTextDisplayScale(float ownerFallback = -1f)
    {
        if (TryGetPlayerFractalMultiplier(out float p) && p > 0f)
            return p;
        if (ownerFallback > 0f)
            return ownerFallback;
        return 1f;
    }

    public void Initialize(int damage, GridManager gridManager, float ownerMultiplier)
    {
        textMesh.text = damage.ToString();

        float t = Mathf.Clamp01((float)(damage - minDamageRef) / (maxDamageRef - minDamageRef));

        currentColor = Color.Lerp(minColor, maxColor, t);
        textMesh.color = currentColor;

        targetBaseScale = Mathf.Lerp(1f, maxSizeMultiplier, t);

        fractalScaler.Initialize(gridManager);

        // size/velocity: 호출부가 GetDamageTextDisplayScale(.)으로 플레이어 depth(Fractal) 우선 스케일을 넣음
        fixedMultiplier = ownerMultiplier > 0f ? ownerMultiplier : fractalScaler.CurrentMultiplier;

        // ==========================================
        // 💡 [수정] 시작 위치 흩뿌리기 코드 삭제 (동일한 점에서 스폰)
        // 대신 튀어오르는 속도(Velocity)만 강력하게 랜덤 부여하여 분수처럼 뿜어지게 함
        // ==========================================
        velocity = new Vector3(
            Random.Range(popVelocityX.x, popVelocityX.y),
            Random.Range(popVelocityY.x, popVelocityY.y),
            0f
        );

        // 초기 크기는 0
        transform.localScale = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (fractalScaler == null) return;

        timer += Time.deltaTime;
        float normalizedTime = timer / lifeTime;

        if (timer > lifeTime)
        {
            Destroy(gameObject);
            return;
        }

        // 1. 팝 무브먼트 (공기 저항 마찰 적용)
        velocity = Vector3.Lerp(velocity, Vector3.zero, drag * Time.deltaTime);
        transform.position += velocity * fixedMultiplier * Time.deltaTime;

        // 2. 쫀득한 팝 스케일 애니메이션
        float scaleEval = scaleCurve.Evaluate(normalizedTime);
        transform.localScale = Vector3.one * (targetBaseScale * scaleEval * fixedMultiplier);

        // 3. 투명도(Fade-out) 처리
        float alpha = alphaCurve.Evaluate(normalizedTime);
        currentColor.a = alpha;
        textMesh.color = currentColor;
    }
}