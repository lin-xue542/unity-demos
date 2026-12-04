using UnityEngine;

/// <summary>
/// 环境粒子范围适配：把 LevelParticles 下所有粒子系统的发射区设成"围绕主地图的圆环"。
/// 环内径 = 主图外接圆半径 + 边距，粒子只在地图矩形之外出生（数学上保证地图内零粒子）；
/// 慢速径向外飘，不会倒灌进地图。GameView.InitMap 按当前关卡主图尺寸调用 SetBounds。
/// 挂在场景对象 LevelParticles 根上。
/// </summary>
public class LevelParticlesFit : MonoBehaviour
{
    [SerializeField] private float margin = 0.75f;//环内边离地图外接圆的距离（格）
    [SerializeField] private float thickness = 3f;//环的厚度（粒子出生带宽度，格）

    private ParticleSystem[] systems;

    private void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>(true);
    }

    /// <summary>
    /// 按主地图宽高（格）刷新发射环半径（GameView.InitMap 时调用）
    /// </summary>
    public void SetBounds(float mapWidth, float mapHeight)
    {
        if (systems == null || systems.Length == 0) Awake();
        float halfDiag = Mathf.Sqrt((mapWidth / 2f) * (mapWidth / 2f) + (mapHeight / 2f) * (mapHeight / 2f));//主图外接圆半径
        float inner = halfDiag + margin;
        for (int i = 0; i < systems.Length; i++)
        {
            var sh = systems[i].shape;
            sh.shapeType = ParticleSystemShapeType.Donut;
            sh.radius = inner + thickness / 2f;//环主半径：出生带=[inner, inner+thickness]
            sh.donutRadius = thickness / 2f;
        }
    }
}
