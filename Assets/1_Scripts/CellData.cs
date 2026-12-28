using UnityEngine;

[System.Serializable]
public class CellData
{
    public Rect Bounds { get; private set; } 
    public Rect ParentBounds { get; private set; } 
    public int Depth { get; private set; }
    public string CellID { get; private set; }

    public bool IsShattered { get; set; } = false;
    public float RecoveryTimer { get; set; } = 0f;
    
    // 각 면의 상태를 개별적으로 관리하는 클래스
    [System.Serializable]
    public class WallState
    {
        public bool IsShattered = false;
        public float RecoveryTimer = 0f;
    }
    
    public WallState[] Walls = new WallState[4];

    public CellData(Rect bounds, Rect parentBounds, int depth, string id)
    {
        Bounds = bounds;
        ParentBounds = parentBounds;
        Depth = depth;
        CellID = id;
        
        for (int i = 0; i < 4; i++) Walls[i] = new WallState();
    }
} // <--- CellData 클래스가 끝나는 이 중괄호 '바깥'에 있어야 합니다!

// 여기에 있어야 모든 스크립트에서 WallDirection이라는 이름만으로 편하게 부를 수 있습니다.
public enum WallDirection { Top, Bottom, Left, Right, None }