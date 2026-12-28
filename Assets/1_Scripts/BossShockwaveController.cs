using UnityEngine;

[RequireComponent(typeof(CircleCollider2D), typeof(LineRenderer))]
public class BossShockwaveController : MonoBehaviour
{
    [Tooltip("파장이 유지되는 최대 시간")]
    [SerializeField] private float lifeTime = 0.6f;
    [Tooltip("반경 대비 선 두께 비율")]
    [SerializeField] private float widthRatio = 0.08f;

    private float targetRadius;
    private float currentRadius = 0f;
    private float expandSpeed;
    private float timer = 0f;
    private int damage = 1;
    private bool hasHitPlayer = false;

    private CircleCollider2D col;
    private LineRenderer line;
    private bool initialized = false;

    private Color baseColor = new Color(1f, 0.15f, 0.05f, 1f);

    private void Awake()
    {
        col = GetComponent<CircleCollider2D>();
        line = GetComponent<LineRenderer>();
    }

    public void Initialize(float radius, int dmg = 1)
    {
        targetRadius = radius;
        damage = dmg;
        expandSpeed = targetRadius / lifeTime;

        if (col == null) col = GetComponent<CircleCollider2D>();
        if (line == null) line = GetComponent<LineRenderer>();

        col.isTrigger = true;
        col.radius = 0f;

        float w = Mathf.Max(targetRadius * widthRatio, 0.05f);
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 48;
        line.widthMultiplier = w;
        line.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(1f, 1f));
        line.sortingOrder = 10;
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = baseColor;
        line.endColor = baseColor;

        DrawCircle(0.1f);
        initialized = true;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        if (!initialized) return;

        timer += Time.deltaTime;

        if (currentRadius < targetRadius)
        {
            currentRadius += expandSpeed * Time.deltaTime;
            col.radius = currentRadius;
            DrawCircle(currentRadius);
        }

        float alpha = Mathf.Lerp(1f, 0f, timer / lifeTime);
        Color fadeColor = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
        line.startColor = fadeColor;
        line.endColor = fadeColor;
    }

    private void DrawCircle(float radius)
    {
        float angleStep = 360f / line.positionCount;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0));
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!hasHitPlayer && collision.CompareTag("Player"))
        {
            PlayerFractalHealth health = collision.GetComponent<PlayerFractalHealth>();
            if (health != null)
            {
                health.TakeDamage(damage);
                hasHitPlayer = true;
            }
        }
    }
}
