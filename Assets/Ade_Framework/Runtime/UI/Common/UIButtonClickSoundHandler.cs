using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 挂在按钮上，被真正点到时播一声统一 UI 音效。
///
/// 为什么不用 <c>onClick.AddListener</c>：项目里有几处会执行
/// <c>button.onClick.RemoveAllListeners()</c>（订单列的门/设置按钮、
/// 公告按钮、建筑奖励按钮、图鉴入口等），挂在 onClick 上的监听会被一起清掉；
/// 界面复用、二次打开后按钮就永久没声音了。这里改成接收指针点击事件，
/// 和 onClick 的监听列表完全无关，所以不管业务怎么清都不会失效。
///
/// 只能由 <see cref="UIButtonClickSound"/> 在运行期添加，不要手动挂到预制体上。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonClickSoundHandler : MonoBehaviour, IPointerClickHandler
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // 不可点、被禁用的按钮不发声（Button 自己也不会响应点击）。
        if (eventData.button != PointerEventData.InputButton.Left
            || button == null || !button.isActiveAndEnabled || !button.IsInteractable()
            || !UIButtonClickSound.NeedsClickSound(button))
            return;

        UIButtonClickSound.PlayClick();
    }
}
