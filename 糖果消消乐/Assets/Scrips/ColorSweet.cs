using System.Collections.Generic;
using UnityEngine;

public class ColorSweet : MonoBehaviour
{
    public enum ColorType
    {
        YELLOW,//甜品类型比较多，如果真在manger里赋会有点复杂，在这里用颜色属性来代指种类
        PURPLE,
        RED,
        BLUE,
        GREEN,
        PINK,
        ANY,
        COUNT
    }
    [System.Serializable]
    public struct ColorSprite
    {
        public ColorType color;
        public Sprite sprite;
    }
    public ColorSprite[] ColorSprites;//结构体变量
    private Dictionary<ColorType, Sprite> colorSpriteDict;//颜色字典
    private SpriteRenderer sprite;//拿组件
    private ColorType color;
    public int NUMColors//随机颜色的值域
    {
        get { return ColorSprites.Length; }
    }

    public ColorType Color { get => color; set { SetColor(value); } }

    private void Awake()
    {
        Transform sweetTransform = transform.Find("Sweet");
        sprite = sweetTransform != null ? sweetTransform.GetComponent<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        colorSpriteDict = new Dictionary<ColorType, Sprite>();//实例化字典
        for (int i = 0; i < ColorSprites.Length; i++)
        {
            if (!colorSpriteDict.ContainsKey(ColorSprites[i].color))
            {
                colorSpriteDict.Add(ColorSprites[i].color, ColorSprites[i].sprite);
            }
        }
    }

    public void SetColor(ColorType newColor)
    {
        color = newColor;
        if (sprite != null && colorSpriteDict != null && colorSpriteDict.ContainsKey(newColor))
        {
            sprite.sprite = colorSpriteDict[newColor];
        }
    }
}
