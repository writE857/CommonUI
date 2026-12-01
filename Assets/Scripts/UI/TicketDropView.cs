using UnityEngine;

// @trace MECH-001, MECH-003
public sealed class TicketDropView : MonoBehaviour
{
    public RectTransform layer;

    /// <summary>
    /// 掉落的兑换票模板（预制体里的静态子节点）。运行时 SpawnTicket 直接实例化它，
    /// 想改票的外观（图、颜色、尺寸、子节点）只要在这里编辑即可，不再靠代码生成。
    /// 留空时回退到旧的程序化生成，兼容旧预制体。
    /// </summary>
    public RectTransform ticketTemplate;
}
