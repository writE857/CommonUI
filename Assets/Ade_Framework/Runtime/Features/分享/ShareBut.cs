using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;

public class ShareBut : MonoBehaviour
{
    private void Start()
    {
#if Ade_TT || Ade_WX || Ade_KS || UNITY_EDITOR
        GetComponent<Button>().onClick.AddListener(HandleClick);
#else
        gameObject.SetActive(false);
#endif
    }

    private void HandleClick()
    {
        GlobalCanvas.Instance.OpenUI(nameof(ShareUI));
    }

    private void OnDestroy()
    {
        GetComponent<Button>()?.onClick.RemoveListener(HandleClick);
    }
}
