using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Match3DCommonDialog))]
public sealed class PotElementaryDialog : MonoBehaviour {
    [SerializeField] Image illustration;
    [SerializeField] Text amount;
    [SerializeField] Sprite invitationIcon;

    Sprite ownedQr;
    Texture2D ownedTexture;
    internal void OwnQr(Sprite sprite, Texture2D texture) { ownedQr=sprite;ownedTexture=texture; }
    void OnDestroy() {
        if(ownedQr)Destroy(ownedQr);
        if(ownedTexture)Destroy(ownedTexture);
    }

    Match3DCommonDialog Dialog => GetComponent<Match3DCommonDialog>();

    public static PotElementaryDialog OpenReward(Transform parent, Action claim, Action dismiss, Action continuePlaying = null) {
        var view = Open(parent);
        if (continuePlaying != null) {
            view.Dialog.left.gameObject.SetActive(true);
            view.Dialog.leftLabel.text = "先去挑战";
        }
        view.Bind(claim, dismiss, continuePlaying);
        return view;
    }

    public static PotElementaryDialog OpenInvitation(Transform parent, Action learn, Action dismiss) {
        var view = Open(parent);
        view.SetContent("招募志愿者", "分享你的小学毕业故事\n晒通关截图、写几句心得，\n或拍一段短视频，记录毕业时刻。",
            view.invitationIcon, "了解一下");
        view.illustration.rectTransform.sizeDelta = new Vector2(96, 76);
        view.Dialog.body.GetComponentInParent<ScrollRect>().GetComponent<RectTransform>()
            .anchoredPosition = new Vector2(0, -13);
        view.Dialog.left.gameObject.SetActive(true);
        view.Bind(learn, dismiss);
        return view;
    }

    public static PotElementaryDialog OpenGroup(Transform parent, Sprite qrCode, Action enlarge, Action dismiss) {
        var view = Open(parent);
        string instructions = !qrCode ? "群二维码暂不可用" : enlarge==null ? "扫码入群，查看发文任务和活动说明。" : "点击放大二维码，扫码入群\n查看发文任务和活动说明。";
        view.SetContent("加入志愿者群", instructions, qrCode, "我知道了");
        view.illustration.rectTransform.sizeDelta = new Vector2(220, 220);
        var imageButton = view.illustration.GetComponent<Button>();
        imageButton.interactable = qrCode && enlarge != null;
        if (imageButton.interactable) Match3DUIView.AddClickListener(imageButton, enlarge);
        view.Bind(dismiss, dismiss);
        return view;
    }

    public void SetPaymentState(bool busy, string message) {
        Dialog.SetBusy(busy);
        Dialog.status.text = message ?? "";
        if (Dialog.leftLabel.text == "先去挑战") Dialog.left.gameObject.SetActive(string.IsNullOrEmpty(message));
    }

    static PotElementaryDialog Open(Transform parent) {
        var view = Match3DUIView.Load("PotElementaryDialog", parent).GetComponent<PotElementaryDialog>();
        Match3DModalMotion.Play(view.gameObject);
        return view;
    }

    void SetContent(string title, string body, Sprite icon, string confirmText) {
        Dialog.title.text = title;
        Dialog.body.text = body;
        Dialog.rightLabel.text = confirmText;
        Dialog.right.image.sprite = Dialog.left.image.sprite;
        var stroke = Dialog.rightLabel.GetComponent<Match3DTextStroke>();
        if (stroke) stroke.color = new Color32(0, 106, 190, 255);
        illustration.sprite = icon;
        illustration.enabled = icon;
        amount.gameObject.SetActive(false);
    }

    void Bind(Action confirm, Action dismiss, Action secondary = null) {
        Match3DUIView.AddClickListener(Dialog.right, () => confirm?.Invoke());
        Match3DUIView.AddClickListener(Dialog.close, () => dismiss?.Invoke());
        Match3DUIView.AddClickListener(Dialog.left, () => (secondary ?? dismiss)?.Invoke());
    }
}
