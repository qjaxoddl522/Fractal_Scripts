using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic; // List 사용을 위해 추가

/// <summary>
/// 패턴 테스트를 위해 마우스 위치에 즉시 보스를 소환하는 임시 스포너입니다.
/// </summary>
public class DebugBossSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Transform playerTransform;
    [Tooltip("소환할 보스 프리팹을 연결하세요.")]
    [SerializeField] private GameObject bossPrefab;

    [Header("Settings")]
    [Tooltip("보스를 소환할 단축키")]
    [SerializeField] private Key spawnKey = Key.B;

    private void Update()
    {
        if (Keyboard.current[spawnKey].wasPressedThisFrame)
        {
            SpawnBossAtMouse();
        }
    }

    private void SpawnBossAtMouse()
    {
        if (gridManager == null || bossPrefab == null || playerTransform == null)
        {
            Debug.LogWarning("[DebugBossSpawner] GridManager, Player, BossPrefab 중 연결되지 않은 것이 있습니다!");
            return;
        }

        // 현재 마우스 월드 좌표 가져오기
        Vector2 mousePos = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        CellData targetCell = gridManager.GetCellAtPosition(mousePos);

        if (targetCell != null)
        {
            // ==========================================
            // [핵심 해결] Root Only (Depth 0) 상태라면 3x3으로 분할하여 보스방 환경 조성
            // ==========================================
            if (targetCell.Depth == 0)
            {
                List<CellData> subCells = gridManager.SubdivideTargetCellData(targetCell);

                // 3x3으로 쪼개진 9칸 중 정중앙(인덱스 4)을 보스의 CenterCell로 둔갑시킵니다.
                if (subCells != null && subCells.Count == 9)
                {
                    targetCell = subCells[4];
                }
            }

            GameObject bossObj = Instantiate(bossPrefab, targetCell.Bounds.center, Quaternion.identity);
            BossController boss = bossObj.GetComponent<BossController>();

            if (boss != null)
            {
                boss.Initialize(gridManager, targetCell, playerTransform, null);
                Debug.Log($"<color=yellow>[임시 스포너]</color> {targetCell.CellID} 구역에 보스를 소환했습니다!");
            }
        }
        else
        {
            Debug.LogWarning("[임시 스포너] 마우스 위치에 유효한 그리드(방)가 없습니다.");
        }
    }
}