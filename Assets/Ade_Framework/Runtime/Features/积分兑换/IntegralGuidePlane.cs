using Ade_Framework;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IntegralGuidePlane : SingleMono<IntegralGuidePlane>
{
    private IntegralGuideUI _IntegralGuideUI;
    private bool isInitialized;

    private void Init()
    {
        if (isInitialized)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>(
            "Prefabs/UI/StartUIContent/IntegralGuideUI/IntegralGuideUI");
        if (prefab == null && ResourcesManager.Instance.ResPathData != null)
        {
            prefab = ResourcesManager.Instance.LoadSync<GameObject>(PathDataNameClass.IntegralGuideUI);
        }
        if (prefab == null)
        {
            Debug.LogError("IntegralGuideUI prefab was not found in Resources.");
            return;
        }

        _IntegralGuideUI = GameObject.Instantiate(prefab).GetComponent<IntegralGuideUI>();
        if (_IntegralGuideUI == null)
        {
            Debug.LogError("IntegralGuideUI prefab does not contain IntegralGuideUI.");
            return;
        }

        Canvas canvas = _IntegralGuideUI.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 10000;
        }

        DontDestroyOnLoad(_IntegralGuideUI.gameObject);
        isInitialized = true;
        _IntegralGuideUI.Init();
    }

    public void Show()
    {
        if (!isInitialized)
        {
            Init();
        }

        if (_IntegralGuideUI == null)
        {
            return;
        }

        _IntegralGuideUI.Show();
    }
}
