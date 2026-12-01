using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class PlayerRunOverlay
{
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);
    private static readonly Color Ink = new Color32(15, 17, 22, 249);
    private static readonly Color Rim = new Color32(105, 85, 76, 255);
    private static readonly Color Copper = new Color32(222, 167, 118, 255);
    private static readonly Color Paper = new Color32(249, 242, 229, 255);
    private static readonly Color Muted = new Color32(186, 178, 169, 255);
    private const float SpectatorMargin = 42f;

    private readonly RectTransform root, defeat, spectator;
    private readonly CanvasGroup defeatFade, spectatorFade;
    private readonly UnityEngine.UI.Image shade, voteTrack, voteFill;
    private readonly RawImage vignette;
    private readonly Texture2D vignetteTexture;
    private readonly Font displayFont;
    private readonly Text headline, detail, retryLabel, watchedPlayer;
    private readonly UnityEngine.UI.Button retry, menu, previous, next;
    private float showAt;
    private bool focusedDefeat;
    private int shownVotes = -1, shownVoters;
    private bool shownVoted;
    private byte shownPlayer = byte.MaxValue;

    internal PlayerRunOverlay(Scene scene, UnityAction retryRun, UnityAction returnToMenu,
        UnityAction previousPlayer, UnityAction nextPlayer)
    {
        // A root canvas uses viewport dimensions. A child canvas would anchor to the HUD container.
        var overlay = new GameObject("Player life overlay", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        root = (RectTransform)overlay.transform;
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        shade = Box("Defeat shade", root, new Color32(12, 12, 15, 0), true);
        Stretch(shade.rectTransform, 0f);
        vignetteTexture = MakeVignette();
        vignette = new GameObject("Defeat vignette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        vignette.transform.SetParent(root, false);
        Stretch(vignette.rectTransform, 0f);
        vignette.raycastTarget = false;
        vignette.texture = vignetteTexture;

        if (System.Array.Exists(Font.GetOSInstalledFontNames(), name => name == "Georgia"))
            displayFont = Font.CreateDynamicFontFromOSFont("Georgia", 60);

        defeat = Box("Defeat panel", root, new Color32(7, 8, 11, 155)).rectTransform;
        Place(defeat, Center, Vector2.zero, new Vector2(600f, 334f));
        defeatFade = defeat.gameObject.AddComponent<CanvasGroup>();
        var frame = Box("Defeat frame", defeat, Rim);
        Stretch(frame.rectTransform, 6f);
        var card = Box("Defeat surface", frame.transform, Ink);
        Stretch(card.rectTransform, 1f);
        Place(Box("Top accent", card.transform, Copper).rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -0.5f), new Vector2(158f, 2f));

        var diamond = Box("Copper diamond", card.transform, Copper).rectTransform;
        Place(diamond, Center, new Vector2(0f, 109f), new Vector2(17f, 17f));
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Stretch(Box("Diamond center", diamond, Ink).rectTransform, 2f);
        Place(Box("Diamond point", diamond, Copper).rectTransform, Center, Vector2.zero, new Vector2(5f, 5f));
        var fineRule = new Color32(109, 84, 70, 255);
        Place(Box("Left rule", card.transform, fineRule).rectTransform, Center, new Vector2(-72f, 109f), new Vector2(96f, 1f));
        Place(Box("Right rule", card.transform, fineRule).rectTransform, Center, new Vector2(72f, 109f), new Vector2(96f, 1f));

        headline = Label("Result", card.transform, 59, FontStyle.Bold, Paper, displayFont);
        Place(headline.rectTransform, Center, new Vector2(0f, 51f), new Vector2(538f, 80f));
        detail = Label("Run result", card.transform, 20, FontStyle.Normal, Muted);
        Place(detail.rectTransform, Center, new Vector2(0f, -8f), new Vector2(508f, 46f));
        Place(Box("Action divider", card.transform, new Color32(73, 63, 63, 255)).rectTransform, Center,
            new Vector2(0f, -47f), new Vector2(488f, 1f));

        retry = Button("Retry", card.transform, Copper, new Color32(28, 19, 16, 255), retryRun, out retryLabel);
        menu = Button("Main menu", card.transform, new Color32(46, 44, 49, 255), Paper, returnToMenu, out _);
        Place((RectTransform)menu.transform, Center, new Vector2(125f, -92f), new Vector2(218f, 51f));

        voteTrack = Box("Retry votes track", card.transform, new Color32(59, 51, 52, 255));
        Place(voteTrack.rectTransform, Center, new Vector2(0f, -132f), new Vector2(254f, 3f));
        voteFill = Box("Retry votes fill", voteTrack.transform, Copper);
        Stretch(voteFill.rectTransform, 0f);

        spectator = Box("Spectator bar", root, Rim).rectTransform;
        spectator.pivot = BottomCenter;
        Place(spectator, BottomCenter, new Vector2(0f, SpectatorMargin), new Vector2(390f, 86f));
        spectatorFade = spectator.gameObject.AddComponent<CanvasGroup>();
        var strip = Box("Spectator surface", spectator, Ink);
        Stretch(strip.rectTransform, 1f);
        Place(Box("Spectator accent", strip.transform, Copper).rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -0.5f), new Vector2(76f, 2f));
        var spectatorTitle = Label("Spectator mode", strip.transform, 14, FontStyle.Bold, Copper);
        spectatorTitle.text = "SPECTATING";
        Place(spectatorTitle.rectTransform, Center, new Vector2(0f, 18f), new Vector2(228f, 19f));
        watchedPlayer = Label("Watched player", strip.transform, 25, FontStyle.Bold, Paper);
        Place(watchedPlayer.rectTransform, Center, new Vector2(0f, -12f), new Vector2(238f, 31f));
        previous = SpectatorButton("Previous player", "‹", strip.transform, -156f, previousPlayer);
        next = SpectatorButton("Next player", "›", strip.transform, 156f, nextPlayer);
        Hide();
    }

    internal void Hide() => root.gameObject.SetActive(false);

    internal void ShowSpectator()
    {
        root.gameObject.SetActive(true);
        shade.gameObject.SetActive(false);
        vignette.gameObject.SetActive(false);
        defeat.gameObject.SetActive(false);
        spectator.gameObject.SetActive(true);
        showAt = Time.unscaledTime;
        UpdateSpectator(0, false);
    }

    internal void ShowDefeat(bool team, int wave, int totalWaves)
    {
        root.gameObject.SetActive(true);
        shade.gameObject.SetActive(true);
        vignette.gameObject.SetActive(true);
        spectator.gameObject.SetActive(false);
        defeat.gameObject.SetActive(true);
        headline.text = team ? "TEAM DEFEATED" : "GAME OVER";
        headline.fontSize = team ? 50 : 59;
        detail.text = team ? "Vote to restart the run together." :
            totalWaves > 0 ? $"Reached wave {wave} of {totalWaves}" : "Your run has ended";
        retryLabel.text = "Retry";
        retry.interactable = true;
        menu.gameObject.SetActive(!team);
        voteTrack.gameObject.SetActive(team);
        Place((RectTransform)retry.transform, Center, new Vector2(team ? 0f : -125f, -92f),
            new Vector2(team ? 254f : 218f, 51f));
        focusedDefeat = false;
        shownVotes = -1;
        showAt = Time.unscaledTime;
        UpdateDefeat();
    }

    internal void UpdateDefeat()
    {
        float age = Time.unscaledTime - showAt;
        float dim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.66f, age));
        shade.color = new Color(0.043f, 0.042f, 0.053f, dim * 0.45f);
        vignette.color = new Color(0f, 0f, 0f, dim * 0.87f);

        float entry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.62f, age));
        defeat.localScale = Vector3.one * Fit(defeat);
        defeat.anchoredPosition = Vector2.up * Mathf.Lerp(-13f, 0f, entry);
        defeatFade.alpha = entry;
        defeatFade.blocksRaycasts = defeatFade.interactable = entry > 0.85f;
        if (!focusedDefeat && defeatFade.interactable)
        {
            focusedDefeat = true;
            if (retry.interactable) EventSystem.current?.SetSelectedGameObject(retry.gameObject);
        }
    }

    internal void UpdateSpectator(byte player, bool canSwitch)
    {
        if (shownPlayer != player)
        {
            shownPlayer = player;
            watchedPlayer.text = player > 0 ? $"Player {player}" : "Waiting for the team";
        }
        previous.interactable = next.interactable = canSwitch;
        float entry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - showAt) / 0.24f));
        spectator.anchoredPosition = Vector2.up * Mathf.Lerp(SpectatorMargin - 6f, SpectatorMargin, entry);
        spectator.localScale = Vector3.one * Fit(spectator);
        spectatorFade.alpha = entry;
    }

    internal void UpdateVotes(int votes, int total, bool voted)
    {
        if (shownVotes == votes && shownVoters == total && shownVoted == voted) return;
        shownVotes = votes;
        shownVoters = total;
        shownVoted = voted;
        retryLabel.text = voted ? $"Voted   {votes}/{total}" : $"Retry   {votes}/{total}";
        retry.interactable = !voted;
        detail.text = voted ? "Waiting for the other players." : "Vote to restart the run together.";
        voteFill.rectTransform.anchorMax = new Vector2(total > 0 ? Mathf.Clamp01((float)votes / total) : 0f, 1f);
    }

    private float Fit(RectTransform item)
    {
        float widthScale = Mathf.Max(40f, root.rect.width - 32f) / item.rect.width;
        float heightScale = Mathf.Max(40f, root.rect.height - 32f) / item.rect.height;
        return Mathf.Min(1f, Mathf.Min(widthScale, heightScale));
    }

    private static UnityEngine.UI.Button SpectatorButton(string name, string arrow, Transform parent, float x, UnityAction action)
    {
        var button = Button(name, parent, new Color32(44, 40, 43, 255), Paper, action, out var label);
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        label.fontSize = 31;
        label.text = arrow;
        Place((RectTransform)button.transform, Center, new Vector2(x, 0f), new Vector2(48f, 46f));
        return button;
    }

    private static UnityEngine.UI.Button Button(string title, Transform parent, Color face, Color ink,
        UnityAction action, out Text label)
    {
        var background = Box(title, parent, Color.white, true);
        var button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = background;
        var colors = button.colors;
        colors.normalColor = face;
        colors.highlightedColor = Color.Lerp(face, Color.white, 0.17f);
        colors.selectedColor = Color.Lerp(face, Color.white, 0.17f);
        colors.pressedColor = Color.Lerp(face, Color.black, 0.20f);
        colors.disabledColor = Color.Lerp(face, new Color32(117, 111, 110, 255), 0.72f);
        colors.fadeDuration = 0.10f;
        button.colors = colors;
        label = Label("Label", background.transform, 21, FontStyle.Bold, ink);
        label.text = title;
        Stretch(label.rectTransform, 0f);
        button.onClick.AddListener(action);
        MenuAudio.BindClick(button);
        return button;
    }

    private static UnityEngine.UI.Image Box(string name, Transform parent, Color color, bool raycast = false)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static Text Label(string name, Transform parent, int size, FontStyle style, Color color, Font font = null)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -rect.offsetMin;
    }

    private static Texture2D MakeVignette()
    {
        const int size = 96;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = 2f * x / (size - 1) - 1f;
                float dy = 2f * y / (size - 1) - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.31f, 1.21f, distance));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(edge * 255f));
            }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Defeat vignette mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    internal void Dispose()
    {
        if (root != null) Object.Destroy(root.gameObject);
        Object.Destroy(vignetteTexture);
        if (displayFont != null) Object.Destroy(displayFont);
    }
}
