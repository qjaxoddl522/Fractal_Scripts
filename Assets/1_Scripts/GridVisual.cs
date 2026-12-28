using UnityEngine;

public class GridVisual : MonoBehaviour
{
    [Header("LineRenderer 기본값")]
    [SerializeField] private bool useWorldSpace = false;
    [SerializeField] private float lineWidth = 0.01f;
    [SerializeField] private Color lineColor = Color.black;
    [SerializeField] private int sortingOrder = 1;
    [Tooltip("바깥(Exit) 공격 가능 벽 색상 — 상위 차원으로 나가는 테두리")]
    [SerializeField] private Color highlightColor = new Color(1f, 0.5f, 0f); // 기본 오렌지색

    [Tooltip("안쪽(Enter) 공격 가능 벽 색상 — 1단계 안쪽 프랙탈의 테두리. 현재는 Exit과 같은 값으로 두되, 필요 시 분화 가능")]
    [SerializeField] private Color enterHighlightColor = new Color(1f, 0.5f, 0f);

    [SerializeField] private Color bossBoundaryColor = Color.red;
    
    [Tooltip("다음 레벨로 진입하기 위해 선택 가능한 방의 테두리 색상")]
    [SerializeField] private Color choiceHighlightColor = Color.cyan;

    [Tooltip("보스 처치 후 고정 보상(체력 회복 + 모든 스탯 증가) 프랙탈의 테두리 색상. 밝은 노랑 권장.")]
    [SerializeField] private Color postBossRewardHighlightColor = new Color(1f, 0.95f, 0.2f);
    public Color BossBoundaryColor => bossBoundaryColor;
    public Color ChoiceHighlightColor => choiceHighlightColor;
    public Color PostBossRewardHighlightColor => postBossRewardHighlightColor;
    
    [Header("색상 전환 연출")]
    [Tooltip("선 색상이 부드럽게 바뀌는 속도 (낮을수록 천천히 켜짐, 10~15 추천)")]
    [SerializeField] private float colorLerpSpeed = 12f;
    
    [Header("Face Settings (상대적 명도 조절)")]
    [Tooltip("플레이어와 같은 깊이(또는 더 얕은 부모 방)에 덮어씌울 기본 검은색 알파값")]
    [SerializeField] private float baseFaceAlpha = 0.05f;
    
    [Tooltip("플레이어보다 1단계 깊어질 때마다(작은 방일수록) 추가로 덮어씌울 알파값")]
    [SerializeField] private float depthDarkenStep = 0.15f;
    
    [Tooltip("플레이어보다 1단계 얕아질 때마다(상위 부모 방일수록) 덮어씌울 흰색 알파값 (0.03 ~ 0.05 추천)")]
    [SerializeField] private float depthBrightenStep = 0.03f;
    
    [Header("Broken Line Settings (파괴된 선)")]
    [Tooltip("벽이 파괴되어 쿨타임이 도는 동안의 선 알파(투명도) 값 (0.2 추천)")]
    [SerializeField] private float brokenLineAlpha = 0.2f;

    // 캡슐화: 다른 스크립트에서 값을 안전하게 읽어갈 수 있도록 프로퍼티 개방
    public float BrokenLineAlpha => brokenLineAlpha;
    
    public float BaseFaceAlpha => baseFaceAlpha;
    public float DepthDarkenStep => depthDarkenStep;
    public float DepthBrightenStep => depthBrightenStep;
    public float ColorLerpSpeed => colorLerpSpeed;
    
    // 하위 호환용 별칭. 신규 호출부는 ExitHighlightColor / EnterHighlightColor를 사용할 것.
    public Color HighlightColor => highlightColor;
    public Color ExitHighlightColor => highlightColor;
    public Color EnterHighlightColor => enterHighlightColor;

    [Tooltip("비워두면 코드가 자동으로 Sprites/Default 재질을 생성합니다.")]
    [SerializeField] private Material outlineMaterial;

    // ==========================================
    // [추가] 뎁스에 따른 굵기 배율 조절 변수 (인스펙터 노출)
    // ==========================================
    [Header("선 굵기 배율 (차원 경계선 강조)")]
    [Tooltip("맵 전체를 감싸는 가장 바깥 테두리의 굵기 배율")]
    [SerializeField] private float mapBoundaryMultiplier = 4.0f;
    
    [Tooltip("차원을 나눈 부모 방(서브 그리드)의 굵기 배율")]
    [SerializeField] private float parentBoundaryMultiplier = 2.5f;
    
    [Tooltip("일반적인 가장 얇은 안쪽 방들의 굵기 배율")]
    [SerializeField] private float innerCellMultiplier = 1.0f;

    // 다른 스크립트에서 값을 읽어갈 수 있도록 프로퍼티(Property)로 개방
    public float MapBoundaryMultiplier => mapBoundaryMultiplier;
    public float ParentBoundaryMultiplier => parentBoundaryMultiplier;
    public float InnerCellMultiplier => innerCellMultiplier;

    private Material _runtimeSharedMaterial;

    // ==========================================
    // 1개의 선을 상/하/좌/우 4개의 독립된 선으로 쪼개서 생성
    // ==========================================
    public virtual void SetupCellOutline(GameObject cellObj, CellData cellData)
    {
        // 선을 담당할 자식 오브젝트들 생성
        CreateLineChild(cellObj, "Line_Top", new Vector3[] { new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) }, 0);
        CreateLineChild(cellObj, "Line_Bottom", new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) }, 1);
        CreateLineChild(cellObj, "Line_Left", new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) }, 2);
        CreateLineChild(cellObj, "Line_Right", new Vector3[] { new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) }, 3);
    }
    
    private void CreateLineChild(GameObject parent, string name, Vector3[] positions, int index)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent.transform);
        child.transform.localPosition = Vector3.zero;
        child.transform.localScale = Vector3.one;

        LineRenderer line = child.AddComponent<LineRenderer>();
        line.positionCount = 2; // 선분 1개(점 2개)만 그림
        line.SetPositions(positions);

        ApplyLineRendererDefaults(line);
    }

    protected virtual Vector3[] GetOutlineLoopLocalPositions(CellData cellData)
    {
        return UnitSquareLoopClosed;
    }

    public static void ApplySolidLineColor(LineRenderer line, Color color)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a, 1f) }
        );
        line.colorGradient = gradient;
    }

    public Color OutlineBaseColor => lineColor;

    protected virtual void ApplyLineRendererDefaults(LineRenderer line)
    {
        line.useWorldSpace = useWorldSpace;
        line.startWidth = lineWidth;
        line.endWidth = lineWidth;
        line.sortingOrder = sortingOrder;
        
        line.material = ResolveOutlineMaterial(); 
        ApplySolidLineColor(line, lineColor);
    }

    protected Material ResolveOutlineMaterial()
    {
        // [핵심 수정] 인스펙터에 연결한 머티리얼이 있다면 무조건 그것을 먼저 사용하도록 수정
        if (outlineMaterial != null)
        {
            return outlineMaterial;
        }
    
        if (_runtimeSharedMaterial == null)
        {
            Shader defaultShader = Shader.Find("Sprites/Default");
            if (defaultShader != null)
            {
                _runtimeSharedMaterial = new Material(defaultShader);
            }
            else
            {
                Debug.LogError("Sprites/Default 셰이더를 찾을 수 없습니다!");
            }
        }
        return _runtimeSharedMaterial;
    }

    private static readonly Vector3[] UnitSquareLoopClosed =
    {
        new Vector3(-0.5f, -0.5f, 0f),
        new Vector3(-0.5f, 0.5f, 0f),
        new Vector3(0.5f, 0.5f, 0f),
        new Vector3(0.5f, -0.5f, 0f),
        new Vector3(-0.5f, -0.5f, 0f),
    };
        
    /// <summary>
    /// 새로운 스테이지에 진입했을 때, 맵의 전체 테마 색상을 덮어씌웁니다.
    /// 이 값을 바꾸면 CellVisual.LateUpdate()의 Lerp 기능에 의해 선들이 스스로 스르륵 색을 바꿉니다.
    /// </summary>
    public void SetThemeColors(Color newLineColor)
    {
        lineColor = newLineColor;
    }
}