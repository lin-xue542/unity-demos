public class SingletonBase<T> where T : class, new()
{
    /*1.非继承Mono的类，继承它会实现单例
     *2.必须有一个公共无参构造函数（在第一次使用它时会自己new一个出来）
     */
    private static T instance;
    public static T Instance
    {
        get
        {
            if (instance == null)
                instance = new T();
            return instance;
        }
    }
}