using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GamePanel : BasePanel
{
    public Image imgHP;
    public Text txtHP;
    public Text txtWave;
    public Text txtMoney;

    //血条宽度初始值（单位：像素点）
    public float hpW=500;
    public Button btnQuit;
    //下方造塔组件父对象，控制整体显隐
    public Transform botTrans;
    //管理下方三个复合控件
    public List<TowerBtn> towerBtns = new List<TowerBtn>();

    //当前进入和选中的造塔点
    private TowerPoint nowSelTowerPoint;
    private bool checkInput;
    public override void Init()
    {
        btnQuit.onClick.AddListener(() =>{
            //隐藏面板
            UIManager.Instance.HidePanel<GamePanel>();
            //返回开始场景
            SceneManager.LoadScene("BeginScene");
        });
        //隐藏造塔相关UI
        botTrans.gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Confined;//锁定鼠标（方便转向）
    }
    /// <summary>
    /// 更新安全区血量显示
    /// </summary>
    /// <param name="HP">当前血量</param>
    /// <param name="maxHP">最大血量</param>
    public void ChangeTowerHP(int HP,int maxHP)
    {
        txtHP.text = HP + "/" + maxHP;
        //更新血条长度
        (imgHP.transform as RectTransform).sizeDelta = new Vector2((float)HP / maxHP * hpW, 45);
    }
    /// <summary>
    /// 更新波数显示
    /// </summary>
    /// <param name="waveNum">当前波数</param>
    /// <param name="maxWaveNum">最大波数</param>
    public void ChangeWaveNum(int waveNum,int maxWaveNum)
    {
        txtWave.text = waveNum + "/" + maxWaveNum;
    }

    /// <summary>
    /// 更新金币数量
    /// </summary>
    /// <param name="money">当前获得金币数</param>
    public void ChangeMoneyNum(int money)
    {
        txtMoney.text = money.ToString();
    }

    /// <summary>
    /// 更新造塔UI
    /// </summary>
    public void UpdateSelTower(TowerPoint point)
    {
        nowSelTowerPoint = point;
        if(nowSelTowerPoint==null)
        {
            checkInput = false;
            botTrans.gameObject.SetActive(false);
        }else
        {
            checkInput = true;
            botTrans.gameObject.SetActive(true);
            //根据造塔点的信息，决定显示内容
            nowSelTowerPoint = point;
            if (nowSelTowerPoint.nowTowerInfo == null)
            {
                //显示三个按钮
                for (int i = 0; i < towerBtns.Count; i++)
                {
                    towerBtns[i].gameObject.SetActive(true);
                    towerBtns[i].InitInfo(nowSelTowerPoint.chooseIDs[i], "数字键" + (i + 1));
                }
            }
            else
            {
                //隐藏三个按钮
                for (int i = 0; i < towerBtns.Count; i++)
                {
                    towerBtns[i].gameObject.SetActive(false);
                }
                //显示一个按钮
                towerBtns[1].gameObject.SetActive(true);
                towerBtns[1].InitInfo(nowSelTowerPoint.nowTowerInfo.nextLev, "空格键");
            }
        }
            
    }

    protected override void Update()
    {
        base.Update();
        if (!checkInput) return;
        //监听信息进行造塔
        if(nowSelTowerPoint.nowTowerInfo==null)
        {
            //监听123
            if(Input.GetKeyDown(KeyCode.Alpha1))
            {
                nowSelTowerPoint.CreateTower(nowSelTowerPoint.chooseIDs[0]);
            }else if(Input.GetKeyDown(KeyCode.Alpha2))
            {
                nowSelTowerPoint.CreateTower(nowSelTowerPoint.chooseIDs[1]);
            }
            else if(Input.GetKeyDown(KeyCode.Alpha3))
            {
                nowSelTowerPoint.CreateTower(nowSelTowerPoint.chooseIDs[2]);
            }
        }
        else
        {
            //监听空格
            if(Input.GetKeyDown(KeyCode.Space))
            {
                nowSelTowerPoint.CreateTower(nowSelTowerPoint.nowTowerInfo.nextLev);
            }
        }
    }
}
