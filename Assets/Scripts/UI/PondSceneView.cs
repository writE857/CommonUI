using UnityEngine;

/// <summary>鱼塘场景预制体中的美术层，由玩法页按屏幕尺寸布置。</summary>
public sealed class PondSceneView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer background;
    [SerializeField] private SpriteRenderer road;
    [SerializeField] private SpriteRenderer stoneRing;
    [SerializeField] private SpriteRenderer redLine;
    [SerializeField] private MeshRenderer waterSurface;

    public SpriteRenderer Background => background;
    public bool HasBackground => background != null && background.enabled && background.sprite != null;
    public SpriteRenderer Road => road;
    public SpriteRenderer StoneRing => stoneRing;
    public SpriteRenderer RedLine => redLine;

    /// <summary>水体层的 MeshRenderer（经典场景静态挂在水面节点上）。</summary>
    public MeshRenderer WaterSurface => waterSurface;
}
