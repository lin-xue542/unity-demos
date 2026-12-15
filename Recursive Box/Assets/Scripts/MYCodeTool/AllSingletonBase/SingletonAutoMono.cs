using UnityEngine;
public class SingletonAutoMono<T> : MonoBehaviour where T : MonoBehaviour
{
    /*1.继承Mono的类，继承它会实现单例
     *2.不需要手动挂载，第一次调用它的方法时，会自动挂载
     *3.挂载方式：空物体名==类名，过场景不会移除
     *4.继承它的类在写Awake时需要重写虚方法
     */
    private static T instance;

    //是否已经创建过实例：销毁后不再重建。
    //场景关闭/退出 Play 时，各对象的 OnDestroy 仍会访问本单例（例如移除 Update 监听），
    //若此时实例已先被销毁，"instance == null" 会被误判成"还没挂载"而在关闭过程中新建 GameObject，
    //Unity 会报 "Some objects were not cleaned up when closing the scene"
    private static bool hasCreated;

    public static T Instance
    {
        get
        {
            //只在第一次访问时自动挂载；之后即使实例被销毁也不重建（调用方需自行判空）
            if (instance == null && !hasCreated)
            {
                //动态挂载
                GameObject obj = new GameObject();
                //物体名改为类名
                obj.name = typeof(T).ToString();
                instance = obj.AddComponent<T>();
                //过场景不移除
                DontDestroyOnLoad(obj);
                hasCreated = true;
            }
            return instance;
        }
    }

    //T可能需要使用Awake，所以改成保护类型的虚函数
    protected virtual void Awake()
    {
        instance = this as T;//this在定义时还没有赋值，所以只能在Awake实现
        hasCreated = true;
    }

    //销毁时清空静态引用，避免后续继续拿到"已销毁"的引用
    protected virtual void OnDestroy()
    {
        if (ReferenceEquals(instance, this)) instance = null;
    }
}
//优点：不再使用手动挂载，进一步规避问题