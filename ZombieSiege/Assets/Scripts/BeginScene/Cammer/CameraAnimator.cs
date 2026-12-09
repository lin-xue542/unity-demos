using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class CameraAnimator : MonoBehaviour
{
    private Animator animator;
    
    //动画播放完成后要执行的委托
    private UnityAction overAction;
    void Start()
    {
        animator = GetComponent<Animator>();

    }
    //左转
    public void TurnLeft(UnityAction action)
    {
        animator.SetTrigger("Left");
        overAction = action;
    }
        
    //右转
    public void TurnRight(UnityAction action)
    {
        animator.SetTrigger("Right");
        overAction = action;
    }
    public void PlayerOver()
    {
        overAction?.Invoke();
        overAction = null;
    }

}
