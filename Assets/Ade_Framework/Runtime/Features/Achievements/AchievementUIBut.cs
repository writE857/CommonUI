using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Ade_Framework;

public class AchievementUIBut : MonoBehaviour
{
    void Start()
    {
        gameObject.GetComponent<Button>().onClick.AddListener(() =>
        {
            GlobalCanvas.Instance.OpenUI(PathDataNameClass.AchievementUI);
        });
    }
}
