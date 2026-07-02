using UnityEngine;

/// <summary>
/// 建造流程状态机，管理单个建筑的整个施工过程。
/// 负责：施工进度计时、建造粒子特效、建造音效控制、
/// 工人进出管理、建筑完成后切换精灵并通知相关组件。
/// </summary>
public class BuildingProcess
{
    /// <summary>建造配置（建筑预制体、工期、精灵等）</summary>
    private BuildActionSO m_BuildAction;
    /// <summary>当前执行建造的工人</summary>
    private WorkerUnit m_Worker;
    /// <summary>正在建造中的建筑实例</summary>
    private StructureUnit m_Structure;
    /// <summary>建造中播放的粒子特效实例</summary>
    private ParticleSystem m_ConstructionEffect;
    /// <summary>施工进度计时器</summary>
    private float m_ProgressTimer;
    /// <summary>建造是否已完成</summary>
    private bool m_IsFinished;
    /// <summary>建造音效播放间隔（秒）</summary>
    private float m_BuildSoundFrequency = 0.7f;
    /// <summary>上次播放建造音效的时间戳</summary>
    private float m_LastBuildSoundTime;

    /// <summary>建造是否正在进行中（有工人且工人状态为 Building）</summary>
    private bool InProgress => HasActiveWorker && m_Worker.CurrentState == UnitState.Building;
    /// <summary>是否有活跃的建造工人</summary>
    public bool HasActiveWorker => m_Worker != null;

    /// <summary>
    /// 初始化建造流程：实例化粒子特效和建筑地基，
    /// 设置建筑为地基精灵，派遣工人前往施工。
    /// </summary>
    /// <param name="buildAction">建造配置</param>
    /// <param name="placementPosition">建筑放置位置（世界坐标）</param>
    /// <param name="worker">执行建造的工人</param>
    /// <param name="constructionEffectPrefab">建造粒子特效预制体</param>
    public BuildingProcess(
        BuildActionSO buildAction,
        Vector3 placementPosition,
        WorkerUnit worker,
        ParticleSystem constructionEffectPrefab
    )
    {
        m_BuildAction = buildAction;
        var effectOffset = new Vector3(0, -1f, 0);
        m_ConstructionEffect = Object.Instantiate(
            constructionEffectPrefab,
            placementPosition + effectOffset,
            Quaternion.identity
        );
        m_Structure = Object.Instantiate(buildAction.StructurePrefab);
        m_Structure.Renderer.sprite = m_BuildAction.FoundationSprite;
        m_Structure.transform.position = placementPosition;
        m_Structure.RegisterProcess(this);
        worker.SendToBuild(m_Structure);
    }

    /// <summary>
    /// 每帧更新施工进度：
    /// 工人就位后 → 累加进度 → 播放粒子特效和建造音效 →
    /// 进度满后 → 切换为完成精灵 → 通知工人和建筑完工。
    /// </summary>
    public void Update()
    {
        if (m_IsFinished) return;

        if (InProgress)
        {
            m_ProgressTimer += Time.deltaTime;

            if (!m_ConstructionEffect.isPlaying)
            {
                m_ConstructionEffect.Play();
            }

            // 按固定频率播放建造敲击音效
            if (Time.time >= m_LastBuildSoundTime + m_BuildSoundFrequency)
            {
                m_Worker.PlayBuildSound();
                m_LastBuildSoundTime = Time.time;
            }

            if (m_ProgressTimer >= m_BuildAction.ConstructionTime)
            {
                m_IsFinished = true;
                m_Structure.Renderer.sprite = m_BuildAction.CompletionSprite;
                m_Worker.OnBuildingFinished();
                m_Structure.OnConstructionFinished();
            }
        }
    }

    /// <summary>
    /// 分配工人到当前建造流程。仅在尚无活跃工人时生效。
    /// </summary>
    public void AddWorker(WorkerUnit worker)
    {
        if (HasActiveWorker) return;
        m_Worker = worker;
    }

    /// <summary>移除当前工人并停止建造粒子特效</summary>
    public void RemoveWorker()
    {
        if (!HasActiveWorker) return;
        m_Worker = null;
        m_ConstructionEffect.Stop();
    }
}
