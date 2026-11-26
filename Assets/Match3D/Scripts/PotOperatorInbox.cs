using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The WeChat benefits button handles both gestures on the same pointer.
public sealed class PotOperatorInbox : Button {
    const float HoldSeconds = 0.8f;
    int? pointerId;
    float startedAt;
    bool consumed;


#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")]
    static extern void PotOperatorPanelOpen(string endpoint, string token);
    [DllImport("__Internal")]
    static extern int PotOperatorScreenshotEntry();

    public static bool UseScreenshotEntry() => PotOperatorScreenshotEntry() == 1;

    public static void OpenInbox() {
        var service = Match3DInvitations.Instance;
        if (service && service.Ready) PotOperatorPanelOpen(service.OperatorEndpoint, service.RecordToken);
        else Match3DFlow.Instance.ShowHomeFeatureNotice("游戏登录中，请稍后再试。");
    }
#endif

    public override void OnPointerDown(PointerEventData pointer) {
        base.OnPointerDown(pointer);
        if (pointerId.HasValue || pointer.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
        pointerId = pointer.pointerId;
        startedAt = Time.realtimeSinceStartup;
        consumed = false;
    }

    void Update() {
        if (pointerId.HasValue) TryOpen();
    }

    void TryOpen() {
        if (consumed || !IsInteractable() || Time.realtimeSinceStartup - startedAt < HoldSeconds) return;
        consumed = true;
        Match3DFlow.Instance.HomeClick();
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        OpenInbox();
#endif
    }

    public override void OnPointerUp(PointerEventData pointer) {
        if (pointerId == pointer.pointerId) {
            if (Inside(pointer)) TryOpen();
            pointerId = null;
        }
        base.OnPointerUp(pointer);
    }

    public override void OnPointerClick(PointerEventData pointer) {
        if (!consumed) base.OnPointerClick(pointer);
    }

    bool Inside(PointerEventData pointer) {
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, pointer.position, pointer.pressEventCamera);
    }

    public override void OnPointerExit(PointerEventData pointer) {
        if (pointerId == pointer.pointerId && !Inside(pointer)) CancelHold();
        base.OnPointerExit(pointer);
    }

    protected override void OnDisable() {
        CancelHold();
        base.OnDisable();
    }

    void OnApplicationFocus(bool focused) { if (!focused) CancelHold(); }
    void OnApplicationPause(bool paused) { if (paused) CancelHold(); }

    void CancelHold() {
        if (pointerId.HasValue) consumed = true;
        pointerId = null;
    }
}
