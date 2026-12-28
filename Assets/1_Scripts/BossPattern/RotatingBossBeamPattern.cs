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

    [Tooltip("제자리 대기 후 회전할 총 각도 (양수: 반시계, 음수: 시계, 360=한바퀴)")]
    [SerializeField] private float totalRotationAngle = 90f;

    [Tooltip("회전이 완료되는 데 걸리는 시간 (초)")]
    [SerializeField] private float rotateDuration = 1.0f;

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
            if (subdividePlayerGrid && context.Player != null)
            {
                targetCell = context.Grid.GetPlayerCurrentCell(context.Player);
                if (targetCell != null)
                {
                    subCells = context.SubdivideTracked(targetCell);
                    yield return new WaitForSeconds(0.5f); 
                }
            }

            for (int i = 0; i < burstCount; i++)
            {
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

                // 🌟 4. 회전 단계 (수정됨: 각도를 직접 더해서 무조건 돌게 만듦)
                if (rotateDuration > 0)
                {
                    float rotElapsed = 0f;
                    
                    // Z축 각도를 빼와서, 정직하게 totalRotationAngle 만큼 더해줍니다.
                    float startZ = runner.transform.eulerAngles.z;
                    float targetZ = startZ + totalRotationAngle;

                    while (rotElapsed < rotateDuration)
                    {
                        rotElapsed += Time.deltaTime;
                        float currentZ = Mathf.Lerp(startZ, targetZ, rotElapsed / rotateDuration);
                        runner.transform.rotation = Quaternion.Euler(0, 0, currentZ);
                        yield return null;
                    }
                    runner.transform.rotation = Quaternion.Euler(0, 0, targetZ);
                }

                // 빔의 남은 수명이 있다면 대기
                float totalBeamLife = warnDuration + attackDuration + fadeOutDuration;
                float usedTime = stillDuration + rotateDuration;
                if (totalBeamLife > usedTime) yield return new WaitForSeconds(totalBeamLife - usedTime);

                // Burst 간 딜레이
                if (fireRate > totalBeamLife) yield return new WaitForSeconds(fireRate - totalBeamLife);
            }

            // 🌟 5. 부드러운 복구 단계 (Reset) - 제자리로 돌아올 때는 최단거리(Slerp)가 맞으므로 유지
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