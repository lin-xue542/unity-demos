using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 缓存池(对象池)模块 管理器
/// </summary>
public class PoolMgr : SingletonBase<PoolMgr>
{
    /*预制体对象池
     * 使用原则：
     * 1.预制体物品需要放到Resources文件夹中，通过动态加载进行使用
     * 2.柜子（对象池）名为Pool，抽屉名==物体名==Resources下的路径
     * 3.每个物品下需要挂载PoolObj脚本，设置物品的最大数量
     * 使用方法：
     * 1.用GetObj得到对应柜子的物体，用PushObj归还物品（用抽屉名找）
     * 2.用ClearPool方法，清空引用（跨场景时使用）
     * 补充说明：老师的脚本中还内置了非预制体的对象池方法，需要后续去主动学习
     */

    #region 内部类（抽屉类）
    /// <summary>
    /// 抽屉（池子中的数据）对象
    /// </summary>
    private class PoolData
    {
        /*1.新加入对象，用PushUsedList方法放入
         *2.正常使用对象用Push和Pop方法(通过NeedCreate属性判断是否还有物体可用）
         *3.使用前需要用PoolObj脚本设置物品数量最大值
         */
        //记录使用和未使用的对象
        private Stack<GameObject> dataStack = new Stack<GameObject>();
        private List<GameObject> usedList = new List<GameObject>();
        //物品数量上限
        private int maxNum;
        //抽屉根对象
        private GameObject rootObj;
        //容器中对象的数量
        public int UnUsedCount => dataStack.Count;
        public int UsedCount => usedList.Count;
        /// <summary>
        /// 进行使用中对象数量和最大容量进行比较 小于返回true 需要实例化
        /// </summary>
        public bool NeedCreate => usedList.Count < maxNum;

        /// <summary>
        /// 初始化构造函数
        /// </summary>
        /// <param name="root">柜子（缓存池）对象</param>
        /// <param name="name">抽屉对象的名字</param>
        /// <param name="usedObj">放入的第一个物体</param>
        public PoolData(GameObject root, string name, GameObject usedObj)
        {
            /*1.定义抽屉空物体，作为对象池的子对象
             *2.把useObje物体记录到“在使用”数组中
             *3.获取PoolObj脚本初始化maxNum
             */
            //建立父子关系
            if (PoolMgr.isOpenLayout)
            {
                //创建抽屉对象
                rootObj = new GameObject(name);
                rootObj.transform.SetParent(root.transform);
            }

            //创建抽屉时 外部肯定是会动态创建一个对象使用
            PushUsedList(usedObj);

            PoolObj poolObj = usedObj.GetComponent<PoolObj>();
            if (poolObj == null)
            {
                Debug.LogError("请为使用缓存池功能的预设体对象挂载PoolObj脚本 用于设置数量上限");
                return;
            }
            //记录上限数量值
            maxNum = poolObj.maxNum;
        }

        /// <summary>
        /// 从抽屉中弹出数据对象（要使用）
        /// </summary>
        /// <returns>想要的对象</returns>
        public GameObject Pop()
        {
            /*1.如果有没使用的，拿出没使用的。否则，取出使用时间最长的对象。
             *2.使用前，记录&激活物体，切断父子关系
             */
            //取出对象
            GameObject obj;
            if (UnUsedCount > 0)
            {
                obj = dataStack.Pop();
            }
            else
            {
                //取出使用时间最长的对象
                obj = usedList[0];
                usedList.RemoveAt(0);
            }
            //使用前做记录
            usedList.Add(obj);
            //激活对象
            obj.SetActive(true);
            //断开父子关系
            if (PoolMgr.isOpenLayout)
                obj.transform.SetParent(null);
            return obj;
        }

        /// <summary>
        /// 将物体放入到抽屉对象中（不用了）
        /// </summary>
        /// <param name="obj">要放入的对象</param>
        public void Push(GameObject obj)
        {
            /*把使用列表记录的物品放回栈中
             */
            //失活放入抽屉的对象
            obj.SetActive(false);
            //放入对应抽屉的根物体中 建立父子关系
            if (PoolMgr.isOpenLayout)
                obj.transform.SetParent(rootObj.transform);
            //通过栈记录对应的对象数据
            dataStack.Push(obj);
            //从记录容器中移除
            usedList.Remove(obj);
        }

        /// <summary>
        /// 将对象压入到使用中的容器中记录（新加入）
        /// </summary>
        /// <param name="obj"></param>
        public void PushUsedList(GameObject obj)
        {
            usedList.Add(obj);
        }
    }
    #endregion

    #region 抽屉类（数据对象类和逻辑类）
    /// <summary>
    /// 方便在字典当中用里式替换原则 存储子类对象
    /// </summary>
    public abstract class PoolObjectBase { }

    /// <summary>
    /// 用于存储 数据结构类 和 逻辑类 （不继承mono的）容器类
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public class PoolObject<T> : PoolObjectBase where T : class
    {
        public Queue<T> poolObjs = new Queue<T>();
    }
    #endregion

    //柜子容器
    private Dictionary<string, PoolData> poolDic = new Dictionary<string, PoolData>();

    /// <summary>
    /// 用于存储数据结构类、逻辑类对象的 池子的字典容器
    /// </summary>
    private Dictionary<string, PoolObjectBase> poolObjectDic = new Dictionary<string, PoolObjectBase>();

    //池子根对象
    private GameObject poolObj;
    //是否开启布局功能
    public static bool isOpenLayout = true;

    public PoolMgr()
    {
        //如果根物体为空 就创建
        if (poolObj == null && isOpenLayout)
            poolObj = new GameObject("Pool");
    }

    /// <summary>
    /// 拿东西的方法
    /// </summary>
    /// <param name="name">抽屉容器的名字</param>
    /// <returns>从缓存池中取出的对象</returns>
    public GameObject GetObj(string name)
    {
        /*如果需要创建对象，就创建加入到对象池中，反之，直接取出物品。
         */
        //如果根物体为空 就创建（感觉冗余）
        if (poolObj == null && isOpenLayout)
            poolObj = new GameObject("Pool");
        GameObject obj;

        //如果 没有抽屉|需要创建对象
        if (!poolDic.ContainsKey(name) ||
            (poolDic[name].UnUsedCount == 0 && poolDic[name].NeedCreate))
        {
            //动态创建对象
            obj = GameObject.Instantiate(Resources.Load<GameObject>(name));
            //实例化出来的对象 默认会在名字后面加一个(Clone)
            //重命名过后，方便往里面放
            obj.name = name;

            //如果需要创建抽屉
            if (!poolDic.ContainsKey(name))
                poolDic.Add(name, new PoolData(poolObj, name, obj));
            else//实例化出来的对象 需要记录到使用中的对象容器中
                poolDic[name].PushUsedList(obj);
        }
        //当抽屉中有对象 或者 使用中的对象超上限了 直接去取出来用
        else
        {
            obj = poolDic[name].Pop();
        }
        return obj;
    }

    /// <summary>
    /// 获取自定义的数据结构类和逻辑类对象 （不继承Mono的）
    /// </summary>
    /// <typeparam name="T">数据类型</typeparam>
    /// <returns></returns>
    public T GetObj<T>(string nameSpace = "") where T : class, IPoolObject, new()
    {
        //池子的名字 是根据类的类型来决定的 就是它的类名
        string poolName = nameSpace + "_" + typeof(T).Name;
        //有池子
        if (poolObjectDic.ContainsKey(poolName))
        {
            PoolObject<T> pool = poolObjectDic[poolName] as PoolObject<T>;
            //池子当中是否有可以复用的内容
            if (pool.poolObjs.Count > 0)
            {
                //从队列中取出对象 进行复用
                T obj = pool.poolObjs.Dequeue() as T;
                return obj;
            }
            //池子当中是空的
            else
            {
                //必须保证存在无参构造函数
                T obj = new T();
                return obj;
            }
        }
        else//没有池子
        {
            T obj = new T();
            return obj;
        }

    }

    /// <summary>
    /// 往缓存池中放回对象
    /// </summary>
    /// <param name="name">抽屉（对象）的名字</param>
    /// <param name="obj">希望放回的对象</param>
    public void PushObj(GameObject obj)
    {
        //往抽屉当中放对象
        poolDic[obj.name].Push(obj);
    }

    /// <summary>
    /// 将自定义数据结构类和逻辑类 放入池子中
    /// </summary>
    /// <typeparam name="T">对应类型</typeparam>
    public void PushObj<T>(T obj, string nameSpace = "") where T : class, IPoolObject
    {
        //如果想要压入null对象 是不被允许的
        if (obj == null)
            return;
        //池子的名字 是根据类的类型来决定的 就是它的类名
        string poolName = nameSpace + "_" + typeof(T).Name;
        //有池子
        PoolObject<T> pool;
        if (poolObjectDic.ContainsKey(poolName))
            //取出池子 压入对象
            pool = poolObjectDic[poolName] as PoolObject<T>;
        else//没有池子
        {
            pool = new PoolObject<T>();
            poolObjectDic.Add(poolName, pool);
        }
        //在放入池子中之前 先重置对象的数据
        obj.ResetInfo();
        pool.poolObjs.Enqueue(obj);
    }

    /// <summary>
    /// 用于清除整个柜子当中的数据 
    /// 使用场景 主要是 切场景时
    /// </summary>
    public void ClearPool()
    {
        poolDic.Clear();
        poolObj = null;
        poolObjectDic.Clear();
    }
}

/// <summary>
/// 想要被复用的 数据结构类、逻辑类 都必须要继承该接口
/// </summary>
public interface IPoolObject
{
    /// <summary>
    /// 重置数据的方法
    /// </summary>
    void ResetInfo();
}