using UnityEngine;

public class StageManager : MonoBehaviour
{
    public void BossClear()
    {
        Debug.Log("StageManager: Boss Clear!");
    }

    public void GameClear()
    {
        Debug.Log("StageManager: Game Clear!");
        
       
        if (GameManager.Instance != null)
        {
            GameManager.Instance.GameClear();
        }
        else
        {
            Debug.LogWarning("GameManager가 없어서 클리어 창을 띄울 수 없습니다!");
        }
    }
}