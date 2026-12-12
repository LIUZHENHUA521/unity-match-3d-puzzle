using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// Match the Photoshop layers across the bottom navigation bars.
public sealed class PotBottomTabs : MonoBehaviour {
    public enum Tab { Exchange, Glory, Home, Ranking, Collection }

    const int Count = 5, CellWidth = 144, AtlasStride = 148, TeamAtlasColumn = 5;
    const int BackgroundHeight = 152, BarHeight = 169, DividerWidth = 2;
    const float IconY = 26, SelectedLift = 24;
    internal const float SlideDuration = .16f;
    const float ContentDuration = .22f;
    static readonly Color32 DividerColor = new Color32(20, 86, 154, 255);

    readonly RawImage[] backgrounds = new RawImage[Count];
    readonly RawImage[] insetTiles = new RawImage[Count];
    readonly RectTransform[] icons = new RectTransform[Count];
    readonly RectTransform[] dividers = new RectTransform[Count - 1];
    readonly RectTransform[] insetDividers = new RectTransform[Count - 1];
    Canvas canvas;
    Texture2D atlas;
    Button[] buttons;
    Tab selected;
    RectTransform page, body, pageInset;
    internal Tab Selected => selected;
    internal RectTransform Content { get; set; }

    public static PotBottomTabs Attach(RectTransform bar, RectTransform inset, Tab selected, params Button[] buttons) {
        var view = bar.gameObject.AddComponent<PotBottomTabs>();
        view.Build(bar, inset, selected, buttons);
        view.Select(selected, immediate: true);
        return view;
    }

    public static void AttachToCollection(Match3DUIView collection, Match3DFlow flow) {
        var page = (RectTransform)collection.transform;
        var body = RectUnder(page, "Collection safe content");
        body.anchorMax = Vector2.one;
        body.offsetMin = body.offsetMax = Vector2.zero;
        var fit = collection.GetComponent<Match3DUIFitContent>();
        fit.bounds = body;
        fit.content.SetParent(body, false);

        var inset = RectUnder(page, "Collection bottom inset");
        inset.anchorMax = Vector2.right;
        var bar = RectUnder(page, "Collection bottom tabs");
        bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0);
        bar.pivot = new Vector2(.5f, 0);
        bar.sizeDelta = new Vector2(CellWidth * Count, BarHeight);

        Action[] actions = { flow.ShowPotExchange, flow.ShowPotGlory, null, flow.ShowPotLeaderboard, null };
        var buttons = new Button[Count];
        for (int i = 0; i < Count; i++) {
            var hit = RectUnder(bar, "Collection tab " + (Tab)i);
            hit.anchoredPosition = new Vector2(i * CellWidth, 0);
            hit.sizeDelta = new Vector2(CellWidth, BackgroundHeight);
            var image = hit.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            var button = buttons[i] = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var open = actions[i];
            Match3DUIView.AddClickListener(button, flow.PotTabClick((Tab)i, () => { flow.Home(); open?.Invoke(); }));
        }
        var tabs = Attach(bar, inset, Tab.Collection, buttons);
        tabs.page = page;
        tabs.body = body;
        tabs.Content = body;
        tabs.pageInset = inset;
        tabs.LateUpdate();
        fit.Fit();
    }

    void LateUpdate() {
        if (!page || Screen.width <= 0) return;
        var bar = (RectTransform)transform;
        float scale = page.rect.width / (CellWidth * Count);
        float unitsPerPixel = page.rect.width / Screen.width;
        var safe = Screen.safeArea;
        float bottom = safe.yMin * unitsPerPixel;
        bar.localScale = Vector3.one * scale;
        bar.anchoredPosition = Vector2.up * bottom;
        pageInset.sizeDelta = new Vector2(0, bottom);
        body.offsetMin = new Vector2(safe.xMin * unitsPerPixel, bottom + BarHeight * scale);
        body.offsetMax = -new Vector2((Screen.width - safe.xMax) * unitsPerPixel, (Screen.height - safe.yMax) * unitsPerPixel);
    }

    void Build(RectTransform bar, RectTransform inset, Tab initialTab, Button[] targets) {
        atlas = Resources.Load<Texture2D>("Match3D/HomeSkinPS/PotBottomTabs");
        canvas = bar.GetComponentInParent<Canvas>();
        buttons = targets;
        // Place the visual layers below the existing click targets.
        var art = RectUnder(bar, "Tab artwork");
        art.sizeDelta = Vector2.right * (CellWidth * Count);
        art.SetAsFirstSibling();

        for (int i = 0; i < Count; i++) {
            var tab = (Tab)i;
            bool team = tab == Tab.Collection && initialTab != Tab.Collection;
            string name = team ? "Team" : tab.ToString();
            int x = i * CellWidth, atlasX = (team ? TeamAtlasColumn : i) * AtlasStride + 2;
            backgrounds[i] = Layer(art, "Background " + name, x, 0, BackgroundHeight);
            var icon = Layer(art, "Icon " + name, x, IconY, 126);
            icons[i] = icon.rectTransform;
            icon.uvRect = UV(atlasX, 158, CellWidth, 126);
            Layer(art, "Label " + name, x, 10, 48).uvRect = UV(atlasX, 288, CellWidth, 48);
            // Extend each tab's own bottom row through the device's safe-area inset.
            var tile = Layer(inset, "Inset " + name, 0, 0, 0);
            tile.rectTransform.anchorMin = new Vector2((float)i / Count, 0);
            tile.rectTransform.anchorMax = new Vector2((float)(i + 1) / Count, 1);
            tile.rectTransform.offsetMin = tile.rectTransform.offsetMax = Vector2.zero;
            insetTiles[i] = tile;
        }
        for (int i = 1; i < Count; i++) {
            dividers[i - 1] = Divider(art, "Tab divider " + i);
            dividers[i - 1].sizeDelta = new Vector2(DividerWidth, BackgroundHeight);
            insetDividers[i - 1] = Divider(inset, "Inset divider " + i);
            insetDividers[i - 1].anchorMax = Vector2.up;
        }
    }

    void OnEnable() => Canvas.preWillRenderCanvases += AlignDividers;
    void OnDisable() => Canvas.preWillRenderCanvases -= AlignDividers;

    void AlignDividers() {
        if (!canvas) return;
        var rootCanvas = canvas.rootCanvas;
        var camera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
        var art = (RectTransform)dividers[0].parent;
        var inset = (RectTransform)insetDividers[0].parent;
        var artPixels = HorizontalPixelRange(art, camera);
        var insetPixels = HorizontalPixelRange(inset, camera);
        if (artPixels.y <= artPixels.x || insetPixels.y <= insetPixels.x) return;

        float artUnitsPerPixel = art.rect.width / (artPixels.y - artPixels.x);
        float insetUnitsPerPixel = inset.rect.width / (insetPixels.y - insetPixels.x);
        // Scale the PSD's 2 px divider with the bar, then share its snapped edges with the inset.
        int widthPixels = Mathf.Max(1, Mathf.RoundToInt(DividerWidth / artUnitsPerPixel));
        for (int i = 0; i < dividers.Length; i++) {
            float center = artPixels.x + (i + 1) * CellWidth / artUnitsPerPixel;
            float x = Mathf.Round(center - widthPixels * .5f);
            dividers[i].anchoredPosition = Vector2.right * ((x - artPixels.x) * artUnitsPerPixel);
            dividers[i].sizeDelta = new Vector2(widthPixels * artUnitsPerPixel, BackgroundHeight);
            insetDividers[i].anchoredPosition = Vector2.right * ((x - insetPixels.x) * insetUnitsPerPixel);
            insetDividers[i].sizeDelta = Vector2.right * (widthPixels * insetUnitsPerPixel);
        }
    }

    static Vector2 HorizontalPixelRange(RectTransform rect, Camera camera) {
        float y = rect.rect.yMin;
        float left = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.xMin, y, 0)).x;
        float right = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.xMax, y, 0)).x;
        return new Vector2(left, right);
    }

    public void Select(Tab tab, bool immediate = false) {
        if (!immediate && tab == selected) return;
        selected = tab;
        for (int i = 0; i < Count; i++) {
            bool active = (int)tab == i;
            int atlasX = active ? AtlasStride + 2 : 2;
            backgrounds[i].uvRect = UV(atlasX, 2, CellWidth, BackgroundHeight);
            insetTiles[i].uvRect = UV(atlasX, 2 + BackgroundHeight - 1, CellWidth, 1);
            if (buttons[i]) buttons[i].interactable = !active;

            SetTabHeight(icons[i], IconY + (active ? SelectedLift : 0), active, immediate);
        }
    }

    internal static void SetTabHeight(RectTransform tab, float y, bool active, bool immediate) {
        tab.DOKill();
        if (immediate) tab.anchoredPosition = new Vector2(tab.anchoredPosition.x, y);
        else tab.DOAnchorPosY(y, SlideDuration).SetEase(active ? Ease.OutBack : Ease.OutQuad).SetUpdate(true)
            .SetLink(tab.gameObject, LinkBehaviour.CompleteOnDisable);
    }

    internal void PlayContentEntrance(int direction) {
        var content = Content;
        if (!content || !content.gameObject.activeInHierarchy) return;
        var mask = content.GetComponent<RectMask2D>();
        RectTransform motion;
        if (mask) {
            motion = (RectTransform)content.GetChild(0);
        } else {
            // Keep safe-area layout on the viewport and slide its artwork inside it.
            int childCount = content.childCount;
            motion = RectUnder(content, "Tab content slide");
            motion.pivot = content.pivot;
            motion.anchorMax = Vector2.one;
            motion.offsetMin = motion.offsetMax = Vector2.zero;
            for (int i = 0; i < childCount; i++) content.GetChild(0).SetParent(motion, false);
            mask = content.gameObject.AddComponent<RectMask2D>();
        }
        SlideContent(motion, mask, direction);
    }

    internal static void SlideContent(RectTransform motion, RectMask2D mask, int direction) {
        motion.DOKill();
        mask.enabled = true;
        motion.anchoredPosition = Vector2.right * (Mathf.Sign(direction) * motion.rect.width * .24f);
        motion.DOAnchorPosX(0, ContentDuration).SetEase(Ease.OutCubic).SetUpdate(true)
            .SetLink(mask.gameObject, LinkBehaviour.KillOnDisable)
            .OnKill(() => {
                if (motion) motion.anchoredPosition = Vector2.zero;
                if (mask) mask.enabled = false;
            });
    }

    RawImage Layer(Transform parent, string name, int x, float y, int height) {
        var rect = RectUnder(parent, name);
        var layer = rect.gameObject.AddComponent<RawImage>();
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(CellWidth, height);
        layer.texture = atlas;
        layer.raycastTarget = false;
        return layer;
    }

    static RectTransform Divider(Transform parent, string name) {
        var rect = RectUnder(parent, name);
        var line = rect.gameObject.AddComponent<Image>();
        line.color = DividerColor;
        line.raycastTarget = false;
        return rect;
    }

    static RectTransform RectUnder(Transform parent, string name) {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = rect.sizeDelta = Vector2.zero;
        return rect;
    }

    Rect UV(int x, int y, int width, int height) => new Rect((x + .5f) / atlas.width,
        1 - (y + height - .5f) / atlas.height, (width - 1f) / atlas.width, (height - 1f) / atlas.height);
}
