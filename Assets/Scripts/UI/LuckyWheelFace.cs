using UnityEngine;
using UnityEngine.UI;

public sealed class LuckyWheelFace : MaskableGraphic
{
    private static readonly Color32[] SectorColors =
    {
        new Color32(239, 181, 67, 255), new Color32(247, 207, 113, 255),
        new Color32(250, 239, 207, 255), new Color32(242, 226, 181, 255),
        new Color32(225, 242, 208, 255), new Color32(202, 230, 177, 255),
        new Color32(225, 242, 208, 255), new Color32(202, 230, 177, 255)
    };

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        float radius = Mathf.Min(rect.width, rect.height) * .417f;
        const int segments = 20;

        for (int sector = 0; sector < LuckyWheel.SectorCount; sector++)
        {
            int center = mesh.currentVertCount;
            Color32 tint = SectorColors[sector];
            mesh.AddVert(rect.center, tint, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = LuckyWheel.SectorAngle * (sector - .5f + i / (float)segments) * Mathf.Deg2Rad;
                var point = rect.center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                mesh.AddVert(point, tint, Vector2.zero);
                if (i > 0) mesh.AddTriangle(center, center + i, center + i + 1);
            }
        }
    }
}
