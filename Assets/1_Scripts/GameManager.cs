using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("UI Panels")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject gameClearPanel;
    [SerializeField] private GameObject healthUI;

    [Header("메뉴 입력 (Player/Menu)")]
    [Tooltip("일시정지 토글용 Input Action. Player_Actions의 Player/Menu 를 할당하세요. 비워두면 Escape 키 폴백.")]
    [SerializeField] private InputActionReference menuAction;

    [Tooltip("일시정지 중 플레이어 조작을 막기 위해 잠시 꺼둘 PlayerInput 컴포넌트 (선택).")]
    [SerializeField] private PlayerInput playerInput;

    [Header("UI 포커스 (게임패드 네비게이션)")]
    [Tooltip("일시정지 패널이 열렸을 때 자동으로 포커스될 버튼 (예: Resume).")]
    [SerializeField] private GameObject pauseFirstSelected;
    [Tooltip("게임오버 패널이 뜰 때 자동으로 포커스될 버튼.")]
    [SerializeField] private GameObject gameOverFirstSelected;
    [Tooltip("게임클리어 패널이 뜰 때 자동으로 포커스될 버튼.")]
    [SerializeField] private GameObject gameClearFirstSelected;

    [Header("Death Effect")]
    [Tooltip("플레이어 사망 후 게임오버 패널이 뜨기까지의 대기 시간 (초). 플레이어 파티클 재생 시간과 맞추세요.")]
    [SerializeField] private float gameOverPanelDelay = 1.0f;

    private bool isPaused = false;
    private bool isGameFinished = false;
    private bool isCinematicLocked = false;
    private PlayerFractalHealth playerHealth;

    /// <summary>보스 처치 연출 등 시네마틱 잠금 상태인지. 일시정지/조작 차단 판정에 사용된다.</summary>
    public bool IsCinematicLocked => isCinematicLocked;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    private void Start()
    {
        Time.timeScale = 1f;
        isPaused = false;
        isGameFinished = false;

        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);
        if (healthUI != null) healthUI.SetActive(true);

        // 플레이어 찾기 및 죽음 이벤트 구독 (타이틀씬 제외)
        if (SceneManager.GetActiveScene().name != "Title")
        {
            playerHealth = FindFirstObjectByType<PlayerFractalHealth>();
            if (playerHealth != null)
            {
                playerHealth.OnDepleted += GameOver;
            }
        }
    }

    private void OnEnable()
    {
        if (menuAction != null && menuAction.action != null)
        {
            menuAction.action.performed += HandleMenuPerformed;
            // Player 맵이 꺼져 있어도 메뉴 토글은 항상 동작해야 하므로 별도로 Enable.
            menuAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (menuAction != null && menuAction.action != null)
        {
            menuAction.action.performed -= HandleMenuPerformed;
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnDepleted -= GameOver;
    }

    private void Update()
    {
        if (isGameFinished) return;
        if (isCinematicLocked) return;
        if (SceneManager.GetActiveScene().name == "Title") return;

        // menuAction이 지정되지 않은 경우에만 키보드 Escape 를 폴백으로 사용.
        if (menuAction == null || menuAction.action == null)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TogglePause();
        }
    }

    private void HandleMenuPerformed(InputAction.CallbackContext ctx)
    {
        if (isGameFinished) return;
        if (isCinematicLocked) return;
        if (SceneManager.GetActiveScene().name == "Title") return;
        TogglePause();
    }

    // ==========================================
    // 💀 게임 오버 및 🏆 게임 클리어
    // ==========================================
    public void GameOver()
    {
        if (isGameFinished) return;
        isGameFinished = true;

        if (gameOverPanelDelay > 0f)
            StartCoroutine(ShowGameOverAfterDelay());
        else
            ShowResult(gameOverPanel, gameOverFirstSelected);
    }

    private IEnumerator ShowGameOverAfterDelay()
    {
        yield return new WaitForSeconds(gameOverPanelDelay);
        ShowResult(gameOverPanel, gameOverFirstSelected);
    }

    public void GameClear()
    {
        if (isGameFinished) return;
        isGameFinished = true;
        ShowResult(gameClearPanel, gameClearFirstSelected);
    }

    private void ShowResult(GameObject panel, GameObject firstSelected)
    {
        Time.timeScale = 0f;
        if (healthUI != null) healthUI.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (panel != null) panel.SetActive(true);

        // 결과 화면에서는 플레이어 조작이 UI 네비게이션(패드 South=Submit 등)과 섞이지 않도록 끔.
        if (playerInput != null) playerInput.enabled = false;

        // 명시 지정된 포커스가 없으면 패널 안 첫 번째 Selectable을 자동으로 선택.
        SelectUI(firstSelected != null ? firstSelected : FindFirstSelectable(panel));
    }

    // ==========================================
    // 버튼 및 씬 관리
    // ==========================================
    public void TogglePause()
    {
        if (pausePanel == null) return;
        // 보스 처치 연출 등 시네마틱 동안에는 일시정지 진입을 막아 timeScale이 꼬이지 않게 한다.
        if (isCinematicLocked && !isPaused) return;
        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        pausePanel.SetActive(isPaused);

        // 일시정지 중에는 SFX 채널을 모두 멈춰서 빔 루프 등 진행 중인 효과음이 잘리도록 함.
        if (SoundManager.soundManager != null)
        {
            if (isPaused) SoundManager.soundManager.PauseAllSFX();
            else SoundManager.soundManager.ResumeAllSFX();
        }

        // 일시정지 중에는 플레이어 조작 입력을 끊어 대시 차지 등이 섞여 들어오지 않게 함.
        if (playerInput != null) playerInput.enabled = !isPaused;

        if (isPaused) SelectUI(pauseFirstSelected != null ? pauseFirstSelected : FindFirstSelectable(pausePanel));
        else ClearUISelection();
    }

    /// <summary>
    /// 보스 처치 연출 등의 시네마틱 동안 플레이어 입력과 일시정지 토글을 막는다.
    /// timeScale은 호출 측이 직접 관리한다(이 메서드는 손대지 않음).
    /// 시네마틱 시작 시 active=true, 끝날 때 false 로 호출.
    /// </summary>
    public void SetCinematicLock(bool active)
    {
        if (isCinematicLocked == active) return;
        isCinematicLocked = active;

        // 시네마틱 동안 이동/대시 입력을 끊어 화면 연출이 깨지지 않게 한다.
        if (playerInput != null && !isPaused) playerInput.enabled = !active;
    }

    public void ResumeGame() => TogglePause();
    public void RestartGame() { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }
    public void LoadTitleScene() { Time.timeScale = 1f; SceneManager.LoadScene("Title"); }
    public void LoadGameScene() { Time.timeScale = 1f; SceneManager.LoadScene("Main"); }
    public void QuitGame() => Application.Quit();

    // ==========================================
    // EventSystem 기반 게임패드 UI 네비게이션 보조
    // ==========================================
    private static void SelectUI(GameObject target)
    {
        if (target == null) return;
        EventSystem es = EventSystem.current;
        if (es == null) return;
        // 기존 포커스를 리셋한 뒤 지정해야 Highlight가 바로 갱신됨.
        es.SetSelectedGameObject(null);
        es.SetSelectedGameObject(target);
    }

    private static void ClearUISelection()
    {
        EventSystem es = EventSystem.current;
        if (es != null) es.SetSelectedGameObject(null);
    }

    /// <summary>패널 루트 아래에서 상호작용 가능한 첫 Selectable(버튼 등)을 찾는다.</summary>
    private static GameObject FindFirstSelectable(GameObject root)
    {
        if (root == null) return null;
        Selectable[] selectables = root.GetComponentsInChildren<Selectable>(includeInactive: false);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable s = selectables[i];
            if (s != null && s.IsInteractable() && s.gameObject.activeInHierarchy)
                return s.gameObject;
        }
        return null;
    }
}
