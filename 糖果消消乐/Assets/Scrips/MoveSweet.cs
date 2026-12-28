using System.Collections;
using UnityEngine;

public class MoveSweet : MonoBehaviour
{
    //因为糖果有的是不可以移动的，有的是可以移动的，所以我们可以把糖果的基本脚本和移动脚本分开
    private GameSweet sweet;//取糖果本体，用来改坐标
    private IEnumerator moveCoroutine;//协程，用于随时中断动画

    private void Awake()
    {
        sweet = GetComponent<GameSweet>();
    }

    //为了让move有动画，改为开启/结束一个协程
    public void Move(int newX, int newY, float time)
    {
        /*为什么要开启旧协程，打开新协程？
         * 因为有可能会出现，在糖果下落过程中，目标落点发生改变的情况，此时糖果就会运行新的协程。
         * 旧的协程不关闭的话，糖果便会出现上下频闪的情况。
         */
        if (moveCoroutine != null)
        {
            StopCoroutine(moveCoroutine);//旧协程停止掉
        }
        moveCoroutine = MoveCoroutine(newX, newY, time);
        StartCoroutine(moveCoroutine);
    }

    //负责移动的协同程序
    private IEnumerator MoveCoroutine(int newX, int newY, float time)
    {
        if (sweet == null || sweet.gameManager == null) yield break;

        //更新虚拟数据
        sweet.X = newX;
        sweet.Y = newY;

        Vector3 startpos = transform.position;//起始位置
        Vector3 endpos = sweet.gameManager.CorrectPosition(newX, newY);
        if (time <= 0f)
        {
            transform.position = endpos;
            yield break;
        }

        for (float t = 0; t < time; t += Time.deltaTime)//加上这个，移动的动画就会很流畅
        {
            transform.position = Vector3.Lerp(startpos, endpos, t / time);
            yield return null;
        }
        transform.position = endpos;//防止最后没有到达位置
    }
}
