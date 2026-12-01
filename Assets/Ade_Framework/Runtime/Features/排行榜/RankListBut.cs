using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;

public class RankListBut : MonoBehaviour
{
    void Start()
    {
#if Ade_TT
        gameObject.GetComponent<Button>().onClick.AddListener(() =>
        {
            GlobalCanvas.Instance.OpenUI(PathDataNameClass.RankUI, UILayer.MiddleTop);
        });
#else
        gameObject.SetActive(false);
#endif
    }
}
