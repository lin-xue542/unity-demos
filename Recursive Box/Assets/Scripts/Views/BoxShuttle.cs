using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 幽灵箱穿梭：推入/推出容器的箱子，生成一次性"幽灵箱"按世界坐标
/// 从起点格滑到终点格（时长与镜头转场同步，两端每帧重算防缩放脱轨），
/// 到达后销毁幽灵、显示终点地图里的实体箱子——视觉上就是同一只箱子丝滑滑过去。
/// </summary>
public class BoxShuttle
{
    #region 字段与构造
    private readonly GameObject puBoxPrefab;
    private readonly SceneTree tree;
    private readonly Transform parent;//幽灵箱的父节点（视图根，不进场景树，不受镜头缩放影响）
    private readonly float duration;//时长
    private readonly List<Ghost> ghosts = new List<Ghost>();

    //跨空间穿梭中的一次性"幽灵箱"：一条跨空间位移记录对应一只幽灵
    private class Ghost
    {
        public GameObject obj;//幽灵本体
        public string fromSpace;//起点所在地图
        public Vector2Int fromCell;//起点格
        public string toSpace;//终点所在地图
        public Vector2Int toCell;//终点格
        public float timer;//已经飞了多久
        public GameObject realBox;//滑到终点后要显示的实体箱子
    }

    public BoxShuttle(Transform parent, GameObject puBoxPrefab, SceneTree tree, float duration)
    {
        this.parent = parent;
        this.puBoxPrefab = puBoxPrefab;
        this.tree = tree;
        this.duration = duration;
    }
    #endregion

    #region 生成幽灵
    //视图收到跨空间移动记录后调用：为每条记录生成幽灵，并隐藏终点实体
    public void SpawnFromRecords(List<MoveCommand.MoveInfo> crossMoves)
    {
        if (crossMoves == null) return;
        for (int i = 0; i < crossMoves.Count; i++) Spawn(crossMoves[i]);
    }
    private void Spawn(MoveCommand.MoveInfo cm)
    {
        //终点的实体箱子先隐藏，幽灵滑到再显示
        GameObject realBox = null;
        if (tree.TryGetBoxObject(cm.ToSpaceId, cm.ToPos, out GameObject destObj))
        {
            destObj.SetActive(false);
            realBox = destObj;
        }
        GameObject ghostObj = UnityEngine.Object.Instantiate(puBoxPrefab, parent);
        SceneTree.ApplySorting(ghostObj, SceneTree.DynamicLayerName, SceneTree.GhostOrder);//幽灵：动态层高位，飞行演出盖住一切实体
        Ghost ghost = new Ghost();
        ghost.obj = ghostObj;
        ghost.fromSpace = cm.FromSpaceId;
        ghost.fromCell = cm.FromPos;
        ghost.toSpace = cm.ToSpaceId;
        ghost.toCell = cm.ToPos;
        ghost.timer = 0f;
        ghost.realBox = realBox;
        ghosts.Add(ghost);
    }
    #endregion

    //每帧推进所有幽灵（视图 Update 调用）：起点/终点的世界坐标每帧重算（转场缩放中也不脱轨）
    public void Tick(GameState state)
    {
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            Ghost g = ghosts[i];
            if (g.obj == null) { ghosts.RemoveAt(i); continue; }
            g.timer += Time.deltaTime;
            float k = Mathf.Clamp01(g.timer / Mathf.Max(duration, 0.0001f));//这里应该也是安全考虑
            //k = 幽灵移动时长/总共需要移动的时长 == 移动进度
            if (state == null || !state.spaces.ContainsKey(g.fromSpace) || !state.spaces.ContainsKey(g.toSpace))
            {
                //如果情况错误
                UnityEngine.Object.Destroy(g.obj);
                ghosts.RemoveAt(i);
                continue;
            }
            //算出两个
            Vector3 fromPos = tree.CellWorld(state.spaces[g.fromSpace], g.fromCell);
            Vector3 toPos = tree.CellWorld(state.spaces[g.toSpace], g.toCell);
            float fromScale = tree.CellWorldScale(state.spaces[g.fromSpace]);
            float toScale = tree.CellWorldScale(state.spaces[g.toSpace]);
            g.obj.transform.position = Vector3.Lerp(fromPos, toPos, k);
            g.obj.transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, k);
            if (k >= 1f)
            {
                if (g.realBox != null) g.realBox.SetActive(true);//交棒：显示终点实体
                UnityEngine.Object.Destroy(g.obj);
                ghosts.RemoveAt(i);
            }
        }
    }

    //场景重建时清空幽灵
    public void Clear()
    {
        for (int i = 0; i < ghosts.Count; i++)
        {
            if (ghosts[i].obj != null) UnityEngine.Object.Destroy(ghosts[i].obj);
        }
        ghosts.Clear();
    }
}
