using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>音频播放优先级枚举，数值越大优先级越低（对应 Unity AudioSource.priority）</summary>
public enum AudioPriority
{
    High = 0,
    Medium = 128,
    Low = 256
}

/// <summary>
/// 音频配置 ScriptableObject 式数据类，封装单个音效/音乐的所有播放参数。
/// 支持多 Clip 随机选择、3D 空间衰减、循环等设置。
/// </summary>
[System.Serializable]
public class AudioSettings
{
    /// <summary>音频片段数组，播放时随机选取其一（实现音效变化）</summary>
    public AudioClip[] Clips;
    /// <summary>音量（0~1）</summary>
    public float Volume = 1.0f;
    /// <summary>音高偏移（1 为原始音高）</summary>
    public float Pitch = 1.0f;
    /// <summary>是否循环播放</summary>
    public bool Loop = false;
    /// <summary>空间混合度：0=2D全空间，1=3D全立体</summary>
    public float SpatialBlend = 1.0f;
    /// <summary>3D 音效的最小衰减距离</summary>
    public float MinDistance = 1f;
    /// <summary>3D 音效的最大衰减距离</summary>
    public float MaxDistance = 15f;
    /// <summary>播放优先级</summary>
    public AudioPriority Priority = AudioPriority.Medium;
    /// <summary>音量衰减曲线模式</summary>
    public AudioRolloffMode RolloffMode = AudioRolloffMode.Linear;
}

/// <summary>
/// 音频管理器，负责游戏中所有音效和音乐的播放。
/// 使用自定义对象池管理 AudioSource 实例，避免频繁创建销毁。
/// 背景音乐使用专用的独立 AudioSource。
/// </summary>
public class AudioManager : SingletonManager<AudioManager>
{
    /// <summary>背景音乐专用 AudioSource（独立于对象池）</summary>
    [SerializeField] private AudioSource m_MusicSource;
    /// <summary>对象池初始容量</summary>
    [SerializeField] private int m_InitialPoolSize = 10;
    /// <summary>UI 按钮点击的默认音效配置</summary>
    [SerializeField] private AudioSettings m_UiClickAudioSettings;

    /// <summary>空闲 AudioSource 对象池队列</summary>
    private Queue<AudioSource> m_AudioSourcePool;
    /// <summary>当前正在播放的活跃 AudioSource 列表</summary>
    private List<AudioSource> m_ActiveSources;

    protected override void Awake()
    {
        base.Awake();
        DontDestroyOnLoad(gameObject);
        InitializeAudioPool();
    }

    /// <summary>播放 UI 按钮点击音效（快捷方法）</summary>
    public void PlayBtnClick()
    {
        PlaySound(m_UiClickAudioSettings, Vector3.zero);
    }

    /// <summary>
    /// 播放背景音乐。使用专用的 MusicSource，新音乐会替代正在播放的音乐。
    /// </summary>
    /// <param name="settings">音乐播放配置</param>
    public void PlayMusic(AudioSettings settings)
    {
        if (settings == null || settings.Clips.Length == 0) return;

        ConfigureAudioSource(m_MusicSource, settings);
        m_MusicSource.Play();
    }

    /// <summary>
    /// 在指定世界位置播放一次音效。从对象池获取 AudioSource，
    /// 非循环音效播放完毕后自动归还池中。
    /// </summary>
    /// <param name="audioSettings">音效播放配置</param>
    /// <param name="position">世界坐标位置（用于 3D 空间定位）</param>
    public void PlaySound(AudioSettings audioSettings, Vector3 position)
    {
        if (audioSettings == null || audioSettings.Clips.Length == 0) return;

        var source = GetAvailableAudioSource();
        ConfigureAudioSource(source, audioSettings);
        source.transform.position = position;
        source.Play();

        if (!source.loop)
        {
            StartCoroutine(ReturnToPoolWhenDone(source));
        }
    }

    /// <summary>
    /// 等待 AudioSource 播放完毕后归还对象池的协程。
    /// 使用 WaitWhile 持续检测 isPlaying 状态。
    /// </summary>
    private IEnumerator ReturnToPoolWhenDone(AudioSource source)
    {
        yield return new WaitWhile(() => source.isPlaying);
        StopAndReturnToPool(source);
    }

    /// <summary>停止播放并将 AudioSource 回收到对象池</summary>
    private void StopAndReturnToPool(AudioSource source)
    {
        source.Stop();
        m_ActiveSources.Remove(source);
        m_AudioSourcePool.Enqueue(source);
    }

    /// <summary>
    /// 根据 AudioSettings 配置参数设置 AudioSource 的全部属性。
    /// 若有多个 Clip 则随机选择其一。
    /// </summary>
    private void ConfigureAudioSource(AudioSource source, AudioSettings settings)
    {
        source.clip = settings.Clips[Random.Range(0, settings.Clips.Length)];
        source.volume = settings.Volume;
        source.pitch = settings.Pitch;
        source.loop = settings.Loop;
        source.spatialBlend = settings.SpatialBlend;
        source.minDistance = settings.MinDistance;
        source.maxDistance = settings.MaxDistance;
        source.priority = (int)settings.Priority;
        source.rolloffMode = settings.RolloffMode;
    }

    /// <summary>
    /// 从对象池获取可用的 AudioSource。若池为空则先扩容再出队。
    /// 获取后自动加入活跃列表。
    /// </summary>
    private AudioSource GetAvailableAudioSource()
    {
        if (m_AudioSourcePool.Count <= 0)
        {
            for (int i = 0; i < m_InitialPoolSize; i++)
            {
                CreateAudioSourceObject();
            }
        }

        AudioSource source = m_AudioSourcePool.Dequeue();
        m_ActiveSources.Add(source);
        return source;
    }

    /// <summary>初始化对象池：创建初始数量的 AudioSource 并全部入队</summary>
    private void InitializeAudioPool()
    {
        m_AudioSourcePool = new();
        m_ActiveSources = new();

        for (int i = 0; i < m_InitialPoolSize; i++)
        {
            CreateAudioSourceObject();
        }
    }

    /// <summary>
    /// 创建一个新的池化 AudioSource。挂载在 AudioManager 子节点下，
    /// 设置 playOnAwake = false 防止自动播放。
    /// </summary>
    private void CreateAudioSourceObject()
    {
        GameObject audioObject = new("PooledAudioSource");
        audioObject.transform.SetParent(transform);
        AudioSource audioSource = audioObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        m_AudioSourcePool.Enqueue(audioSource);
    }
}
