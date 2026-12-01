using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class ButtonExtension : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public Action OnButtonDown;       // 按钮按下事件
    public Action OnButtonUp;         // 按钮抬起事件
    public Action OnLongPress;        // 长按事件

    private bool isButtonPressed = false; // 按钮是否被按下
    private float pressDuration = 0f;     // 按钮按下的持续时间

    public void OnPointerDown(PointerEventData eventData)
    {
        isButtonPressed = true;
        pressDuration = 0f;
        OnButtonDown?.Invoke();
        StartCoroutine(CheckLongPress()); // 启动长按检测协程
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isButtonPressed = false;
        pressDuration = 0f;
        OnButtonUp?.Invoke(); // 触发按钮抬起事件
    }

    private IEnumerator CheckLongPress()
    {
        while (isButtonPressed)
        {
            pressDuration += Time.unscaledDeltaTime; // 不受时间缩放影响
            if (pressDuration >= 1f) // 长按时间达到1秒
            {
                OnLongPress?.Invoke(); // 触发长按事件
                isButtonPressed = false;
            }
            yield return null; // 等待下一帧
        }
    }
}