using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

public partial class Match3DFlow {
    Match3DRewardPopup potElementaryReward;
    bool PotElementaryRewardShowing => potElementaryReward && potElementaryReward.gameObject.activeInHierarchy;

    public void ShowPotElementary() {
        if (Match3DRewards.Instance) Match3DRewards.Instance.EnterPotElementary();
    }

    internal void OfferPotRace(Action<Match3DCommonDialog> play) {
        if (tips) tips.Hide();
        BlocksGameplay = true;
        var dialog = OpenModal("CommonDialog").GetComponent<Match3DCommonDialog>();
        dialog.body.alignment = TextAnchor.UpperCenter;
        dialog.Configure("小学局奖学金挑战",
            "0.1 元奖学金每小时分批放出。\n先通关先得，开局不保留名额。\n名额领完后，通关只得奖状。",
            "返回", "开始挑战", ClosePotElementary, () => play(dialog), minBodyHeight: 144);
    }

    internal void OfferPotPractice(string tier, string code, Action<Match3DCommonDialog> play) {
        string school = tier == "elementary" ? "小学" : tier == "elite" ? "清北" : "本科";
        string reason = code == "hourly_quota_exhausted" ? "当前时段奖学金名额已满。" :
            code == "test_tools" ? "测试道具账号体验练习局。" :
            code == "practice_only" ? "今天只开放练习局。" : "今天的奖学金名额已满。";
        if (tips) tips.Hide();
        BlocksGameplay = true;
        var dialog = OpenModal("CommonDialog").GetComponent<Match3DCommonDialog>();
        dialog.body.alignment = TextAnchor.UpperCenter;
        string rule = tier == "elementary" ? "练习局通关没有奖学金。" : "练习通关也算今日毕业，没有奖学金。";
        dialog.Configure(school + "练习局", reason + "\n" + rule, "返回", "开始练习",
            ClosePotElementary, () => play(dialog), minBodyHeight: 96);
    }

    internal PotElementaryDialog PresentPotElementary(Func<Transform, PotElementaryDialog> open) {
        CloseModal();
        var view = open(page);
        modal = (RectTransform)view.transform;
        BlocksGameplay = true;
        return view;
    }

    internal void PresentPotElementaryReward(Action<Match3DRewardPopup> claim, Action dismiss) {
        if (PotElementaryRewardShowing) return;
        Match3DUIView panel;
        if (PotCertificateShowing && modal == potCertificate.transform) {
            potCertificate.actions.gameObject.SetActive(false);
            panel = Match3DUIView.Load("RewardReceived", modal);
            Match3DModalMotion.Play(panel.gameObject);
        } else {
            panel = OpenModal("RewardReceived");
        }
        var reward = panel.GetComponent<Match3DRewardPopup>();
        potElementaryReward = reward;
        BlocksGameplay = true;
        reward.ConfigurePotElementary(() => claim(reward), dismiss);
        PotPlayReceivedRewardSound();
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

    public void EnterPotElementary(Action openReplay = null) {
        if (starting) return;
#if UNITY_EDITOR
        StartCoroutine(BeginPotElementary(true, openReplay != null, openReplay));
#else
        StartCoroutine(BeginPotElementary(false, true, openReplay));
#endif
    }

    IEnumerator BeginPotElementary(bool practice, bool checkRewards, Action openReplay = null, bool confirmed = false) {
        var flow = Match3DFlow.Instance;
        int screen = flow.ScreenVersion;
        string ownerBeforeStatus = PotMasterReplayAccess.Account();
        starting = true;
        try {
            Reply reply = null;
            if (checkRewards) {
                yield return Request("elementary-status", "{}", value => reply = value);
                if (!flow || screen != flow.ScreenVersion ||
                    (ownerBeforeStatus != null && ownerBeforeStatus != PotMasterReplayAccess.Account())) yield break;
                var account = Match3DInvitations.Instance;
                if (reply.ok && account && account.Ready) {
                    string owner = account.State.inviteCode;
                    if (!string.IsNullOrEmpty(reply.elementaryBill)) {
                        if (openReplay != null) OpenPotElementaryReward(reply.elementaryBill, owner, openReplay);
                        else if (PotHomeReplayState.WonToday("elementary")) OpenPotElementaryReward(reply.elementaryBill, owner);
                        else OpenPotElementaryReward(reply.elementaryBill, owner, () => {
                            if (!starting) StartCoroutine(BeginPotElementary(practice, false));
                        });
                        yield break;
                    }
                    if (openReplay == null && PresentPotVolunteer(reply, owner)) yield break;
                }
            }
            if (openReplay != null) { openReplay(); yield break; }
            if (PotHomeReplayState.WonToday("elementary")) {
                flow.Notice("今日已毕业，可回首页查看回放");
                yield break;
            }
            string date = Match3DFlow.Today;
            string runOwner = PotMasterReplayAccess.Account();
            if (checkRewards) flow.Notice("正在准备小学局…");
            var body = new StartBody {requestId=Guid.NewGuid().ToString("N"),tier="elementary",themeId="daily",practice=practice,
                potRace=practice ? null : confirmed ? "confirm" : "preview"};
            yield return Request("runs", JsonUtility.ToJson(body), value => reply = value);
            if (!flow || screen != flow.ScreenVersion ||
                (runOwner != null && runOwner != PotMasterReplayAccess.Account())) yield break;
            if (reply.code == "daily_quota_claimed") {
                PotHomeReplayState.MarkGraduated(PotMasterReplayAccess.Account(), date, "elementary");
                flow.Notice("今日已毕业，可回首页查看回放");
                yield break;
            }
            if (PotHomeReplayState.WonToday("elementary")) {
                flow.Notice("今日已毕业，可回首页查看回放");
                yield break;
            }
            if (!practice && !confirmed && reply.ok && reply.potRaceOffered) {
                string owner = PotMasterReplayAccess.Account();
                flow.OfferPotRace(dialog => {
                    if (starting) return;
                    if (owner != PotMasterReplayAccess.Account()) {
                        flow.ClosePotElementary();
                        flow.Notice("账号已变化，请重新挑战");
                        return;
                    }
                    StartCoroutine(StartPotPractice(dialog, BeginPotElementary(false, false, confirmed: true), "正在准备挑战…"));
                });
                yield break;
            }
            if (!practice && reply.ok && reply.practiceOffered) {
                OfferPotPractice("elementary", reply.code, () => BeginPotElementary(true, false));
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
            flow.BeginQualified(0, reply.runId, "elementary", reply.ruleVersion, level, reply.testToolsEnabled, 2, practice || reply.elementaryMode == "practice");
        } finally { starting = false; }
    }

    bool IsPotElementaryOwner(string owner) {
        var account = Match3DInvitations.Instance;
        return account && account.Ready && account.State.inviteCode == owner;
    }

    public void OpenPotElementaryReward(string bill, string owner, Action onDismiss = null) {
        var flow = Match3DFlow.Instance;
        if (!flow || !IsPotElementaryOwner(owner)) return;
        flow.PresentPotElementaryReward(view => StartCoroutine(ClaimPotElementary(bill, owner, view)), () => {
            flow.ClosePotElementary();
            onDismiss?.Invoke();
        });
    }

    IEnumerator ClaimPotElementary(string bill, string owner, Match3DRewardPopup view) {
        if (!view || !IsPotElementaryOwner(owner)) yield break;
        view.SetPotElementaryBusy(true, "正在确认微信到账…");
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
            view.SetPotElementaryBusy(true, "0.1 元奖学金已到账");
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
            view.SetPotElementaryBusy(false, review ? "奖学金待核对，可联系客服查询" : "暂未确认到账，稍后可查询原单");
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
        view.SetBusy(true, "正在加载二维码…");
        using (var request = UnityWebRequestTexture.GetTexture(url)) {
            request.timeout = 10;
            yield return request.SendWebRequest();
            if (!view || !view.gameObject.activeInHierarchy || !IsPotElementaryOwner(owner)) yield break;
            if (request.result != UnityWebRequest.Result.Success) {
                view.SetBusy(false, "二维码加载失败，请稍后重试");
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
