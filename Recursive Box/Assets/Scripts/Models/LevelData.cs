using System.Collections.Generic;

/// <summary>
/// 一个关卡的原始数据（纯字符串地图，不含任何运行时状态——GameState 每次加载时从它新建）。
/// 写法约定：
/// 1. mainMap = 主地图（固定 ID "MainWorld"），必须存在；
/// 2. innerMaps = 容器箱子的内部地图，key 用编号 "1"~"9"，和父图里写的数字字符一一对应；
/// 3. parentSpaceId 不用手写：加载时自动推导——哪张图里写了数字 k，图 k 的父地图就是哪张图
///    （数字本身就表达了"谁装着谁"，手写父链是重复信息，关卡多了容易漏、容易错）；
/// 4. 递归箱关卡只有主地图（内部含 'D'），innerMaps 留空即可。
/// 字符表沿用地图约定：#=墙 .=空 B=箱 P=玩家 N=箱目标 U=玩家目标 1~9=容器箱 D=递归箱。
/// </summary>
public class LevelData
{
    public string name;//关卡名（日志与将来的选关界面显示用）
    public string[] mainMap;//主地图
    public Dictionary<string, string[]> innerMaps = new Dictionary<string, string[]>();//容器箱编号 → 内部地图

    public LevelData(string name, string[] mainMap)
    {
        this.name = name;
        this.mainMap = mainMap;
    }
}
