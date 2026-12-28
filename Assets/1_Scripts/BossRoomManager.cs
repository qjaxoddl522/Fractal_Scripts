using UnityEngine;

public class BossRoomManager : MonoBehaviour
{
    public GameObject bossPrefab;
    public GameObject spawnerPrefab;

    private CellData bossRoomData;
    private PlayerController playerController;
    private GridManager gridManager;

    private bool isActivated = false;
    private GameObject activeSpawnerObj;

    public void Initialize(CellData cellData, PlayerController player, GridManager manager)
    {
        bossRoomData = cellData;
        playerController = player;
        gridManager = manager;

        if (spawnerPrefab != null)
        {
            activeSpawnerObj = Instantiate(spawnerPrefab, bossRoomData.Bounds.center, Quaternion.identity);
            EnemySpawner spawner = activeSpawnerObj.GetComponent<EnemySpawner>();
            if (spawner != null) spawner.Initialize(gridManager, playerController.transform);
        }
    }

    private void Update()
    {
        if (isActivated || playerController == null || bossRoomData == null) return;

        if (bossRoomData.ParentBounds.Contains(playerController.transform.position))
        {
            ActivateBossRoom();
        }
    }

    private void ActivateBossRoom()
    {
        isActivated = true;

        if (activeSpawnerObj != null)
        {
            activeSpawnerObj.SetActive(false);
        }

        if (bossPrefab != null)
        {
            GameObject bossObj = Instantiate(bossPrefab, bossRoomData.Bounds.center, Quaternion.identity);
            BossController boss = bossObj.GetComponent<BossController>();
            if (boss != null)
            {
                // [수정] 보스 초기화 시 playerController.transform 정보를 추가로 넘겨줍니다.
                boss.Initialize(gridManager, bossRoomData, playerController.transform);
            }
        }
    }
}