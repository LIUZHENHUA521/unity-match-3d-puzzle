using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The WeChat benefits button handles both gestures on the same pointer.
public sealed class PotOperatorInbox : Button {
    const float HoldSeconds = 0.8f;
    Coroutine hold;
    PointerEventData tracked;

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")]
    static extern void PotOperatorPanelOpen(string endpoint, string token);
#endif

    public override void OnPointerDown(PointerEventData pointer) {
        base.OnPointerDown(pointer);
        if (tracked != null || pointer.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
        tracked = pointer;
        hold = StartCoroutine(OpenAfterHold(pointer));
    }

    IEnumerator OpenAfterHold(PointerEventData pointer) {
        yield return new WaitForSecondsRealtime(HoldSeconds);
        hold = null;
        if (!IsInteractable() || !pointer.eligibleForClick) yield break;
        pointer.eligibleForClick = false;
        Match3DFlow.Instance.HomeClick();
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        var service = Match3DInvitations.Instance;
        if (service && service.Ready) PotOperatorPanelOpen(service.OperatorEndpoint, service.RecordToken);
        else Match3DFlow.Instance.ShowHomeFeatureNotice("游戏登录中，请稍后再长按微信奖励。");
#endif
    }

    public override void OnPointerUp(PointerEventData pointer) {
        if (pointer == tracked) StopTracking();
        base.OnPointerUp(pointer);
    }

    public override void OnPointerExit(PointerEventData pointer) {
        if (pointer == tracked) StopTracking();
        base.OnPointerExit(pointer);
    }

    protected override void OnDisable() {
        StopTracking();
        base.OnDisable();
    }

    void OnApplicationFocus(bool focused) {
        if (!focused) StopTracking();
    }

    void StopTracking() {
        if (hold != null) StopCoroutine(hold);
        hold = null;
        tracked = null;
    }
}
