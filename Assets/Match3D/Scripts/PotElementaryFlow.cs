using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

public partial class Match3DFlow {
    public void ShowPotElementary() {
        if (Match3DRewards.Instance) Match3DRewards.Instance.EnterPotElementary();
    }

    internal void OfferPotElementaryPractice(string reason, Action play) {
        BlocksGameplay = true;
        var dialog = OpenModal("CommonDialog").GetComponent<Match3DCommonDialog>();
        dialog.Configure("小学练习局", reason + "\n练习局通关没有红包。", "返回", "开始练习",
            () => ClosePotElementary(), () => { CloseModal(); play(); });
    }

    internal PotElementaryDialog PresentPotElementary(Func<Transform, PotElementaryDialog> open) {
        CloseModal();
        var view = open(page);
        modal = (RectTransform)view.transform;
        BlocksGameplay = true;
        return view;
    }

    internal void ClosePotElementary() {
        CloseModal();
        if (ScreenName == "game") Home();
    }
}

public sealed partial class Match3DRewards {
    [Serializable] class PotElementaryBody { public string bill, activityId; }

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotFragmentCommunityPreview(string url);
#endif

    public void EnterPotElementary() {
        if (starting) return;
#if UNITY_EDITOR
        StartCoroutine(BeginPotElementary(true, false));
#else
        StartCoroutine(BeginPotElementary(false, true));
#endif
    }

    IEnumerator BeginPotElementary(bool practice, bool checkRewards) {
        var flow = Match3DFlow.Instance;
        int screen = flow.ScreenVersion;
        starting = true;
        try {
            Reply reply = null;
            if (checkRewards) {
                yield return Request("elementary-status", "{}", value => reply = value);
                if (!flow || screen != flow.ScreenVersion) yield break;
                var account = Match3DInvitations.Instance;
                if (reply.ok && account && account.Ready) {
                    string owner = account.State.inviteCode;
                    if (!string.IsNullOrEmpty(reply.elementaryBill)) {
                        OpenPotElementaryReward(reply.elementaryBill, owner, true);
                        yield break;
                    }
                    if (PresentPotVolunteer(reply, owner)) yield break;
                }
            }
            flow.Notice("正在准备小学局…");
            var body = new StartBody {requestId=Guid.NewGuid().ToString("N"),tier="elementary",themeId="daily",practice=practice};
            yield return Request("runs", JsonUtility.ToJson(body), value => reply = value);
            if (!flow || screen != flow.ScreenVersion) yield break;
            if (reply.ok && reply.practiceOffered) {
                string reason = reply.code == "daily_quota_claimed" ? "今天已经获得小学局红包。" :
                    reply.code == "hourly_quota_exhausted" ? "当前时段红包名额已满。" :
                    reply.code == "test_tools" ? "测试道具账号体验练习局。" :
                    reply.code == "practice_only" ? "今天只开放练习局。" : "今天的红包名额已满。";
                flow.OfferPotElementaryPractice(reason, () => { if (!starting) StartCoroutine(BeginPotElementary(true, false)); });
                yield break;
            }
            if (!reply.ok) { flow.Notice(reply.error); yield break; }
            var level = reply.level;
            if (level == null || level.tier != "elementary" || string.IsNullOrEmpty(reply.runId) ||
                !Match3DModelThemes.TryGet(level.modelThemeId, flow.SourceEnvironmentForTheme(0), out var profile) ||
                !level.IsValid(profile.prefabs.Length)) {
                flow.Notice("小学局配置暂不可用，请稍后重试");
                yield break;
            }
            flow.BeginQualified(0, reply.runId, "elementary", reply.ruleVersion, level, reply.testToolsEnabled, 2);
        } finally { starting = false; }
    }

    bool IsPotElementaryOwner(string owner) {
        var account = Match3DInvitations.Instance;
        return account && account.Ready && account.State.inviteCode == owner;
    }

    public void OpenPotElementaryReward(string bill, string owner, bool allowContinue = false) {
        var flow = Match3DFlow.Instance;
        if (!flow || !IsPotElementaryOwner(owner)) return;
        PotElementaryDialog view = null;
        Action continuePlaying = null;
        if (allowContinue) continuePlaying = () => {
            flow.ClosePotElementary();
            if (!starting) StartCoroutine(BeginPotElementary(false, false));
        };
        view = flow.PresentPotElementary(parent => PotElementaryDialog.OpenReward(parent,
            () => StartCoroutine(ClaimPotElementary(bill, owner, view)), flow.ClosePotElementary, continuePlaying));
    }

    IEnumerator ClaimPotElementary(string bill, string owner, PotElementaryDialog view) {
        if (!view || !IsPotElementaryOwner(owner)) yield break;
        view.SetPaymentState(true, "正在确认微信到账…");
        Reply reply = null;
        string body = JsonUtility.ToJson(new PotElementaryBody {bill=bill});
        for (int attempt = 0; attempt < 3; ++attempt) {
            if (attempt > 0) yield return new WaitForSecondsRealtime(2);
            if (!view || !view.gameObject.activeInHierarchy || !IsPotElementaryOwner(owner)) yield break;
            yield return Request("elementary-pay", body, value => reply = value);
            if (!view || !view.gameObject.activeInHierarchy || !IsPotElementaryOwner(owner)) yield break;
            if (!reply.ok || reply.paymentState != "PENDING") break;
        }
        var flow = Match3DFlow.Instance;
        if (!flow) yield break;
        if (reply.ok && reply.paymentState == "SUCCESS") {
            view.SetPaymentState(true, "0.1 元红包已到账");
            yield return new WaitForSecondsRealtime(1);
            yield return Request("elementary-status", "{}", value => reply = value);
            if (!view || !view.gameObject.activeInHierarchy || !IsPotElementaryOwner(owner)) yield break;
            if (!PresentPotVolunteer(reply, owner)) flow.ClosePotElementary();
        } else if (reply.ok && reply.paymentState == "AUTHORIZATION_REQUIRED") {
            flow.ClosePotElementary();
            if (!Match3DMerchantAuthorization.Instance ||
                !Match3DMerchantAuthorization.Instance.PromptForPotReward(() => OpenPotElementaryReward(bill, owner)))
                flow.Notice("请先完成微信收款授权，再从小学局入口领取");
        } else {
            bool review = reply.paymentState == "MANUAL_REVIEW" || reply.paymentState == "FAIL" || reply.paymentState == "CANCELLED";
            view.SetPaymentState(false, review ? "红包待核对，可联系客服查询" : "暂未确认到账，稍后可查询原单");
        }
    }

    bool PresentPotVolunteer(Reply reply, string owner) {
        var flow = Match3DFlow.Instance;
        if (!reply.ok || string.IsNullOrEmpty(reply.activityId) || !Uri.TryCreate(reply.qrUrl, UriKind.Absolute, out var qr) ||
            qr.Scheme != Uri.UriSchemeHttps || !IsPotElementaryOwner(owner)) return false;
        PotElementaryDialog view = null;
        Action dismiss = () => { flow.ClosePotElementary(); StartCoroutine(MarkPotVolunteerSeen(reply.activityId, owner)); };
        view = flow.PresentPotElementary(parent => PotElementaryDialog.OpenInvitation(parent,
            () => StartCoroutine(OpenPotVolunteerQr(qr.AbsoluteUri, reply.activityId, owner, view)), dismiss));
        return true;
    }

    IEnumerator MarkPotVolunteerSeen(string activityId, string owner) {
        if (IsPotElementaryOwner(owner))
            yield return Request("elementary-volunteer-seen", JsonUtility.ToJson(new PotElementaryBody {activityId=activityId}), _ => {});
    }

    IEnumerator OpenPotVolunteerQr(string url, string activityId, string owner, PotElementaryDialog view) {
        var flow = Match3DFlow.Instance;
        view.SetPaymentState(true, "正在加载二维码…");
        using (var request = UnityWebRequestTexture.GetTexture(url)) {
            request.timeout = 10;
            yield return request.SendWebRequest();
            if (!view || !view.gameObject.activeInHierarchy || !IsPotElementaryOwner(owner)) yield break;
            if (request.result != UnityWebRequest.Result.Success) {
                view.SetPaymentState(false, "二维码加载失败，请稍后重试");
                yield break;
            }
            var texture = DownloadHandlerTexture.GetContent(request);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f,.5f));
            Action enlarge = null;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
            enlarge = () => PotFragmentCommunityPreview(url);
#endif
            var group = flow.PresentPotElementary(parent => PotElementaryDialog.OpenGroup(parent,sprite,enlarge,flow.ClosePotElementary));
            group.OwnQr(sprite,texture);
            StartCoroutine(MarkPotVolunteerSeen(activityId,owner));
        }
    }
}
