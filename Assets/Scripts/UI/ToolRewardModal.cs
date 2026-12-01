using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class ToolRewardModal : MonoBehaviour
{
    [Serializable]
    private sealed class ToolPreview
    {
        public string title;
        [TextArea] public string description;
    }

    [SerializeField] private TMP_Text _title;
    [SerializeField] private ToolRewardPreview _preview;
    [SerializeField] private TMP_Text _description;
    [SerializeField] private TMP_Text _status;
    [SerializeField] private Button _acquireButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private Button _backdrop;
    [SerializeField] private UIPopAnim _popAnim;
    [SerializeField] private ToolPreview _remove;
    [SerializeField] private ToolPreview _basket;
    [SerializeField] private ToolPreview _shuffle;
    [SerializeField] private ToolPreview _quake;

    private UnityAction _acquire;
    private UnityAction _close;
    private string _idleStatus;

    private void Awake()
    {
        _idleStatus = _status.text;
        _acquireButton.onClick.AddListener(() => _acquire?.Invoke());
        _closeButton.onClick.AddListener(() => _close?.Invoke());
        _backdrop.onClick.AddListener(() => _close?.Invoke());
    }

    public void Present(PondTool tool, UnityAction acquire, UnityAction close)
    {
        ToolPreview preview = tool switch
        {
            PondTool.Basket => _basket,
            PondTool.Shuffle => _shuffle,
            PondTool.Quake => _quake,
            _ => _remove
        };

        _acquire = acquire;
        _close = close;
        _title.text = preview.title;
        _description.text = preview.description;
        gameObject.SetActive(true);
        _preview.Show(tool);
        SetStatus(_idleStatus, false);
        _popAnim.PlayPop(0.82f, 0.24f, 1f);
    }

    public void SetStatus(string message, bool acquiring)
    {
        _status.text = message;
        _acquireButton.interactable = !acquiring;
    }
}
