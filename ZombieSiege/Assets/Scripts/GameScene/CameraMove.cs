using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraMove : MonoBehaviour
{
    public Transform player;
    //摄像机相对目标对象的偏移向量
    public Vector3 offsetPos;
    //旋转看向点位置偏移量
    public float offsetBody;

    public float moveSpeed;
    public float rotationSpeed;
    //临时计算位置与旋转角
    private Quaternion rotation;
    private Vector3 pos;

    private void Start()
    {
        
    }
    private void Update()
    {
        if (player == null) return;
        pos = player.transform.position + player.forward * offsetPos.z;
        pos += player.up * offsetPos.y;
        pos += player.right * offsetPos.x;
        //根据向量生成四元数旋转角
        rotation = Quaternion.LookRotation(player.position + Vector3.up * offsetBody - transform.position);
        //插值运算实现跟随和旋转
        transform.position = Vector3.Lerp(transform.position, pos, moveSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation,rotationSpeed*Time.deltaTime);
    }

    /// <summary>
    /// 设置跟随的对象
    /// </summary>
    /// <param name="player"></param>
    public void SetTarge(Transform player)
    {
        this.player = player;
    }
}
