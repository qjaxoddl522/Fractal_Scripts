using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스 전용 Beam 패턴.
/// 발사 전 플레이어의 그리드를 쪼개는(Subdivide) 기믹을 추가할 수 있습니다.
/// </summary>
[System.Serializable]
public class BossBeamPattern : IBossPattern
{
    public enum AimMode { FixedAngle, AimAtPlayer }

    [Header("Beam Settings")]
    [Tooltip("Beam 컴포넌트가 루트에 붙은 프리팹")]
    [SerializeField] private GameObject beamPrefab;
    [Tooltip("빔 길이 (Beam.Initialize로 전달)")]
    [SerializeField] private float beamLength = 30f;

    [Header("Aim Settings")]
    [SerializeField] private AimMode aimMode = AimMode.AimAtPlayer;
    [Tooltip("FixedAngle일 때 빔 발사 각도(도). 0 = +X, 90 = +Y")]
    [SerializeField] private float fixedAngle = 0f;

    [Header("Burst Settings")]
    [Tooltip("한 번의 패턴 실행에서 순차적으로 발사되는 빔 세트 수")]
    [SerializeField] private int burstCount = 1;
    [Tooltip("각 세트 사이 대기 시간(초)")]
    [SerializeField] private float fireRate = 1.5f;

    [Header("Spread Settings")]
    [Tooltip("한 세트에서 동시에 발사되는 빔의 개수")]
    [SerializeField] private int beamsPerBurst = 1;
    [Tooltip("여러 개의 빔을 쏠 때, 빔 사이의 간격(도)")]
    [SerializeField] private float spreadAngle = 0f;

    // 🌟 보스 전용 기믹 세팅 추가
    [Header("Boss Gimmick Settings")]
    [Tooltip("빔을 쏘기 전에 플레이어가 위치한 그리드를 쪼갤 것인가?")]
    [SerializeField] private bool subdividePlayerGrid = true;

    [Header("Prefab Override Tuning")]
    [Tooltip("체크하면 아래 값들로 프리팹 내부의 Beam 컴포넌트 세팅을 덮어씁니다.")]
    [SerializeField] private bool overridePrefabTuning = false;
    [SerializeField] private float thickness = 1f;
    [SerializeField] private float edgeCircleScaleMultiplier = 1f;
    [SerializeField] private float warnDuration = 1f;
    [SerializeField] private float attackDuration = 0.5f;
    [SerializeField] private float launchDuration = 0.1f;
    [SerializeField] private float pulseAmplitude = 0f;
    [SerializeField] private float pulseFrequency = 0f;
    [SerializeField] private float fadeOutDuration = 0.2f;

    // IBossPattern 필수 구현 요소
    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour runner, BossContext context) // 🌟 BossContext 사용
    {
        if (beamPrefab == null) yield break;

        // 🌟 보스 기믹: 플레이어 위치의 그리드 확보
        CellData targetCell = null;
        List<CellData> subCells = null;

        try
        {
            // 🌟 보스 기믹 발동: 발사 전 플레이어 발 밑을 쪼갬
            if (subdividePlayerGrid && context.Player != null)
            {
                targetCell = context.Grid.GetPlayerCurrentCell(context.Player);
                if (targetCell != null)
                {
                    subCells = context.SubdivideTracked(targetCell);
                    // 쪼개지는 연출을 볼 수 있도록 잠시 대기
                    yield return new WaitForSeconds(0.5f); 
                }
            }

            for (int i = 0; i < burstCount; i++)
            {
                float baseAngle = fixedAngle;
                
                // 🌟 AimAtPlayer 모드일 때 플레이어 조준
                if (aimMode == AimMode.AimAtPlayer && context.Player != null)
                {
                    Vector2 dirToPlayer = context.Player.position - runner.transform.position;
                    baseAngle = Mathf.Atan2(dirToPlayer.y, dirToPlayer.x) * Mathf.Rad2Deg;
                }

                float startAngle = baseAngle - (spreadAngle * (beamsPerBurst - 1)) / 2f;

                for (int j = 0; j < beamsPerBurst; j++)
                {
                    float currentAngle = startAngle + (j * spreadAngle);
                    Quaternion rot = Quaternion.Euler(0, 0, currentAngle);

                    // 빔을 보스의 자식으로 생성
                    GameObject beamObj = Object.Instantiate(beamPrefab, runner.transform);
                    beamObj.transform.localPosition = Vector3.zero;
                    beamObj.transform.rotation = rot;

                    // 🌟 보스 사망 시 깔끔하게 일괄 삭제되도록 트래킹 등록
                    context.Track(beamObj);

                    Beam beam = beamObj.GetComponent<Beam>();
                    beamObj.AddComponent<FractalScaler>(); // 🌟 이중 축소 방지: FractalScaler가 마음대로 오브젝트를 줄이지 못하게 강제 정지
                    if (beam != null)
                    {
                        if (overridePrefabTuning)
                        {
                            beam.ApplySettings(
                                thickness, edgeCircleScaleMultiplier, warnDuration, 
                                attackDuration, launchDuration, pulseAmplitude, 
                                pulseFrequency, fadeOutDuration);
                        }
                        beam.Initialize(beamLength);
                    }
                }

                yield return new WaitForSeconds(fireRate);
            }
            
            // 빔 타격이 끝날 때까지 여유 대기 (warnDuration + attackDuration 정도)
            yield return new WaitForSeconds(warnDuration + attackDuration + fadeOutDuration);
        }
        finally
        {
            // 🌟 보스 기믹 복구: 쪼갰던 그리드를 원래대로 되돌림 (try-finally 구조 준수)
            // 이 패턴은 이미 warnDuration + attackDuration + fadeOutDuration만큼 대기 후 종료하므로
            // CrackMaintainTime 추가 지연 없이 즉시 복구해야 다음 패턴과 겹치지 않는다.
            if (subdividePlayerGrid && targetCell != null && subCells != null)
            {
                context.RevertTracked(targetCell, subCells, immediate: true);
            }
        }
    }
}