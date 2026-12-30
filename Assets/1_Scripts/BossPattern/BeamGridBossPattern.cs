using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class BeamGridBossPattern : IBossPattern
{
    [Header("Grid Layout Settings")]
    [SerializeField] private GameObject beamPrefab;
    [Tooltip("격자 사이의 간격 배율 (0.333 = 3등분)")]
    [SerializeField] private float gridSpacingRatio = 0.333f;
    [Tooltip("빔의 기본 두께. 맵 원본(depth 0) 단위 기준 raw 값. 부모 transform이 현재 방 깊이에 맞춰 자동 축소함.")]
    [SerializeField] private float baseThickness = 1.2f;

    [Header("Beam Performance Settings")]
    [SerializeField] private float warnDuration = 1.5f;
    [SerializeField] private float attackDuration = 0.6f;
    [SerializeField] private float pulseAmplitude = 0.2f;
    [SerializeField] private float fadeOutDuration = 0.3f;

    public bool IsBlocking => true;

    public IEnumerator Execute(MonoBehaviour runner, BossContext ctx)
    {
        if (beamPrefab == null) yield break;

        Rect arena = ctx.CenterCell.ParentBounds;

        // 스케일된 부모: 다른 엔티티들과 동일하게 FractalScaler가 깊이에 맞춰 자동 스케일링.
        // baseThickness/pulseAmplitude는 이 부모 안의 raw 값으로 해석된다.
        GameObject root = new GameObject("BeamGridRoot");
        root.transform.position = (Vector3)arena.center;
        FractalScaler rootScaler = root.AddComponent<FractalScaler>();
        rootScaler.Initialize(ctx.Grid);
        ctx.Track(root);

        // FractalScaler가 적용한 실제 부모 lossyScale (1축 등방). 빔 길이를 arena.width에 맞추기 위해 역산용으로 사용.
        float rootScale = root.transform.localScale.x;
        if (rootScale <= 0f) yield break;

        // arena 한 변을 부모 로컬 단위로 환산. 이 값이 한 변의 격자 길이가 된다.
        float arenaLocal = arena.width / rootScale;
        float halfArena = arenaLocal / 2f;
        float spacing = arenaLocal * gridSpacingRatio;

        // 첫 빔만 SFX 재생, 이후 빔은 SuppressSfx()로 차지/발사/종료 SFX 모두 비활성화
        // (모든 빔이 같은 사운드를 동시 재생하면 N배로 누적되어 채널을 잠식한다).
        bool firstBeamSpawned = false;

        // --- 가로축 빔 생성 ---
        for (float y = -halfArena + (spacing / 2f); y < halfArena; y += spacing)
        {
            Vector3 localStart = new Vector3(-halfArena, y, 0);
            SpawnGridBeam(root.transform, localStart, Quaternion.Euler(0, 0, 0), arenaLocal, ctx, suppressSfx: firstBeamSpawned);
            firstBeamSpawned = true;
        }

        // --- 세로축 빔 생성 ---
        for (float x = -halfArena + (spacing / 2f); x < halfArena; x += spacing)
        {
            Vector3 localStart = new Vector3(x, -halfArena, 0);
            SpawnGridBeam(root.transform, localStart, Quaternion.Euler(0, 0, 90), arenaLocal, ctx, suppressSfx: true);
        }

        yield return new WaitForSeconds(warnDuration + attackDuration + fadeOutDuration + 0.2f);

        if (root != null) Object.Destroy(root);
    }

    private void SpawnGridBeam(Transform parent, Vector3 localPos, Quaternion localRot, float length, BossContext ctx, bool suppressSfx)
    {
        // worldPositionStays=false: 부모의 scale을 보정 없이 그대로 상속받게 한다.
        GameObject beamObj = Object.Instantiate(beamPrefab, parent, false);
        beamObj.transform.localPosition = localPos;
        beamObj.transform.localRotation = localRot;
        ctx.Track(beamObj);

        Beam beam = beamObj.GetComponent<Beam>();
        if (beam != null)
        {
            if (suppressSfx) beam.SuppressSfx();
            beam.ApplySettings(
                baseThickness, 1.0f, warnDuration, attackDuration,
                0.05f, pulseAmplitude, 20f, fadeOutDuration
            );
            beam.Initialize(length);
        }
    }
}
