using UnityEngine;
public class SingletonAutoMono<T> : MonoBehaviour where T : MonoBehaviour
{
    /*1.继承Mono的类，继承它会实现单例
     *2.不需要手动挂载，第一次调用它的方法时，会自动挂载
     *3.挂载方式：空物体名==类名，过场景不会移除
     *4.继承它的类在写Awake时需要重写虚方法
     */
    private static T instance;
    public static T Instance
    {
        get
        {
            //return instance;
            if (instance == null)//还没挂载
            {
                //动态挂载
                GameObject obj = new GameObject();
                //物体名改为类名
                obj.name = typeof(T).ToString();
                instance = obj.AddComponent<T>();
                //过场景不移除
                DontDestroyOnLoad(obj);
            }
            return instance;
        }
    }
    //T可能需要使用Awake，所以改成保护类型的虚函数
    protected virtual void Awake()
    {
        instance = this as T;//this在定义时还没有赋值，所以只能在Awake实现
    }
}
//优点：不再使用手动挂载，进一步规避问题