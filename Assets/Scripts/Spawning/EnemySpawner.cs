using UnityEngine;

/// <summary>
/// 单波敌人中的单个敌人配置。
/// </summary>
[System.Serializable]
public struct EnemyConfig
{
    /// <summary>敌方单位预制体</summary>
    public EnemyUnit EnemyPrefab;
    /// <summary>该单位在此波中的生成权重（概率 = Propability / 总Propability）</summary>
    public float Propability;
}

/// <summary>
/// 单波敌人的完整配置。
/// 包含波次中的所有敌人类型、生成频率和持续时间。
/// </summary>
[System.Serializable]
public struct SpawnWave
{
    /// <summary>本波次可生成的敌人类型数组</summary>
    public EnemyConfig[] Enemies;
    /// <summary>生成间隔（秒），即每隔多久生成一个敌人</summary>
    public float Frequency;
    /// <summary>本波次持续时间（秒）</summary>
    public float Duration;
}

/// <summary>敌人波次生成器状态枚举</summary>
public enum SpawnState
{
    Idle, Spawning, Waiting, Finished
}

/// <summary>
/// 敌人波次生成器，按配置的波次表依次生成敌人。
/// 状态机流转：Idle → Waiting（等待波次间隔）→ Spawning（按频率生成敌人）→ Waiting（下一波）→ ... → Finished。
/// 每个敌人生成时用加权随机从 EnemyConfig 中选择类型。
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    /// <summary>所有波次的配置数组</summary>
    [SerializeField] private SpawnWave[] m_SpawnWaves;
    /// <summary>敌人生成点数组（随机选取）</summary>
    [SerializeField] private Transform[] m_SpawnPoints;
    /// <summary>波次之间的间隔时间（秒）</summary>
    [SerializeField] private float m_DelayBetweenWaves;

    /// <summary>当前波次索引</summary>
    private int m_CurrentWaveIndex;
    /// <summary>波次间隔计时器</summary>
    private float m_DelayBetweenWavesTimer;
    /// <summary>当前波次剩余时间计时器</summary>
    private float m_WaveDurationTimer;
    /// <summary>生成频率计时器</summary>
    private float m_SpawnFrequencyTimer;
    /// <summary>当前生成器状态</summary>
    private SpawnState m_SpawnState = SpawnState.Idle;

    public SpawnState SpawnState => m_SpawnState;

    /// <summary>
    /// 启动生成器：重置到第一波，进入 Waiting 状态。
    /// 由 GameManager.Start() 调用。
    /// </summary>
    public void Startup()
    {
        m_SpawnState = SpawnState.Waiting;
        m_CurrentWaveIndex = 0;
        InitializeTimers();
    }

    /// <summary>
    /// 每帧更新状态机：
    /// - Waiting：倒计时波次间隔 → 进入 Spawning
    /// - Spawning：倒计时波次持续时间 + 生成间隔 → 按频率生成敌人
    ///   波次时间结束 → 下一波或 Finished
    /// </summary>
    void Update()
    {
        if (m_SpawnState == SpawnState.Finished)
        {
            Debug.Log("Spawning Finished");
            return;
        }
        else if (m_SpawnState == SpawnState.Waiting)
        {
            m_DelayBetweenWavesTimer -= Time.deltaTime;

            if (m_DelayBetweenWavesTimer <= 0)
            {
                m_SpawnState = SpawnState.Spawning;
                Debug.Log("Fight wave " + (m_CurrentWaveIndex + 1) + "!");
            }
        }
        else if (m_SpawnState == SpawnState.Spawning)
        {
            m_WaveDurationTimer -= Time.deltaTime;
            m_SpawnFrequencyTimer -= Time.deltaTime;

            if (m_WaveDurationTimer <= 0)
            {
                m_CurrentWaveIndex++;

                if (m_CurrentWaveIndex >= m_SpawnWaves.Length)
                {
                    m_SpawnState = SpawnState.Finished;
                }
                else
                {
                    m_SpawnState = SpawnState.Waiting;
                    InitializeTimers();
                }
            }
            else if (m_SpawnFrequencyTimer <= 0)
            {
                Spawn();
                m_SpawnFrequencyTimer = m_SpawnWaves[m_CurrentWaveIndex].Frequency;
            }
        }
    }

    /// <summary>
    /// 初始化当前波次的计时器：设置间隔、持续时间和生成频率。
    /// </summary>
    void InitializeTimers()
    {
        m_DelayBetweenWavesTimer = m_DelayBetweenWaves;
        m_WaveDurationTimer = m_SpawnWaves[m_CurrentWaveIndex].Duration;
        m_SpawnFrequencyTimer = m_SpawnWaves[m_CurrentWaveIndex].Frequency;
    }

    /// <summary>
    /// 根据当前波次配置生成一个敌人。
    /// 使用加权随机算法：计算总权重 → 取 0~总权重 间随机值 →
    /// 遍历减去每个单位的权重，落在谁的区间内就生成谁。
    /// 生成点从 m_SpawnPoints 中随机选取。
    /// </summary>
    void Spawn()
    {
        float totalPropability = 0;

        foreach (var enemyConfig in m_SpawnWaves[m_CurrentWaveIndex].Enemies)
        {
            totalPropability += enemyConfig.Propability;
        }

        float randomPropability = Random.Range(0, totalPropability);

        foreach (var enemyConfig in m_SpawnWaves[m_CurrentWaveIndex].Enemies)
        {
            if (randomPropability <= enemyConfig.Propability)
            {
                var spawnPoint = m_SpawnPoints[Random.Range(0, m_SpawnPoints.Length)];
                Instantiate(enemyConfig.EnemyPrefab, spawnPoint.position, Quaternion.identity);
                break;
            }

            randomPropability -= enemyConfig.Propability;
        }
    }
}
