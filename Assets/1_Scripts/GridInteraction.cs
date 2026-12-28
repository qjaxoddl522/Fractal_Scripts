using UnityEngine;
using UnityEngine.InputSystem;

public class GridInteraction : MonoBehaviour
{
    [SerializeField] private GridManager gridManager;

    [Header("Spawner Settings")]
    [SerializeField] private GameObject spawnerPrefab;
    [SerializeField] private Transform playerTransform;

    private void Update()
    {
        Vector2 mousePos = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        RaycastHit2D hit = Physics2D.Raycast(mousePos, Vector2.zero);

        if (hit.collider != null)
        {
            CellVisual hoveredCell = hit.collider.GetComponent<CellVisual>();
            if (hoveredCell != null)
            {
                // 스포너 생성 로직 (휠 클릭) ... (기존과 동일)
            }
        }
    }
}
