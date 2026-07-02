using UnityEngine;

/// <summary>
/// 建造行动对象（ScriptableObject），继承自 ActionSO。
/// 用于在游戏中放置并建造建筑结构。包含建筑预制体、建造时间、
/// 建造各阶段的精灵图、建筑尺寸以及资源消耗等配置数据。
/// 通过右键菜单 "HvO/Actions/BuildAction" 快速创建实例。
/// </summary>
[CreateAssetMenu(fileName = "BuildAction", menuName = "HvO/Actions/BuildAction")]
public class BuildActionSO : ActionSO
{
    /// <summary>建筑结构的预制体，建造完成后实例化该预制体</summary>
    [SerializeField] private StructureUnit m_StructurePrefab;
    /// <summary>建造所需的时间（单位：秒），决定建筑从放置到完成的耗时</summary>
    [SerializeField] private float m_ConstructionTime;
    /// <summary>放置阶段显示的建筑半透明轮廓精灵图，用于预览建筑位置及尺寸</summary>
    [SerializeField] private Sprite m_PlacementSprite;
    /// <summary>地基阶段显示的建筑地基精灵图，表示建造施工中但仍不可用的状态</summary>
    [SerializeField] private Sprite m_FoundationSprite;
    /// <summary>建造完成阶段显示的完工精灵图，表示建筑已可使用</summary>
    [SerializeField] private Sprite m_CompletionSprite;

    /// <summary>建筑在网格中所占的尺寸（格数），以 Vector3Int 表示 X、Y、Z 方向的格子数</summary>
    [SerializeField] private Vector3Int m_BuildingSize;
    /// <summary>建筑原点的偏移量，用于调整建筑在网格中的对齐位置</summary>
    [SerializeField] private Vector3Int m_OriginOffset;

    /// <summary>建造所需的黄金数量</summary>
    [SerializeField] private int m_GoldCost;
    /// <summary>建造所需的木材数量</summary>
    [SerializeField] private int m_WoodCost;

    public StructureUnit StructurePrefab => m_StructurePrefab;
    public float ConstructionTime => m_ConstructionTime;
    public Sprite PlacementSprite => m_PlacementSprite;
    public Sprite FoundationSprite => m_FoundationSprite;
    public Sprite CompletionSprite => m_CompletionSprite;

    public Vector3Int BuildingSize => m_BuildingSize;
    public Vector3Int OriginOffset => m_OriginOffset;

    public int GoldCost => m_GoldCost;
    public int WoodCost => m_WoodCost;

    /// <summary>
    /// 执行建造行动：通知 GameManager 启动建造放置流程。
    /// </summary>
    /// <param name="manager">游戏全局管理器</param>
    public override void Execute(GameManager manager)
    {
        manager.StartBuildProcess(this);
    }
}
