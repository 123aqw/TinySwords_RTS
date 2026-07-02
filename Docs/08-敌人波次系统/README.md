# 08 - 敌人波次系统

**文件**: `Assets/Scripts/Spawning/EnemySpawner.cs`

## 数据结构

```csharp
[System.Serializable]
public struct EnemyConfig
{
    public EnemyUnit EnemyPrefab;   // 敌人预制体
    public float Propability;       // 生成权重
}

[System.Serializable]
public struct SpawnWave
{
    public EnemyConfig[] Enemies;   // 该波次可生成的敌人类型
    public float Frequency;         // 生成间隔（秒）
    public float Duration;          // 波次持续时间（秒）
}

public enum SpawnState
{
    Idle,       // 未开始
    Spawning,   // 正在生成
    Waiting,    // 波次间等待
    Finished    // 所有波次完成
}
```

## 状态机

```
Idle → Startup() → Waiting
                      │
                 delay计时器到
                      │
                      ▼
                   Spawning
                      │
             ┌──── duration到 ────┐
             │                    │
        还有波次?               最后波次?
             │                    │
          Waiting             Finished
```

## 核心实现

```csharp
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private SpawnWave[] m_SpawnWaves;
    [SerializeField] private Transform[] m_SpawnPoints;       // 随机出生点
    [SerializeField] private float m_DelayBetweenWaves;       // 波次间隔

    private int m_CurrentWaveIndex;
    private float m_DelayBetweenWavesTimer;
    private float m_WaveDurationTimer;
    private float m_SpawnFrequencyTimer;
    private SpawnState m_SpawnState = SpawnState.Idle;

    public SpawnState SpawnState => m_SpawnState;

    // 由 GameManager.Start() 调用启动
    public void Startup()
    {
        m_SpawnState = SpawnState.Waiting;
        m_CurrentWaveIndex = 0;
        InitializeTimers();
    }

    void Update()
    {
        if (m_SpawnState == SpawnState.Finished) return;

        if (m_SpawnState == SpawnState.Waiting)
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
                    m_SpawnState = SpawnState.Finished;
                else
                {
                    m_SpawnState = SpawnState.Waiting;
                    InitializeTimers();
                }
            }
            else if (m_SpawnFrequencyTimer <= 0)
            {
                Spawn();  // 生成敌人
                m_SpawnFrequencyTimer = m_SpawnWaves[m_CurrentWaveIndex].Frequency;
            }
        }
    }
}
```

## 概率生成算法

```csharp
void Spawn()
{
    // 累加所有权重
    float totalPropability = 0;
    foreach (var enemyConfig in m_SpawnWaves[m_CurrentWaveIndex].Enemies)
        totalPropability += enemyConfig.Propability;

    // 随机落在 [0, total) 区间
    float randomPropability = Random.Range(0, totalPropability);

    // 找到随机值落在哪个敌人的区间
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
```

## 配置示例

```
波次1: 哥布林(70%) + 盗贼(30%)  间隔3s  持续30s  等待5s
波次2: 哥布林(50%) + 弓箭手(30%) + 巨魔(20%)  间隔2s  持续45s  等待10s
波次3: 巨魔(40%) + 牛头人(30%) + 蜘蛛(30%)  间隔1.5s  持续60s
→ 波次结束 + 敌人数=0 → 胜利
```

## 与 GameManager 的协作

```csharp
// GameManager.Start()
m_EnemySpawner.Startup();

// GameManager.Update() — 胜利检测
if (m_EnemySpawner.SpawnState == SpawnState.Finished && m_Enemies.Count == 0)
{
    HandleGameOver(true);  // 胜利！
}

// 敌人注册 — EnemyUnit.Start() → base.Start() → GameManager.RegisterUnit(this)
// 敌人注销 — EnemyUnit.Die() → UnregisterUnit() → GameManager.m_Enemies.Remove(this)
```

## 关键设计点

1. **权重概率**：不需要概率总和为 1，权重值任意设置，内部自动归一化
2. **随机出生点**：从 `m_SpawnPoints` 数组中随机选择，支持多方向进攻
3. **波次间冷却**：`m_DelayBetweenWaves` 给玩家喘息时间
4. **Finished 状态不可逆**：一旦所有波次完成，不再生成
