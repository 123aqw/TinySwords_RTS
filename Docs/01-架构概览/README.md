# 01 - 架构概览

## 整体架构

TinySwords 采用 **Manager 中心化架构**，以 `GameManager` 为核心调度所有游戏逻辑。

```
┌─────────────────────────────────────────────────┐
│                  GameManager                     │
│  (单例 - 游戏主循环/点击检测/资源管理/单位注册)      │
├─────────────────────────────────────────────────┤
│  ┌──────────┐ ┌──────────┐ ┌────────────────┐   │
│  │AudioMgr  │ │TilemapMgr│ │ EnemySpawner   │   │
│  │(音频池)   │ │(寻路/建造)│ │ (波次生成)      │   │
│  └──────────┘ └──────────┘ └────────────────┘   │
├─────────────────────────────────────────────────┤
│  ┌──────────────────────────────────────────┐    │
│  │            Unit System                    │    │
│  │  Unit → HumanoidUnit → SoldierUnit        │    │
│  │                       → RangerUnit        │    │
│  │                       → WorkerUnit        │    │
│  │                       → EnemyUnit         │    │
│  │                          → EnemyRanger    │    │
│  │  Unit → StructureUnit → TowerUnit         │    │
│  └──────────────────────────────────────────┘    │
├─────────────────────────────────────────────────┤
│  ┌──────────────────────────────────────────┐    │
│  │              UI Layer                     │    │
│  │  ActionBar / ConfirmationBar / Resources  │    │
│  └──────────────────────────────────────────┘    │
└─────────────────────────────────────────────────┘
```

## 核心设计模式

### 1. 单例模式 (Singleton)

`SingletonManager<T>` 是泛型单例基类，`GameManager`、`AudioManager`、`TilemapManager` 均继承自它。

```csharp
// SingletonManager.cs - 关键实现
public class SingletonManager<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T instance;
    public static T Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<T>();
                if (instance == null)
                {
                    GameObject go = new GameObject(typeof(T).Name);
                    instance = go.AddComponent<T>();
                }
            }
            return instance;
        }
    }
}
```

### 2. 状态模式 (State Pattern)

单位通过 `UnitState` 枚举驱动行为：

```
Idle → Moving → Attacking → Idle
                    ↓
                  Dead
```

另有 `UnitTask` 枚举表示高层任务目标（Build/Chop/Mine/Attack/ReturnResource）。

### 3. 命令模式 (Command Pattern) — ScriptableObject Actions

`ActionSO` 及其子类封装可序列化的单位指令：

```
ActionSO (abstract)
├── BuildActionSO    — 建造建筑
├── TrainUnitActionSO — 训练单位
└── UnitStanceActionSO — 切换姿态(攻击/防御)
```

### 4. 策略模式 (Strategy Pattern) — 单位行为

不同单位子类重写 `UpdateBehaviour()` 实现各自的行为逻辑。

### 5. 对象池模式

`AudioManager` 使用对象池管理 `AudioSource` 实例，避免频繁创建销毁。另外参见 [10 - 对象池系统](../10-对象池系统/README.md) 了解如何将此模式扩展到弹射物、文字弹窗等高频对象。

### 6. 动画控制 — TroopsAnimator

`TroopsAnimator`（`Assets/Scripts/TroopsAnimator.cs`）挂载在每个需要动画的单位上，是对 Unity `Animator` 的封装层：

```
HumanoidUnit / Unit 组件
        │
        ▼
  TroopsAnimator              ← 业务层调用: TriggerAttack() / SetRun() / IsChopping()
        │
        ▼
  Animator (Unity 原生)       ← 底层: animator.SetTrigger(hash) / SetFloat(hash) / SetBool(hash)
```

所有动画参数名在 `Awake` 时通过 `Animator.StringToHash()` 预计算为 int 哈希，运行时避免字符串查找开销。对外暴露的方法语义化强（如 `TriggerAttackDirectional(Vector2)` 内部判方向触发 AttackUp/AttackDown），调用方无需关心动画机的具体参数名。

### 5. 对象池模式

`AudioManager` 使用对象池管理 `AudioSource` 实例，避免频繁创建销毁。

## 游戏主循环

```csharp
// GameManager.Update() — 每帧执行
void Update()
{
    if (m_GameState == GameState.Paused) return;

    // 1. 检查胜利条件：所有波次结束 && 敌人清空
    if (m_EnemySpawner.SpawnState == SpawnState.Finished && m_Enemies.Count == 0)
    {
        HandleGameOver(true);
        return;
    }

    // 2. 摄像机拖拽
    m_CameraController.Update();

    // 3. 建造放置模式 或 点击检测
    if (m_PlacementProcess != null)
        m_PlacementProcess.Update();
    else if (HvoUtils.TryGetShortClickPosition(out Vector2 inputPosition))
        DetectClick(inputPosition);
}
```

## 点击检测流程 (DetectClick)

```
玩家点击
    │
    ├── UI上? → 忽略
    │
    ├── 选中工人 + 点击树? → 伐木
    ├── 选中工人 + 点击金矿? → 采矿
    │
    ├── 点击玩家单位? → 选中/派遣建造/交还资源
    ├── 点击敌人?     → 攻击指令
    └── 点击地面?     → 移动指令
```

## 关键数据流

### 资源流
```
树木 ──伐木──→ 工人 ──存储──→ 仓库建筑 → +木材
金矿 ──采矿──→ 工人 ──存储──→ 仓库建筑 → +金币
金币+木材 ──消耗──→ 建造/训练
```

### 战斗流
```
单位检测敌人 → 设置目标 → 移动到攻击范围 → 自动攻击 → 延迟伤害 → 目标扣血 → 死亡
```
