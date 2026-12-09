using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SettingPanel : BasePanel
{
    public Button btnClose;
    public Toggle togMusic;
    public Toggle togSound;
    public Slider SliderMusic;
    public Slider SliderSound;
    public override void Init()
    {
        MusicData data = GameDataMgr.Instance.musicData;
        togMusic.isOn = data.musicOpen;
        togSound.isOn = data.soundOpen;
        SliderMusic.value = data.musicValue;
        SliderSound.value = data.soundValue;

        btnClose.onClick.AddListener(() =>
        {
            UIManager.Instance.HidePanel<SettingPanel>();
            //保存数据
            GameDataMgr.Instance.SaveMusicData();
        });
        togMusic.onValueChanged.AddListener((v) =>
        {
            //开关背景音乐
            BKMusic.Instance.SetIsOpen(v);
            //记录数据
            GameDataMgr.Instance.musicData.musicOpen = v;

        });
        togSound.onValueChanged.AddListener((v) =>
        {
            //只记录数据
            GameDataMgr.Instance.musicData.soundOpen = v;
        });
        SliderMusic.onValueChanged.AddListener((v) =>
        {
            BKMusic.Instance.ChangeValue(v);
            GameDataMgr.Instance.musicData.musicValue = v;
        });
        SliderSound.onValueChanged.AddListener((v) =>
        {
            GameDataMgr.Instance.musicData.soundValue = v;
        });

    }
}
