using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine.Audio;

public class SoundManager : MonoBehaviour
{
    public static SoundManager soundManager { get; private set; }
    public AudioMixer mixer;

    public enum BGM
    {
        // 필요한 BGM을 여기에 추가
        // Title,
        InGame,
    }

    public enum SFX
    {
        // 새 항목은 끝에 새 번호로 추가할 것. 기존 번호는 재사용 금지(직렬화된 값과 어긋남).
        Dash = 0,
        GridBreak = 1,
        TitleSelect = 8,
        PickSkill = 9,
        Bullet = 10,

        EnemyKill = 2,
        EnemyBeam = 3,
        EnemyHit = 4,
        PlayerHit = 5,
        PlayerHeal = 6,

        BossBeamIndicator = 20,
        BossBeamShoot = 21,
        BossBeamEnd = 22,

        BossCharge = 11,
        BossShockwaveCharge = 12,
        BossShockwave = 13,
        BossBending = 14,
    }

    [Serializable]
    public struct BGMEntry
    {
        public BGM key;
        public AudioClip clip;
    }

    [Serializable]
    public class SFXEntry
    {
        public SFX key;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    struct SFXClipInfo
    {
        public AudioClip clip;
        public float volume;
    }

    [Header("#BGM")]
    [SerializeField] private BGMEntry[] bgmEntries;
    public int bgmChannel = 2;
    AudioSource[] bgmPlayer;
    int currentBGMIndex = -1;
    Coroutine bgmCoroutine;
    Dictionary<BGM, List<AudioClip>> bgmDict;

    [Header("#SFX")]
    [SerializeField] private SFXEntry[] sfxEntries;
    public int channels;
    AudioSource[] sfxPlayer;
    int sfxChannelIndex;
    Dictionary<SFX, List<SFXClipInfo>> sfxDict;

    [Header("#SFX 중복 감쇠")]
    [Tooltip("이 시간(초) 안에 같은 SFX가 다시 울리면 볼륨을 감쇠. 0이면 비활성.")]
    [SerializeField] private float sfxDuplicateWindow = 0.08f;
    [Tooltip("중복 시 볼륨에 곱하는 비율. 0.5면 매번 절반.")]
    [Range(0.05f, 1f)] [SerializeField] private float sfxDuplicateScale = 0.5f;
    [Tooltip("감쇠가 누적되어 떨어질 수 있는 최저 비율.")]
    [Range(0.01f, 1f)] [SerializeField] private float sfxDuplicateMinScale = 0.1f;
    Dictionary<SFX, float> sfxLastPlayTime;
    Dictionary<SFX, float> sfxCurrentScale;

    [Header("오디오 믹서 연결")]
    [SerializeField] private AudioMixerGroup bgmGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;

    void Awake()
    {
        if (soundManager == null)
        {
            soundManager = this;
            DontDestroyOnLoad(gameObject);
            Init();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        MixerSetMasterVolume(1f);
        MixerSetBGMVolume(1f);
        MixerSetSFXVolume(1f);

        PlayBGM(BGM.InGame);
    }

    void Init()
    {
        // BGM 딕셔너리 구축 (같은 키에 여러 클립 → 랜덤 재생)
        bgmDict = new Dictionary<BGM, List<AudioClip>>();
        foreach (var entry in bgmEntries)
        {
            if (entry.clip == null) continue;
            if (!bgmDict.ContainsKey(entry.key))
                bgmDict[entry.key] = new List<AudioClip>();
            bgmDict[entry.key].Add(entry.clip);
        }

        // SFX 딕셔너리 구축 (같은 키에 여러 클립 → 랜덤 재생)
        sfxDict = new Dictionary<SFX, List<SFXClipInfo>>();
        foreach (var entry in sfxEntries)
        {
            if (entry == null || entry.clip == null) continue;
            if (!sfxDict.ContainsKey(entry.key))
                sfxDict[entry.key] = new List<SFXClipInfo>();
            sfxDict[entry.key].Add(new SFXClipInfo
            {
                clip = entry.clip,
                volume = entry.volume,
            });
        }

        sfxLastPlayTime = new Dictionary<SFX, float>();
        sfxCurrentScale = new Dictionary<SFX, float>();

        // BGM AudioSource 초기화
        GameObject bgmObject = new GameObject("BGM");
        bgmObject.transform.parent = transform;
        bgmPlayer = new AudioSource[bgmChannel];

        for (int i = 0; i < bgmPlayer.Length; i++)
        {
            bgmPlayer[i] = bgmObject.AddComponent<AudioSource>();
            bgmPlayer[i].outputAudioMixerGroup = bgmGroup;
            bgmPlayer[i].playOnAwake = false;
            bgmPlayer[i].loop = true;
            bgmPlayer[i].priority = 0;
        }

        // SFX AudioSource 초기화
        GameObject sfxObject = new GameObject("SFX");
        sfxObject.transform.parent = transform;
        sfxPlayer = new AudioSource[channels];

        for (int i = 0; i < sfxPlayer.Length; i++)
        {
            sfxPlayer[i] = sfxObject.AddComponent<AudioSource>();
            sfxPlayer[i].outputAudioMixerGroup = sfxGroup;
            sfxPlayer[i].playOnAwake = false;
            sfxPlayer[i].priority = 128;
        }
    }

    public void PlayBGM(BGM bgm, float fadeTime = 1.5f)
    {
        if (!bgmDict.TryGetValue(bgm, out List<AudioClip> clips))
        {
            Debug.LogWarning($"[SoundManager] BGM '{bgm}' 에 해당하는 클립이 없습니다.");
            return;
        }

        AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Count)];

        if (currentBGMIndex >= 0 && bgmPlayer[currentBGMIndex].clip == clip)
            return;

        int nextIndex = (currentBGMIndex + 1) % bgmPlayer.Length;

        AudioSource next = bgmPlayer[nextIndex];
        AudioSource current = currentBGMIndex >= 0 ? bgmPlayer[currentBGMIndex] : null;

        next.clip = clip;

        if (current == null)
        {
            next.volume = 1f;
            next.Play();
            currentBGMIndex = nextIndex;
            return;
        }

        next.volume = 0f;
        next.Play();

        if (bgmCoroutine != null)
            StopCoroutine(bgmCoroutine);

        bgmCoroutine = StartCoroutine(CrossFade(current, next, fadeTime));
        currentBGMIndex = nextIndex;
    }

    public void PlaySFX(SFX sfx, float volume = 1f)
    {
        if (!sfxDict.TryGetValue(sfx, out List<SFXClipInfo> clips))
        {
            Debug.LogWarning($"[SoundManager] SFX '{sfx}' 에 해당하는 클립이 없습니다.");
            return;
        }

        SFXClipInfo info = clips[UnityEngine.Random.Range(0, clips.Count)];
        float duplicateScale = ComputeDuplicateScale(sfx);

        for (int i = 0; i < sfxPlayer.Length; i++)
        {
            int loopIndex = (i + sfxChannelIndex) % sfxPlayer.Length;

            if (sfxPlayer[loopIndex].isPlaying) continue;

            sfxChannelIndex = loopIndex;
            sfxPlayer[loopIndex].clip = info.clip;
            sfxPlayer[loopIndex].volume = Mathf.Clamp01(volume * info.volume * duplicateScale);
            sfxPlayer[loopIndex].loop = false;
            sfxPlayer[loopIndex].Play();
            return;
        }
    }

    // 같은 SFX가 sfxDuplicateWindow 안에 다시 울리면 볼륨을 sfxDuplicateScale 비율로 누적 감쇠.
    // 윈도우보다 오래 쉬었으면 1.0으로 회복. timeScale 영향 받지 않도록 unscaledTime 사용.
    float ComputeDuplicateScale(SFX sfx)
    {
        if (sfxDuplicateWindow <= 0f) return 1f;

        float now = Time.unscaledTime;
        float scale = 1f;

        if (sfxLastPlayTime.TryGetValue(sfx, out float lastTime) && now - lastTime < sfxDuplicateWindow)
        {
            sfxCurrentScale.TryGetValue(sfx, out float prev);
            if (prev <= 0f) prev = 1f;
            scale = Mathf.Max(prev * sfxDuplicateScale, sfxDuplicateMinScale);
        }

        sfxLastPlayTime[sfx] = now;
        sfxCurrentScale[sfx] = scale;
        return scale;
    }

    /// <summary>
    /// 호출자가 직접 볼륨/정지를 제어할 수 있도록 AudioSource 핸들을 반환하는 SFX 재생.
    /// 빔 차지 사운드처럼 인디케이터 동안 0→100%로 페이드인하는 용도에 사용.
    /// 채널 풀이 모두 사용 중이면 null을 반환한다.
    /// </summary>
    public AudioSource PlaySFXManaged(SFX sfx, float volume = 0f, bool loop = false)
    {
        if (!sfxDict.TryGetValue(sfx, out List<SFXClipInfo> clips))
        {
            Debug.LogWarning($"[SoundManager] SFX '{sfx}' 에 해당하는 클립이 없습니다.");
            return null;
        }

        SFXClipInfo info = clips[UnityEngine.Random.Range(0, clips.Count)];

        for (int i = 0; i < sfxPlayer.Length; i++)
        {
            int loopIndex = (i + sfxChannelIndex) % sfxPlayer.Length;

            if (sfxPlayer[loopIndex].isPlaying) continue;

            sfxChannelIndex = loopIndex;
            AudioSource src = sfxPlayer[loopIndex];
            src.clip = info.clip;
            src.volume = Mathf.Clamp01(volume * info.volume);
            src.loop = loop;
            src.Play();
            return src;
        }

        return null;
    }

    IEnumerator CrossFade(AudioSource from, AudioSource to, float duration)
    {
        if (duration <= 0f)
        {
            if (from != null)
            {
                from.Stop();
                from.volume = 0f;
            }

            if (to != null)
                to.volume = 1f;

            yield break;
        }

        float time = 0;

        while (time < duration)
        {
            time += Time.deltaTime;
            float t = time / duration;

            if (to != null)
                to.volume = Mathf.Lerp(0f, 1f, t);

            if (from != null)
                from.volume = Mathf.Lerp(1f, 0f, t);

            yield return null;
        }

        if (from != null)
        {
            from.Stop();
            from.volume = 0f;
        }

        if (to != null)
            to.volume = 1f;
    }

    /// <summary>
    /// 모든 SFX 채널을 일시정지한다. 일시정지 메뉴 진입 시 호출.
    /// AudioSource.Pause는 Time.timeScale의 영향을 받지 않으므로 timeScale=0과 함께 안전하게 사용 가능.
    /// </summary>
    public void PauseAllSFX()
    {
        if (sfxPlayer == null) return;
        for (int i = 0; i < sfxPlayer.Length; i++)
        {
            if (sfxPlayer[i] != null) sfxPlayer[i].Pause();
        }
    }

    /// <summary>
    /// PauseAllSFX로 멈춰둔 SFX 채널을 재개한다. 일시정지 해제 시 호출.
    /// </summary>
    public void ResumeAllSFX()
    {
        if (sfxPlayer == null) return;
        for (int i = 0; i < sfxPlayer.Length; i++)
        {
            if (sfxPlayer[i] != null) sfxPlayer[i].UnPause();
        }
    }

    public void MixerSetMasterVolume(float value)
    {
        //mixer.SetFloat("Master", ConvertToDb(value));
    }

    public void MixerSetSFXVolume(float value)
    {
        //mixer.SetFloat("SFX", ConvertToDb(value));
    }

    public void MixerSetBGMVolume(float value)
    {
        //mixer.SetFloat("BGM", ConvertToDb(value));
    }

    float ConvertToDb(float value)
    {
        return Mathf.Log10(Mathf.Clamp(value, 0.0001f, 1f)) * 20;
    }
}
