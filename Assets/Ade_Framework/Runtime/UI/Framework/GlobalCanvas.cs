using System;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.UI;

namespace Ade_Framework 
{
    public class GlobalCanvas : SingleMono<GlobalCanvas>
    {
        public Dictionary<string, UIBase> UIGameObjects = new Dictionary<string, UIBase>();
        public Transform MainCanvas;
        public CanvasGroup MaskCanvasGroup;
        public Canvas _Canvas;
        public CanvasScaler canvasScaler;

        public Camera UICamera;

        public float Size;

        /// <summary>
        /// 本项目不创建 Ade 的 GlobalCanvasGroup 容器：Hierarchy 里不出现该节点。
        /// Ade 面板 prefab（ShareUI/RankUI/TaskUI/...）已各自带独立 Canvas，
        /// 因此 FindUI 加载后直接实例化到场景根即可渲染，无需父级 Canvas 容器。
        /// </summary>
        public void Init()
        {
            float width = Screen.width / 1080f;
            float height = Screen.height / 1920f;
            Size = width < height ? width : height;
            LogManager.Log(Size);
        }

        public T FindUI<T>(string uiName, UILayer uILayer = UILayer.Middle)
        where T : UIBase
        {
            if (!UIGameObjects.ContainsKey(uiName))
            {
                GameObject prefab = ResourcesManager.Instance.LoadSync<GameObject>(uiName);
                if (prefab == null)
                {
                    LogManager.LogError("未找到该UI界面：" + uiName);
                    return default;
                }
                // 面板自带 Canvas，直接实例化到场景根；不再依赖 GlobalCanvasGroup 层级。
                GameObject uiTemp = Instantiate(prefab);
                uiTemp.SetActive(false);
                uiTemp.name = uiName;
                UIBase uIBase = uiTemp.GetComponent<UIBase>();
                if (uIBase == null)
                {
                    LogManager.LogError("UI 缺少 UIBase 组件：" + uiName);
                    Destroy(uiTemp);
                    return default;
                }
                uIBase.Init();
                UIButtonClickSound.RegisterHierarchy(uiTemp.transform);
                UIGameObjects.Add(uiName, uIBase);
            }
            return UIGameObjects[uiName] as T;
        }

        /// 判断超出屏幕
        /// </summary>
        /// <param name="uiElement"></param>
        /// <returns></returns>
        public bool IsUIVisibleOnScreen(RectTransform uiElement)
        {
            Vector3[] worldCorners = new Vector3[4];
            uiElement.GetWorldCorners(worldCorners);

            for (int i = 0; i < worldCorners.Length; i++)
            {
                Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(_Canvas.worldCamera, worldCorners[i]);

                if ((screenPoint.x < 0 || screenPoint.x > Screen.width ||
                    screenPoint.y < 0 || screenPoint.y > Screen.height))
                {
                    return false; // 只要有一个角在屏幕外，就算超出
                }
            }

            return true;
        }

        /// <summary>
        /// 世界坐标转屏幕坐标
        /// </summary>
        public Vector3 UIToScreen(Vector2 v2)
        {
            return RectTransformUtility.WorldToScreenPoint(UICamera, v2);
        }

        public Vector3 WorldToUIPosition(Vector3 worldPosition)
        {
            //1.将3D坐标转到屏幕坐标 一般MainCamera是3D对象摄像机  如果不是获取对应摄像机
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(Camera.main, worldPosition);
            LogManager.Log(RectTransformUtility.WorldToScreenPoint(Camera.main, worldPosition));
            Vector2 uiPosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(MainCanvas.GetComponent<RectTransform>(), screenPoint, UICamera, out uiPosition);
            return uiPosition;
        }

        public Vector2 ConvertUIPositionBetweenRects(
            RectTransform fromRect,
            RectTransform toRect)
        {
            // 1. 获取世界坐标
            Vector3 worldPos = fromRect.position;

            // 2. 转换为目标 Rect 的本地坐标
            Vector2 localPos;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                toRect,
                RectTransformUtility.WorldToScreenPoint(UICamera, worldPos),
                UICamera,
                out localPos);

            return localPos;
        }
        /// <summary>
        /// 获得UI三层的Transform
        /// </summary>
        /// <param name="uILayer"></param>
        /// <returns></returns>
        public Transform GetUILayer(UILayer uILayer)
        {
            // 本项目不创建容器，返回 null；调用方需判空。
            return MainCanvas == null ? null : MainCanvas.GetChild((int)uILayer);
        }

        public void OpenUI(string uiName, UILayer uILayer = UILayer.Middle)
        {
            UIBase ui = FindUI<UIBase>(uiName, uILayer);
            if (ui == null) return;
            ui.transform.SetAsLastSibling();
            ui.Open();
        }

        public void OpenUI(string uiName, object[] data1, UILayer uILayer = UILayer.Middle)
        {
            UIBase ui = FindUI<UIBase>(uiName, uILayer);
            if (ui == null) return;
            ui.transform.SetAsLastSibling();
            ui.Open(data1);
        }

        public void CloseUI(string uiName)
        {
            UIBase ui = FindUI<UIBase>(uiName);
            if (ui != null) ui.Close();
        }
    }

    public enum UILayer
    {
        Down = 0,
        Middle,
        MiddleTop,
        Top
    }
}
