using UnityEngine;

[RequireComponent(typeof(FractalScaler), typeof(CircleCollider2D))]
public class PlayerWaveBullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float minSpeed = 20f;
    [SerializeField] private float maxSpeed = 35f;
    [SerializeField] private float lifeTime = 3f;
    [SerializeField] private int damage = 1;

    /// <summary>초기화/증감 후의 탄 데미지(타이틀 더미 등에서 피해량으로 사용)</summary>
    public int DamageAmount => damage;

    // ==========================================
    // ?裕???곕젶(?醫듼봺 鈺곌퀗而? ?怨쀭뀱???袁る립 ??볦퍟????쇱젟
    // ==========================================
    [Header("Shatter Visuals")]
    [Tooltip("??곕젶 疫뀀챷??X??疫꿸퀣?)????뺣쑁 筌ㅼ뮇??筌ㅼ뮆? 獄쏄퀣??(1.0 = ?袁ⓥ봺???癒?궚 疫뀀챷??")]
    [SerializeField] private Vector2 lengthScaleRange = new Vector2(0.5f, 2.5f);
    
    [Tooltip("??쑵六?餓???늽???늽? ?袁⑤뮉 ??? ??얜즲 (?λ뜄?????읈 揶쏄낮猷?")]
    [SerializeField] private Vector2 spinSpeedRange = new Vector2(-720f, 720f);

    private FractalScaler fractalScaler;
    private GridManager gridManager;
    private Vector2 moveDirection;
    private float timer;
    private int _attackId;
    
    private float assignedSpeed;
    private float currentSpinSpeed; // ????곕젶筌띾슣???⑥쥙?????? ??얜즲

    // ??륁뵠??뽯툡????뽮퐣?????わ쭪????袁る립 筌?Ŋ??癰궰??
    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    /// <summary>筌앹빓而?Augment)??곗쨮 ?袁⑹읅????곕젶 ?怨?筌왖 癰귣?瑗??? ?酉鍮??덈뼄. ??밴쉐 筌욊낱??PlayerController揶쎛 ?紐꾪뀱??몃빍??</summary>
    public void AddDamage(int bonus)
    {
        if (bonus > 0)
            damage += bonus;
    }

    /// <summary>
    /// <see cref="PlayerFragmentCritSettings"/>?癒?퐣筌??紐꾪뀱. <see cref="Initialize"/> ??꾩뜎(??쎈늄??깆뵠?留욏넍riginalColor ?類ㅼ젟 ?? ?紐꾪뀱??곷튊 ??몃빍??
    /// </summary>
    public void ApplyCriticalStrike(float damageMultiplier, Color tint)
    {
        if (damageMultiplier <= 1f)
            return;

        damage = Mathf.Max(1, Mathf.RoundToInt(damage * damageMultiplier));

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            return;

        originalColor = tint;
        spriteRenderer.color = originalColor;
    }

    public void Initialize(Vector2 direction, GridManager manager, float scaleMultiplier = 1f, float speedMultiplier = 1f, int attackId = 0)
    {
        _attackId = attackId;
        gridManager = manager;
        moveDirection = direction.normalized;
    
        // ?裕?2. ??뺣쑁??띿쓺 ?類λ퉸筌?疫꿸퀡????얜즲???紐꾨뮞??됯숲?癒?퐣 ??쇱젟??獄쏄퀣????④퉲鍮??덈뼄.
        assignedSpeed = Random.Range(minSpeed, maxSpeed) * speedMultiplier;

        // ??볦퍟????????④쑴沅?(??곸읈 ??ｍ??꾨뗀諭?
        ApplyShatterVisuals(scaleMultiplier);

        fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);
    
        GetComponent<CircleCollider2D>().isTrigger = true;
    }

    private void ApplyShatterVisuals(float scaleMultiplier)
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        float randomLength = Random.Range(lengthScaleRange.x, lengthScaleRange.y);
        Vector3 currentScale = transform.localScale;
        
        // X????곕젶 疫뀀챷????Y/Z??疫꿸퀡???癒?뜞)???紐꾨뮞??됯숲?癒?퐣 ??쇱젟??獄쏄퀣????④퉲鍮먧빳?얜빍??
        transform.localScale = new Vector3(currentScale.x * randomLength * scaleMultiplier, currentScale.y * scaleMultiplier, currentScale.z * scaleMultiplier);

        transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        currentSpinSpeed = Random.Range(spinSpeedRange.x, spinSpeedRange.y);
    }

    private void Update()
    {
        timer += Time.deltaTime;

        // ?裕???롮구????덉뺘??筌왖???????????뽮퐣????梨??띿쓺(Fade-Out) 筌띾슢諭????곕젶 ?癒?덱 域밸갭???
        if (spriteRenderer != null && timer > lifeTime * 0.5f)
        {
            // ?醫륁굨 癰귣떯而?Lerp)????묐린???癒?봺????곸뒠????? ??볦퍢????쑬???뤿연 Alpha揶쏅???1?癒?퐣 0??곗쨮 繹먮‘???덈뼄.
            float fadeRatio = 1f - ((timer - lifeTime * 0.5f) / (lifeTime * 0.5f));
            spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, originalColor.a * fadeRatio);
        }

        if (timer > lifeTime)
        {
            Destroy(gameObject);
            return;
        }

        // ==========================================
        // ?裕???볦퍟???怨쀭뀱???얠눖?????猷???袁⑹읈??筌?굞???브쑬??
        // ==========================================
        
        // 1. ??볦퍟?????읈: ??猷?獄쎻뫚堉€??얜떯???띿쓺 ??뽰쁽?귐딅퓠????늽???늽? ?類ｋ빍??
        transform.Rotate(0, 0, currentSpinSpeed * Time.deltaTime);

        // 2. ?얠눖?????猷? transform.up ?源놁뵠 ?袁⑤빒 筌?Ŋ???紐?moveDirection????????嚥?
        // ???筌왖揶쎛 ?袁ⓓ®뵳????읈??롫쐭??곕즲 ?癒?삋 筌왖?類ｋ쭆 ?봔筌?쑨??獄쎻뫚堉??곗쨮 ?臾먯뺍嚥???밸선筌욌쵎???
        float currentScaledSpeed = assignedSpeed * fractalScaler.CurrentMultiplier;
        Vector2 nextPos = (Vector2)transform.position + moveDirection * (currentScaledSpeed * Time.deltaTime);

        if (!gridManager.MapBounds.Contains(nextPos))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = nextPos;
    }

    // PlayerWaveBullet.cs ??롫뼊??OnTriggerEnter2D ?봔?브쑬彛???륁젟

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Enemy"))
        {
            // ?裕?[??륁젟] 筌앸맩?????댘 ?????怨?筌왖 ?袁⑤뼎
            EnemyController enemy = collision.GetComponent<EnemyController>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
            }
            Destroy(gameObject); // ?μ빘釉?? ?얜똻?쒎쳞????댘
        }
        else if (collision.CompareTag("Boss"))
        {
            BossController boss = collision.GetComponent<BossController>();
            if (boss != null)
            {
                boss.RegisterPlayerAttack(_attackId);
                boss.TakeDamage(damage);
                Destroy(gameObject);
            }
        }
    }
    
    public void SetVisualOnly(Color visualColor)
    {
        damage = 0; 
        
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = visualColor;
            originalColor = visualColor;
        }
    }
}