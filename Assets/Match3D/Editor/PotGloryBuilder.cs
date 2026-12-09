using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class PotGloryBuilder {
    const string Root = "Assets/Match3D/Resources/Match3D/";

    static RectTransform Rect(Transform parent, string name) {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    static Text Label(RectTransform rect, string value, int size) {
        var label = rect.gameObject.AddComponent<Text>();
        label.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/DefaultChinese.otf");
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(228, 245, 255, 255);
        label.raycastTarget = false;
        label.text = value;
        return label;
    }

    static Button Link(Transform parent, string name, string caption) {
        var rect = Rect(parent, name);
        rect.sizeDelta = new Vector2(230, 64);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(23, 88, 140, 255);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var label = Rect(rect, "Label");
        Stretch(label, Vector2.zero, Vector2.zero);
        Label(label, caption, 26);
        return button;
    }

    static void ExchangeArt(RectTransform rect, Texture2D texture, ArtFrame frame) {
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        image.uvRect = new Rect((frame.x + .5f) / texture.width, 1 - (frame.y + frame.h - .5f) / texture.height,
            (frame.w - 1f) / texture.width, (frame.h - 1f) / texture.height);
    }

    [Serializable] sealed class ArtLayout { public ArtFrame[] frames; }
    [Serializable] sealed class ArtFrame { public string name; public int x, y, w, h; }

    [MenuItem("Pot/UI/Build Glory")]
    public static void Build() {
        var root = Rect(null, "PotGlory");
        root.sizeDelta = new Vector2(720, 1280);
        try {
            root.gameObject.AddComponent<Image>().color = new Color32(11, 42, 77, 255);
            root.gameObject.AddComponent<Match3DUIView>().bindings = new Match3DUIView.Binding[0];
            var view = root.gameObject.AddComponent<PotGloryView>();

            view.safeContent = Rect(root, "Safe content");
            Stretch(view.safeContent, Vector2.zero, Vector2.zero);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "PotExchangeArt.png");
            var layout = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "PotExchangeArt.json");
            var frames = JsonUtility.FromJson<ArtLayout>(layout.text).frames;
            var headerFrame = frames.Single(frame => frame.name == "Header");
            var dividerFrame = frames.Single(frame => frame.name == "Divider");
            var head = view.header = Rect(view.safeContent, "Header");
            view.headerRatio = (float)headerFrame.h / headerFrame.w;
            head.anchorMin = new Vector2(0, 1);
            head.anchorMax = Vector2.one;
            head.offsetMin = new Vector2(0, -headerFrame.h);
            head.offsetMax = Vector2.zero;
            ExchangeArt(head, atlas, headerFrame);
            var rule = Rect(head, "Header edge");
            rule.anchorMin = Vector2.zero;
            rule.anchorMax = new Vector2(1, (float)dividerFrame.h / headerFrame.h);
            rule.offsetMin = Vector2.zero;
            rule.offsetMax = Vector2.zero;
            ExchangeArt(rule, atlas, dividerFrame);

            var viewport = Rect(view.safeContent, "List viewport");
            Stretch(viewport, Vector2.zero, new Vector2(0, -headerFrame.h));
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Certificates");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            view.content = content;
            view.scroll = viewport.gameObject.AddComponent<ScrollRect>();
            view.scroll.viewport = viewport;
            view.scroll.content = content;
            view.scroll.horizontal = false;
            view.scroll.movementType = ScrollRect.MovementType.Clamped;
            view.scroll.scrollSensitivity = 46;

            var status = Rect(viewport, "Status");
            status.anchorMin = new Vector2(.06f, .5f);
            status.anchorMax = new Vector2(.94f, .5f);
            status.offsetMin = new Vector2(0, -12);
            status.offsetMax = new Vector2(0, 105);
            view.status = Label(status, "", 28);
            view.more = Link(content, "Page action", "加载更多");
            var more = (RectTransform)view.more.transform;
            more.anchorMin = more.anchorMax = new Vector2(.5f, 1);
            view.more.gameObject.SetActive(false);
            view.retry = Link(viewport, "Retry", "点击重试");
            ((RectTransform)view.retry.transform).anchoredPosition = new Vector2(0, -58);
            view.retry.gameObject.SetActive(false);

            var row = Rect(root, "Certificate template");
            view.rowTemplate = row.gameObject.AddComponent<PotGloryRow>();
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            view.rowTemplate.certificate = row.gameObject.AddComponent<Button>();
            view.rowTemplate.certificate.targetGraphic = hit;
            view.rowTemplate.certificate.transition = Selectable.Transition.None;
            var badge = Rect(row, "New badge");
            badge.anchorMin = badge.anchorMax = Vector2.one;
            badge.pivot = Vector2.one;
            badge.anchoredPosition = new Vector2(-6, -6);
            badge.sizeDelta = new Vector2(120, 60);
            var badgeImage = badge.gameObject.AddComponent<Image>();
            badgeImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "PotGlorySkin/pot-new.png");
            badgeImage.preserveAspect = true;
            badgeImage.raycastTarget = false;
            view.rowTemplate.badge = badge.gameObject;
            row.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Root + "UI/PotGlory.prefab");
        } finally {
            UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
    }
}
