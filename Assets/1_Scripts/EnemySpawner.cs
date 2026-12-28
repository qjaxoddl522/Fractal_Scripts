using UnityEngine;

[RequireComponent(typeof(FractalScaler))]
public class EnemySpawner : MonoBehaviour
{
    [Header("Spawner Settings")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("적을 한 번 스폰한 뒤 다시 스폰하기까지의 간격(초)")]
    [SerializeField] private float spawnInterval = 3f;

    private GridManager gridManager;
    private Transform playerTransform;
    private float timer;

    // 그리드·플레이어 참조를 넘기고, 이 오브젝트의 FractalScaler를 초기화
    public void Initialize(GridManager manager, Transform player)
    {
        gridManager = manager;
        playerTransform = player;

        // 스포너 위치/스케일 기준으로 프랙탈 배율이 맞도록 GridManager에 연동
        FractalScaler fractalScaler = GetComponent<FractalScaler>();
        fractalScaler.Initialize(manager);
    }

    private void Update()
    {
        timer += Time.deltaTime;
        
        // 간격마다 프리팹으로 적을 한 마리씩 스폰
        if (timer >= spawnInterval)
        {
            SpawnEnemy();
            timer = 0f;
        }
    }

    private void SpawnEnemy()
    {
        // 이 스포너의 위치/회전으로 인스턴스 생성
        GameObject enemyObj = Instantiate(enemyPrefab, transform.position, Quaternion.identity);
        
        // 생성된 적에게 그리드·플레이어·난이도(프랙탈) 정보 전달
        EnemyController enemy = enemyObj.GetComponent<EnemyController>();
        enemy.Initialize(gridManager, playerTransform);
    }
}