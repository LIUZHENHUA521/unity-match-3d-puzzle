using System;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
using System.Runtime.InteropServices;
#endif
using UnityEngine;
using UnityEngine.UI;

public sealed class PotPlayerCommunityView : MonoBehaviour {
    const float PanelHeight = 796;
    const float VerticalMargin = 41;
    const float CloseHitSize = 88;
    static readonly Color Ink = new Color32(36, 86, 132, 255);
    Texture2D qrTexture;
    TextAsset qrFile;
    RectTransform zoom;
    CanvasGroup panelGroup;

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern int PotPreviewPlayerCommunityQr(string target, string base64);
#endif

    public static RectTransform Open(Transform parent, Action close) {
        var root = PotMasterReplayView.Rect(parent, "Pot Player Community Dialog", 0, 0, 0, 0);
        Stretch(root);
        root.name += " " + root.GetInstanceID();
        root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .64f);
        var view = root.gameObject.AddComponent<PotPlayerCommunityView>();
        view.Build(close);
        Match3DModalMotion.Play(root.gameObject);
        return root;
    }

    void Build(Action close) {
        qrFile = Resources.Load<TextAsset>("Match3D/PotPlayerCommunityQr");
        if (qrFile) {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (ImageConversion.LoadImage(texture, qrFile.bytes, true)) {
                texture.wrapMode = TextureWrapMode.Clamp;
                qrTexture = texture;
            } else {
                Destroy(texture);
            }
        }

        var layout = CenteredLayout(transform, "Community Layout", 720, PanelHeight + 2 * VerticalMargin);
        Fit(transform, layout);
        const float titleCenterY = 67;
        const float titleHeight = 74;
        const float ribbonTop = 28;
        const float closeTop = titleCenterY - CloseHitSize / 2;
        const float backgroundTop = titleCenterY - 4;
        const float closeCenterInset = 15;
        const float panelWidth = 626;
        var panel = PotMasterReplayView.Rect(layout, "Panel", 47, VerticalMargin, panelWidth, PanelHeight);
        var panelArt = Art(panel, "Background", "PotClubRewardsSkin/pot-panel", 0, backgroundTop, panelWidth, PanelHeight - backgroundTop);
        panelArt.type = Image.Type.Sliced;
        panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        var ribbon = Art(panel, "Title Ribbon", "ToolTextSkinPS/title-ribbon", 75, ribbonTop, 476, 111);
        var title = Label(ribbon.transform, "Title", "玩家社区", 0, titleCenterY - ribbonTop - titleHeight / 2, 476, titleHeight, 47, Color.white);
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(16, 87, 163, 255);
        outline.effectDistance = new Vector2(1.5f, -2);
        AddClose(panel, panelWidth - closeCenterInset - CloseHitSize / 2, closeTop, close);
        Label(panel, "Description", "一起聊通关技巧、晒回放、看活动通知", 27, 162, 572, 46, 27, Ink);

        var frame = Qr(panel, 147, 220, 332, 14);
        if (qrTexture) {
            Click(frame, OpenQr);
            Label(panel, "Scan Hint", "点击二维码后，扫码加入", 20, 561, 586, 43, 29, Ink);
        } else {
            Label(frame.transform, "Unavailable", "群二维码暂不可用", 0, 0, 332, 332, 28, Ink);
        }

        var reward = Art(panel, "Join Reward", "ProfileSkinPS/image_BlueWhite_cube", 43, 625, 540, 128);
        reward.type = Image.Type.Sliced;
        var packet = PotExchangeView.Art(reward.transform, "SmallPacket", 20, 32);
        packet.rectTransform.sizeDelta = new Vector2(47, 58);
        var heading = Label(reward.transform, "Reward Title", "入群礼 <color=#A14D12>+10 碎片</color>", 83, 12, 440, 45, 30, Ink);
        heading.supportRichText = true;
        heading.alignment = TextAnchor.MiddleLeft;
        heading.verticalOverflow = VerticalWrapMode.Overflow;
        var details = Label(reward.transform, "Reward Instructions", "进群后，从欢迎语里的领奖码回到游戏领取。", 83, 57, 426, 64, 24, Ink);
        details.fontStyle = FontStyle.Normal;
        details.alignment = TextAnchor.UpperLeft;
        details.verticalOverflow = VerticalWrapMode.Overflow;
    }

    void OpenQr() {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        if (PotPreviewPlayerCommunityQr(gameObject.name, Convert.ToBase64String(qrFile.bytes)) != 0) return;
#endif
        ShowLargeQr();
    }

    [UnityEngine.Scripting.Preserve]
    public void OnPotCommunityPreviewFailed(string unused) {
        if (isActiveAndEnabled) ShowLargeQr();
    }

    void ShowLargeQr() {
        if (zoom) return;
        zoom = PotMasterReplayView.Rect(transform, "Large Community Qr", 0, 0, 0, 0);
        Stretch(zoom);
        zoom.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .84f);
        var layout = CenteredLayout(zoom, "Large Qr Layout", 720, 758);
        Fit(zoom, layout);
        Qr(layout, 78, 96, 564, 18);
        AddClose(layout, 575, 8, CloseLargeQr);
        Label(layout, "Scan Hint", "扫码加入玩家群", 78, 679, 564, 46, 30, Color.white);
        panelGroup.interactable = false;
    }

    void CloseLargeQr() {
        if (!zoom) return;
        zoom.gameObject.SetActive(false);
        Destroy(zoom.gameObject);
        zoom = null;
        panelGroup.interactable = true;
    }

    Image Qr(Transform parent, float x, float y, float size, float padding) {
        var frame = PotMasterReplayView.Rect(parent, "Group Qr", x, y, size, size).gameObject.AddComponent<Image>();
        frame.raycastTarget = false;
        if (qrTexture) {
            float width = size - 2 * padding;
            float height = width * qrTexture.height / qrTexture.width;
            var qr = PotMasterReplayView.Rect(frame.transform, "Qr Image", padding, (size - height) / 2, width, height);
            var image = qr.gameObject.AddComponent<RawImage>();
            image.texture = qrTexture;
            image.raycastTarget = false;
        }
        return frame;
    }

    static void AddClose(Transform parent, float x, float y, Action close) {
        var hit = PotMasterReplayView.Rect(parent, "Close", x, y, CloseHitSize, CloseHitSize).gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Art(hit.transform, "Close Art", "PotGlorySkin/pot-close", 6, 6, 76, 76);
        Click(hit, close);
    }

    static void Click(Image graphic, Action action) {
        graphic.raycastTarget = true;
        var button = graphic.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Match3DUIView.AddClickListener(button, action);
    }

    static Image Art(Transform parent, string name, string asset, float x, float y, float width, float height) {
        var image = PotMasterReplayView.Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("Match3D/" + asset);
        image.raycastTarget = false;
        return image;
    }

    static Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size, Color color) {
        var label = PotMasterReplayView.Label(parent, name, value, x, y, width, height, size);
        label.color = color;
        label.alignByGeometry = true;
        return label;
    }

    static RectTransform CenteredLayout(Transform parent, string name, float width, float height) {
        var layout = PotMasterReplayView.Rect(parent, name, 0, 0, width, height);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        return layout;
    }

    static void Fit(Transform root, RectTransform layout) {
        var fitter = root.gameObject.AddComponent<Match3DUIFitContent>();
        fitter.content = layout;
        fitter.Fit();
    }

    static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void OnDestroy() {
        if (qrTexture) Destroy(qrTexture);
    }
}
