using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RotatingBossBeamPattern : IBossPattern
{
    public enum AimMode { FixedAngle, AimAtPlayer }

    [Header("Beam Settings")]
    [SerializeField] private GameObject beamPrefab;
    [SerializeField] private float beamLength = 30f;

    [Header("Aim & Rotation Settings")]
    [SerializeField] private AimMode aimMode = AimMode.AimAtPlayer;
    [SerializeField] private float fixedAngle = 0f;

    [Tooltip("빔이 발사된 후 제자리에서 유지되는 시간 (초)")]
    [SerializeField] private float stillDuration = 1.0f;

    // 🌟 가속 회전을 위한 설정으로 변경됨!
    [Tooltip("최종적으로 도달할 최대 회전 속도 (도/초)")]
    [SerializeField] private float maxRotationSpeed = 180f;

    [Tooltip("회전 가속도 (수치가 클수록 목표 속도에 빨리 도달함)")]
    [SerializeField] private float acceleration = 90f;

    [Header("Burst Settings")]
    [SerializeField] private int burstCount = 1;
    [SerializeField] private float fireRate = 2.0f;

    [Header("Spread Settings")]
    [SerializeField] private int beamsPerBurst = 1;
    [SerializeField] private float spreadAngle = 0f;

    [Header("Boss Gimmick Settings")]
    [SerializeField] private bool subdividePlayerGrid = true;

    [Header("Prefab Override Tuning")]
    [SerializeField] private bool overridePrefabTuning = false;
    [SerializeField] private float thickness = 1f;
    [SerializeField] private float edgeCircleScaleMultiplier = 1f;
    [SerializeField] private float warnDuration = 1f;
    [SerializeField] private float attackDuration = 0.5f;
    [SerializeField] private float launchDuration = 0.1f;
    [SerializeField] private float pulseAmplitude = 0.1f;
    [SerializeField] private float pulseFrequency = 10f;
    [SerializeField] private float fadeOutDuration = 0.2f;

    [Header("Reset Settings")]
    [Tooltip("패턴 종료 후 원래 각도로 복구하는 시간 (0이면 즉시)")]
    [SerializeField] private float resetDuration = 0.4f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour runner, BossContext context)
    {
        if (beamPrefab == null) yield break;

        // 1. 패턴 시작 전 보스의 원래 각도 저장
        Quaternion originalRotation = runner.transform.rotation;
        
        CellData targetCell = null;
        List<CellData> subCells = null;

        try
        {
            // 보스 기믹: 플레이어 발밑 쪼개기
            if (subdividePlayerGrid && context.Player != null)
            {
                targetCell = context.GetSubdivideTargetExcludingPlayerAndBoss();
                if (targetCell != null)
                {
                    subCells = context.SubdivideTracked(targetCell);
                    yield return new WaitForSeconds(0.5f); 
                }
            }

            for (int i = 0; i < burstCount; i++)
            {
                // 2. 초기 조준 및 빔 생성
                float baseAngle = fixedAngle;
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

                    GameObject beamObj = Object.Instantiate(beamPrefab, runner.transform);
                    beamObj.transform.localPosition = Vector3.zero;
                    beamObj.transform.rotation = rot;
                    context.Track(beamObj);

                    Beam beam = beamObj.GetComponent<Beam>();
                    if (beam != null)
                    {
                        if (overridePrefabTuning)
                            beam.ApplySettings(thickness, edgeCircleScaleMultiplier, warnDuration,
                                attackDuration, launchDuration, pulseAmplitude, pulseFrequency, fadeOutDuration);
                        beam.Initialize(beamLength);
                    }
                }

                // 🌟 3. 제자리 발사 단계
                yield return new WaitForSeconds(stillDuration);

                // 🌟 4. 점진적 가속 회전 단계 🌟
                float totalBeamLife = warnDuration + attackDuration + fadeOutDuration;
                float elapsed = 0f;
                float currentSpeed = 0f; // 초기 속도는 0부터 시작

                while (elapsed < totalBeamLife)
                {
                    // 속도를 서서히 가속시킵니다 (최대 maxRotationSpeed 까지)
                    currentSpeed = Mathf.MoveTowards(currentSpeed, maxRotationSpeed, acceleration * Time.deltaTime);

                    // 계산된 현재 속도로 보스를 회전시킵니다.
                    runner.transform.Rotate(0, 0, currentSpeed * Time.deltaTime);
                    
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // Burst 간 딜레이
                float usedTime = stillDuration + totalBeamLife;
                if (fireRate > usedTime) yield return new WaitForSeconds(fireRate - usedTime);
            }

            // 🌟 5. 부드러운 복구 단계 (Reset)
            if (resetDuration > 0f)
            {
                float resetElapsed = 0f;
                Quaternion finishedRot = runner.transform.rotation;
                while (resetElapsed < resetDuration)
                {
                    resetElapsed += Time.deltaTime;
                    runner.transform.rotation = Quaternion.Slerp(finishedRot, originalRotation, resetElapsed / resetDuration);
                    yield return null;
                }
            }
            runner.transform.rotation = originalRotation;
        }
        finally
        {
            if (subdividePlayerGrid && targetCell != null && subCells != null)
                context.RevertTracked(targetCell, subCells, immediate: true);
        }
    }
}