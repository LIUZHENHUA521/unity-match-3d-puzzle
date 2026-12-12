using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class Match3DCommonDialog : MonoBehaviour {
    public Text title, body, leftLabel, rightLabel, status;
    public Button left, right, close;

    [SerializeField] RectTransform panel;
    [SerializeField] ScrollRect bodyScroll;
    internal RectTransform Panel => panel;

    Action cancel, confirm;
    bool configured;
    string displayedStatus;
    float bodyHeaderHeight, minimumBodyHeight;

    public void Configure(string heading, string content, string leftText, string rightText,
        Action onCancel, Action onConfirm, bool richText = false, float headerHeight = 0, float minBodyHeight = 42) {
        title.text = heading;
        body.supportRichText = richText;
        body.text = content;
        leftLabel.text = leftText;
        rightLabel.text = rightText;
        cancel = onCancel;
        confirm = onConfirm;
        bodyHeaderHeight = headerHeight;
        minimumBodyHeight = minBodyHeight;

        bool hasSecondaryAction = !string.IsNullOrEmpty(leftText);
        left.gameObject.SetActive(hasSecondaryAction);
        var primaryAction = (RectTransform)right.transform;
        primaryAction.anchoredPosition = new Vector2(hasSecondaryAction ? 131 : 0, primaryAction.anchoredPosition.y);

        if (!configured) {
            Match3DUIView.AddClickListener(left, () => cancel?.Invoke());
            Match3DUIView.AddClickListener(close, () => cancel?.Invoke());
            Match3DUIView.AddClickListener(right, () => confirm?.Invoke());
            configured = true;
        }

        RefreshLayout();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bodyScroll.viewport);
        bodyScroll.verticalNormalizedPosition = 1;
    }

    void LateUpdate() {
        if (configured && displayedStatus != status.text) RefreshLayout();
    }

    void RefreshLayout() {
        float bodyTop = 112 + bodyHeaderHeight;
        const float bottomPadding = 31;
        const float actionGap = 22;
        displayedStatus = status.text;
        float statusGap = string.IsNullOrEmpty(displayedStatus) ? 0 : 12;
        float statusHeight = statusGap == 0 ? 0 : Mathf.Ceil(status.preferredHeight);
        float viewportHeight = Mathf.Clamp(Mathf.Ceil(body.preferredHeight), minimumBodyHeight, 420);
        float actionHeight = ((RectTransform)right.transform).rect.height;
        float height = bodyTop + viewportHeight + statusGap + statusHeight + actionGap + actionHeight + bottomPadding;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        float top = height / 2;
        SetY(title.rectTransform, top - 67);
        SetY((RectTransform)close.transform, top - 14);
        bodyScroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewportHeight);
        SetY(bodyScroll.viewport, top - bodyTop - viewportHeight / 2);

        status.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, statusHeight);
        SetY(status.rectTransform, top - bodyTop - viewportHeight - statusGap - statusHeight / 2);
        float actionY = -top + bottomPadding + actionHeight / 2;
        SetY((RectTransform)left.transform, actionY);
        SetY((RectTransform)right.transform, actionY);
    }

    static void SetY(RectTransform rect, float y) {
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
    }

    public void SetBusy(bool value) {
        left.interactable = right.interactable = close.interactable = !value;
        status.text = value ? "正在领取，请稍候…" : "";
    }
}
