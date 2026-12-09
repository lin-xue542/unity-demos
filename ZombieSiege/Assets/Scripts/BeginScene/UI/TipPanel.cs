using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TipPanel :BasePanel
{
    public Button btnSure;
    public Text txtInfo;
    public override void Init()
    {
        btnSure.onClick.AddListener(()=>{
            UIManager.Instance.HidePanel<TipPanel>();
        });
    }
    /// <summary>
    /// 改变提示内容的方法
    /// </summary>
    /// <param name="str"></param>
    public void Changeinfo(string str)
    {
        txtInfo.text = str;
    }
}
