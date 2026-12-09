using JetBrains.Annotations;
using LitJson;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum JsonType
{
    JsonUtlty,
    LitJson
}

/// <summary>
/// json数据管理类 主要用于进行 Json的序列化存储到硬盘 和反序列化从硬盘中读取到内存中
/// </summary>
public class JsonMgr
{
    private static JsonMgr instance = new JsonMgr();
    public static JsonMgr Instance => instance;
    private JsonMgr() { }
    
    /// <summary>
    /// 存储JSON数据
    /// </summary>
    /// <param name="data">数据</param>
    /// <param name="fileName">文件名</param>
    /// <param name="type">存储方式</param>
    public void SaveData(object data,string fileName,JsonType type = JsonType.LitJson)
    {
        //确定路径
        string path = Application.persistentDataPath + "/" + fileName + ".json";
        string jsonStr = "";
        switch(type)
        {
            case JsonType.JsonUtlty:
                jsonStr = JsonUtility.ToJson(data);
                break;
            case JsonType.LitJson:
                jsonStr = JsonMapper.ToJson(data);
                break;
        }

    }

    /// <summary>
    /// 读取JSON数据
    /// </summary>
    /// <typeparam name="T">数据类型</typeparam>
    /// <param name="fileName">文件名</param>
    /// <param name="type">存储方式</param>
    /// <returns></returns>
    public T LoadData<T>(string fileName, JsonType type = JsonType.LitJson) where T : new()
    {
        //确定从哪个路径读取(游戏开场时，是有数据默认值的，所以这里需要加判断）
        string path = Application.persistentDataPath + "/" + fileName + ".json";
        //先判断是否存在文件
        if (!File.Exists(path))
            path = Application.streamingAssetsPath + "/" + fileName + ".json";
        if (!File.Exists(path)) return new T();//如果两个文件都没有，返回空（因此加约束，保证有无参构造函数）

        //进行反序列化
        string jsonStr = File.ReadAllText(path);
        T data = default(T);
        switch(type)
        {
            case JsonType.JsonUtlty:
                data = JsonUtility.FromJson<T>(jsonStr);
                break;
            case JsonType.LitJson:
                data = JsonMapper.ToObject<T>(jsonStr);
                break;
        }
        return data;
    }
}


