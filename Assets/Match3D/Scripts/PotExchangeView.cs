using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class PotExchangeView : MonoBehaviour {
    const int Cost = 1000;
    static readonly TimeSpan Beijing = TimeSpan.FromHours(8);
    Match3DRewards.Reply wallet;
    Match3DCommonDialog dialog;
    Match3DFlow flow;
    string owner;
    float refreshAt;
    bool busy, details, ledgerLoaded, refreshPending;
    int nextCursor = -1, pendingSequence;

    public static RectTransform Open(Transform parent, Match3DFlow flow) {
        var root = new GameObject("Pot Exchange", typeof(RectTransform), typeof(Image), typeof(PotExchangeView));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        Stretch(rect);
        root.GetComponent<Image>().color = Navy;
        var view = root.GetComponent<PotExchangeView>();
        view.flow = flow;
        view.Build();
        view.Select(false);
        return rect;
    }

    void OnEnable() {
        Match3DGameRecords.QualifiedStartSynced += RefreshWallet;
        Match3DInvitations.PotCommunityChecked += RefreshWallet;
    }
    void OnDisable() {
        Match3DGameRecords.QualifiedStartSynced -= RefreshWallet;
        Match3DInvitations.PotCommunityChecked -= RefreshWallet;
    }

    void RefreshWallet(string account) {
        var current = Match3DInvitations.Instance;
        if (current && current.Ready && current.State.inviteCode == account) refreshPending = true;
    }

    void Update() {
        Fit();
        if (busy || ClubOpen) return;
        var account = Match3DInvitations.Instance;
        if (wallet != null && (!account || !account.Ready || account.State.inviteCode != owner)) {
            wallet = null;
            pendingSequence = 0;
            CloseDialog();
            ClearLedger();
            StartCoroutine(Request("state", "{}"));
        } else if (refreshPending || (wallet != null && Time.realtimeSinceStartup >= refreshAt)) {
            refreshAt = Time.realtimeSinceStartup + 10;
            StartCoroutine(Request("state", "{}"));
        } else if (!TrySendRecommendation() && ShouldLoadMoreLedger()) {
            LoadMoreLedger();
        }
    }

    bool ShouldLoadMoreLedger() =>
        details && ledgerLoaded && nextCursor >= 0 && string.IsNullOrEmpty(status.text) &&
        ledgerContent.rect.height - listFrame.rect.height - ledgerContent.anchoredPosition.y < 2 * RowHeight;

    void LoadMoreLedger() => StartCoroutine(Request("ledger", "{\"cursor\":" + nextCursor + "}"));

    void Retry() {
        if (!details) StartCoroutine(Request("state", "{}"));
        else if (ledgerLoaded && nextCursor >= 0) LoadMoreLedger();
        else StartCoroutine(Request("ledger", "{}"));
    }

    void OnApplicationPause(bool paused) {
        if (!paused && wallet != null) {
            refreshAt = 0;
            if (details && !busy) ClearLedger();
        }
    }

    void Select(bool showDetails) {
        bool changed = details != showDetails;
        if (showDetails && changed && !busy) ClearLedger();
        details = showDetails;
        SelectHeaderTab(taskButton, !details, immediate: !changed);
        SelectHeaderTab(detailButton, details, immediate: !changed);
        if (changed) {
            panels.DOKill();
            pendingSlide = true;
        }
        Fit();
        Render();
        if (busy || ClubOpen) return;
        if (details && !ledgerLoaded) StartCoroutine(Request("ledger", "{}"));
        else if (wallet == null) StartCoroutine(Request("state", "{}"));
    }

    void Claim() {
        if (busy || wallet?.canClaim != true || string.IsNullOrEmpty(wallet.date)) return;
        StartCoroutine(Request("claim", JsonUtility.ToJson(new ClaimInput {date = wallet.date})));
    }

    void ConfirmExchange() {
        if (busy || wallet == null || (pendingSequence == 0 && wallet.balance < Cost)) return;
        if (pendingSequence != 0) {
            Redeem();
            return;
        }
        if (dialog) return;
        OpenDialog()
            .Configure("兑换 10 元奖学金", "消耗 1000 片奖学金碎片，兑换一张 10 元奖学金凭证。\n兑换后请到活动平台「我的凭证」查看。",
                "取消", "确认兑换", CloseDialog, () => { CloseDialog(); Redeem(); });
    }

    void Redeem() {
        if (pendingSequence == 0) pendingSequence = wallet.sequence + 1;
        StartCoroutine(Request("redeem", JsonUtility.ToJson(new RedeemInput {sequence = pendingSequence})));
    }

    IEnumerator Request(string action, string json) {
        if (busy) yield break;
        refreshPending = false;
        busy = true;
        status.text = action == "claim" ? "正在领取…" : action == "redeem" ? "正在兑换…" : "正在加载…";
        Render();
        var rewards = Match3DRewards.Instance;
        var account = Match3DInvitations.Instance;
        bool ready = false;
        if (account) yield return account.EnsureReady(ok => ready = ok);
        string requestedOwner = ready ? account.State.inviteCode : null;
        Match3DRewards.Reply reply = null;
        if (wallet != null && requestedOwner != owner) {
            wallet = null;
            pendingSequence = 0;
            CloseDialog();
            ClearLedger();
            action = "state";
            json = "{}";
        }
        if (ready && rewards) yield return rewards.Request("pot-fragments/" + action, json, result => reply = result);
        if (!isActiveAndEnabled) yield break;
        busy = false;
        if (ready && (!account || !account.Ready || account.State.inviteCode != requestedOwner)) {
            wallet = null;
            pendingSequence = 0;
            ClearLedger();
            status.text = "账号已变化，请刷新";
        } else if (reply?.ok != true) {
            status.text = reply?.error ?? (account ? account.Status : "请在微信小游戏中登录");
            if (string.IsNullOrEmpty(status.text)) status.text = "加载失败，请重试";
            if (!string.IsNullOrEmpty(reply?.code) && reply.code == "pot_fragments_refresh") {
                pendingSequence = 0;
                refreshAt = 0;
            }
        } else {
            bool claimedDaily = action == "claim" && wallet?.canClaim == true &&
                reply.date == wallet.date && !reply.canClaim;
            bool refreshLedger = wallet != null && reply.ledgerCursor != wallet.ledgerCursor;
            if (refreshLedger || action == "redeem") ClearLedger();
            owner = requestedOwner;
            wallet = reply;
            if (reply.recommended && !string.IsNullOrEmpty(owner)) {
                string key = RecommendationKey(owner);
                if (PlayerPrefs.HasKey(key)) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
            }
            refreshAt = Time.realtimeSinceStartup + Mathf.Clamp((reply.nextRefreshAt - reply.serverNow) / 1000f, 1, 86400);
            status.text = "";
            if (action == "ledger" && (!refreshLedger || json == "{}")) {
                ledgerLoaded = true;
                nextCursor = reply.nextCursor;
                AppendLedgerEntries(reply.entries);
            }
            if (action == "redeem") {
                pendingSequence = 0;
                if (reply.voucher != null) ShowExchangeResult(reply.voucher);
            }
            if (claimedDaily) flow.ShowPotFragmentReceipt(reply.dailyReward, requestedOwner);
        }
        Render();
        if (reply?.ok == true && details && !ledgerLoaded) StartCoroutine(Request("ledger", "{}"));
    }

    void ShowExchangeResult(Match3DRewards.Voucher voucher) {
        if (dialog) return;
        string state = voucher.status == "redeemed" ? "已兑换到账" : voucher.status == "paying" ? "付款处理中" :
            voucher.status == "refunded" ? "碎片已退回" : voucher.status == "expired" ? "凭证已过期" : "已生成 10 元奖学金凭证";
        OpenDialog().Configure("奖学金兑换", state + "\n请到活动平台「我的凭证」查看。", "返回", "联系客服",
            CloseDialog, Match3DCustomerService.Open);
    }

    Match3DCommonDialog OpenDialog() {
        dialog = Match3DUIView.Load("CommonDialog", transform).GetComponent<Match3DCommonDialog>();
        return dialog;
    }

    void CloseDialog() {
        if (dialog) {
            dialog.gameObject.SetActive(false);
            Destroy(dialog.gameObject);
        }
        dialog = null;
    }

    [Serializable] sealed class ClaimInput { public string date; }
    [Serializable] sealed class RedeemInput { public int sequence; }
}
