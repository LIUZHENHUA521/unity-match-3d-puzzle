using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotElementaryDialog : MonoBehaviour {
    [SerializeField] Text title, body, amount, status, primaryLabel, secondaryLabel;
    [SerializeField] Button primary, secondary, close, illustrationButton;
    [SerializeField] RectTransform bodyFrame;
    [SerializeField] Image illustration;
    [SerializeField] Sprite blueButton;

    Sprite ownedQr;
    Texture2D ownedTexture;
    bool hasSecondary;

    internal void OwnQr(Sprite sprite, Texture2D texture) {
        ownedQr = sprite;
        ownedTexture = texture;
    }

    void OnDestroy() {
        if (ownedQr) Destroy(ownedQr);
        if (ownedTexture) Destroy(ownedTexture);
    }

    public static PotElementaryDialog OpenPractice(Transform parent, string reason, Action play, Action dismiss) {
        var view = Open(parent);
        view.SetContent("小学练习局", reason + "\n练习局通关没有红包。", null, "开始练习");
        view.bodyFrame.anchoredPosition = new Vector2(0, 30);
        view.ShowSecondary("返回");
        view.Bind(play, dismiss);
        return view;
    }

    public static PotElementaryDialog OpenInvitation(Transform parent, Action learn, Action dismiss) {
        var view = Open(parent);
        view.SetContent("招募志愿者",
            "<size=30>分享通关截图、心得或短视频</size>\n<size=18> </size>\n" +
            "<size=38><color=#164F82>每满 1 万浏览量</color></size>\n" +
            "<size=38><color=#164F82>可兑换 <color=#9C4314>10 元</color>，上不封顶</color></size>",
            null, "了解一下");
        view.illustration.gameObject.SetActive(false);
        view.body.supportRichText = true;
        view.bodyFrame.anchoredPosition = new Vector2(0, 80);
        view.bodyFrame.sizeDelta = new Vector2(510, 194);
        view.bodyFrame.GetComponent<ScrollRect>().vertical = false;
        var buttonRect = view.primary.image.rectTransform;
        buttonRect.anchoredPosition = new Vector2(0, -153);
        buttonRect.sizeDelta = new Vector2(320, 164);
        view.primaryLabel.rectTransform.sizeDelta = new Vector2(250, 75);
        view.primaryLabel.fontSize = 44;
        view.Bind(learn, dismiss);
        return view;
    }

    public static PotElementaryDialog OpenGroup(Transform parent, Sprite qrCode, Action enlarge, Action dismiss) {
        var view = Open(parent);
        string instructions = !qrCode ? "群二维码暂不可用" : enlarge == null ? "扫码入群，查看发文任务和活动说明。" :
            "点击放大二维码，扫码入群\n查看发文任务和活动说明。";
        view.SetContent("加入志愿者群", instructions, qrCode, "我知道了");
        view.illustration.rectTransform.sizeDelta = new Vector2(220, 220);
        view.illustrationButton.interactable = qrCode && enlarge != null;
        if (view.illustrationButton.interactable)
            Match3DUIView.AddClickListener(view.illustrationButton, enlarge);
        view.Bind(dismiss, dismiss);
        return view;
    }

    public void SetBusy(bool busy, string message) {
        primary.interactable = secondary.interactable = close.interactable = !busy;
        status.text = message ?? "";
        if (hasSecondary) secondary.gameObject.SetActive(string.IsNullOrEmpty(message));
    }

    static PotElementaryDialog Open(Transform parent) {
        var view = Match3DUIView.Load("PotElementaryDialog", parent).GetComponent<PotElementaryDialog>();
        Match3DModalMotion.Play(view.gameObject);
        return view;
    }

    void SetContent(string heading, string content, Sprite icon, string confirmText) {
        title.text = heading;
        body.text = content;
        primaryLabel.text = confirmText;
        primary.image.sprite = blueButton;
        var stroke = primaryLabel.GetComponent<Match3DTextStroke>();
        if (stroke) stroke.color = new Color32(0, 106, 190, 255);
        illustration.sprite = icon;
        illustration.enabled = icon;
        amount.gameObject.SetActive(false);
    }

    void ShowSecondary(string label) {
        hasSecondary = true;
        secondaryLabel.text = label;
        secondary.gameObject.SetActive(true);
    }

    void Bind(Action confirm, Action dismiss) {
        Match3DUIView.AddClickListener(primary, () => confirm?.Invoke());
        Match3DUIView.AddClickListener(close, () => dismiss?.Invoke());
        Match3DUIView.AddClickListener(secondary, () => dismiss?.Invoke());
    }
}
