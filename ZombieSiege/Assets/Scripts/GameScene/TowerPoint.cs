using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TowerPoint : MonoBehaviour
{
    private GameObject towerObj = null;//造的塔对象
    public TowerInfo nowTowerInfo = null;//塔的数据
    public List<int> chooseIDs;//可以造的塔的ID

    public void CreateTower(int id)
    {
        TowerInfo info = GameDataMgr.Instance.towerInfoList[id - 1];
        //如果钱不够 就不用建造了
        if(info.money>GameLevelMgr.Instance.player.money)
        {
            return;
        }
        GameLevelMgr.Instance.player.AddMoney(-info.money);
        //创建塔
        if(towerObj!=null)
        {
            Destroy(towerObj);//如果有塔，就删除
            towerObj = null;
        }
        towerObj = Instantiate(Resources.Load<GameObject>(info.res), this.transform.position, Quaternion.identity);
        towerObj.GetComponent<TowerObject>().InitInfo(info);
        nowTowerInfo = info;
        if(nowTowerInfo.nextLev!=0)
        {
            UIManager.Instance.GetPanel<GamePanel>().UpdateSelTower(this);
        }
        else
        {
            UIManager.Instance.GetPanel<GamePanel>().UpdateSelTower(null);
        }
    }


    //触发器进入
    private void OnTriggerEnter(Collider other)
    {
        //如果塔已经满级，就不用更新UI了
        if (nowTowerInfo != null && nowTowerInfo.nextLev == 0) return;
        //更新UI
        UIManager.Instance.GetPanel<GamePanel>().UpdateSelTower(this);
    }
    //触发器离开
    private void OnTriggerExit(Collider other)
    {
        UIManager.Instance.GetPanel<GamePanel>().UpdateSelTower(null);
    }
}
