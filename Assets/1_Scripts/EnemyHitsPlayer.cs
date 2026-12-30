using UnityEngine;

public class EnemyHitsPlayer : MonoBehaviour
{
    private FractalScaler fractalScaler;
    void Start()
    {
        fractalScaler = GetComponent<FractalScaler>();
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (fractalScaler.IsScaleTransitioning) return;

            int bulletDepth = fractalScaler.CurrentCell != null ? fractalScaler.CurrentCell.Depth : -1;

            FractalScaler playerFractal = collision.GetComponent<FractalScaler>();
            if (playerFractal != null && playerFractal.CurrentCell != null)
            {
                int playerDepth = playerFractal.CurrentCell.Depth;

                if (bulletDepth == playerDepth)
                {
                    PlayerFractalHealth playerHealth = collision.GetComponent<PlayerFractalHealth>();
                    if (playerHealth != null)
                    {
                        playerHealth.TakeDamage(1);
                    }
                }
            }
        }
    }
}
