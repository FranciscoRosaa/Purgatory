using UnityEngine;
using UnityEngine.UI;

/// <summary>Presentation only; wave timing is owned by WaveDirector.</summary>
public sealed class WaveUpgradeBar : MonoBehaviour
{
    private RectTransform fill;

    internal static WaveUpgradeBar Create(Transform parent)
    {
        var root = new GameObject("Wave Upgrade Timer", typeof(RectTransform));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(.28f, 0f);
        rect.anchorMax = new Vector2(.72f, 0f);
        rect.pivot = new Vector2(.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 68f);
        rect.sizeDelta = new Vector2(0f, 60f);
        var bar = root.AddComponent<WaveUpgradeBar>();
        var border = ImageRect("Bar Border", rect, new Vector2(0f, .7f), Vector2.one, Color.clear);
        var track = ImageRect("Track", border, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, .18f));
        track.offsetMin = new Vector2(2f, 2f);
        track.offsetMax = new Vector2(-2f, -2f);
        bar.fill = ImageRect("White Fill", track, Vector2.zero, Vector2.one, Color.white);
        Edge(border, "Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 2f));
        Edge(border, "Bottom", Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 2f));
        Edge(border, "Left", Vector2.zero, new Vector2(0f, 1f), new Vector2(2f, 0f));
        Edge(border, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(2f, 0f));

        var labelObject = new GameObject("Choose Upgrade", typeof(RectTransform), typeof(Text), typeof(Outline));
        var text = labelObject.GetComponent<Text>();
        var label = text.rectTransform;
        label.SetParent(rect, false);
        label.anchorMin = Vector2.zero;
        label.anchorMax = new Vector2(1f, .65f);
        label.offsetMin = label.offsetMax = Vector2.zero;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 26;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = "Choose Upgrade";
        text.raycastTarget = false;
        var labelOutline = labelObject.GetComponent<Outline>();
        labelOutline.effectColor = Color.black;
        labelOutline.effectDistance = new Vector2(1.5f, -1.5f);
        root.SetActive(false);
        return bar;
    }

    internal void SetRemaining(float remaining, float duration)
    {
        bool visible = remaining > 0f && duration > 0f;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (visible) fill.anchorMax = new Vector2(Mathf.Clamp01(remaining / duration), 1f);
    }

    private static void Edge(Transform parent, string name, Vector2 min, Vector2 max, Vector2 size)
    {
        var edge = ImageRect(name, parent, min, max, Color.black);
        edge.sizeDelta = size;
    }

    private static RectTransform ImageRect(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}
