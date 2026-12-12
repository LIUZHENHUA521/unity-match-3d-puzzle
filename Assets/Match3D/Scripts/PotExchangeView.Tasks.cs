using System;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class PotExchangeView {
    const float TasksTop = 507;
    RectTransform taskViewport;
    Button elementaryTask, bachelorTask, eliteTask, replayTask, clubTask, recommendTask, communityTask;
    Text replayTaskCaption, clubTaskCaption;
    string recommendingOwner;
    RectTransform clubDialog;
    bool ClubOpen => clubDialog && clubDialog.gameObject.activeSelf;

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotFragmentRecommend(string target);
    [DllImport("__Internal")] static extern void PotFragmentCommunityPreview(string url);
#endif

    static string RecommendationKey(string owner) => "pot.fragments.recommend." + owner;

    void BuildTaskRows() {
        taskViewport = Rect("Task Scroll Frame", tasks.transform, 0, TasksTop, Width, 600);
        taskViewport.gameObject.AddComponent<RectMask2D>();
        taskViewport.gameObject.AddComponent<Image>().color = Color.clear;
        var scroll = taskViewport.gameObject.AddComponent<ScrollRect>();
        var content = Rect("Task Entries", taskViewport, 0, 0, Width, 11 * RowHeight);
        scroll.viewport = taskViewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;

        var daily = TaskRow(content, 0, "每日登录", "", "", Claim);
        claim = daily.button;
        claimSkin = daily.skin;
        claimLabel = daily.caption;
        dailyCount = daily.subtitle;
        elementaryTask = TaskRow(content, 1, "首次挑战小学局", "每日开局自动到账 +3", "去挑战", flow.ShowPotElementary).button;
        bachelorTask = TaskRow(content, 2, "首次挑战本科局", "每日开局自动到账 +3", "去挑战", () => flow.BeginReward(0, "bachelor")).button;
        eliteTask = TaskRow(content, 3, "首次挑战清北局", "每日开局自动到账 +3", "去挑战", () => flow.BeginReward(0, "elite")).button;
        var replay = TaskRow(content, 4, "观看通关回放", "完整观看 +1，每日最多 10 片", "去观看", () => flow.ShowPotClearanceReplays());
        replayTask = replay.button;
        replayTaskCaption = replay.subtitle;
        TaskRow(content, 5, "公开回放被观看", "每被他人完整观看一次 +1", "我的回放",
            flow.PotTabClick(PotBottomTabs.Tab.Glory, flow.ShowPotGlory));
        var club = TaskRow(content, 6, "游戏圈好礼", "首次加入 +10，点赞 / 评论 / 发帖", "去查看", OpenClub);
        clubTask = club.button;
        clubTaskCaption = club.subtitle;
        recommendTask = TaskRow(content, 7, "推荐游戏", "每账号 +3", "去推荐", Recommend).button;
        TaskRow(content, 8, "邀请好友", "每位新玩家 +10", "去邀请", flow.ShowInvites);
        communityTask = TaskRow(content, 9, "玩家社区", "入群领奖，每账号 +10", "去看看", OpenCommunity).button;
        TaskRow(content, 10, "排行榜奖励", "奖学金榜、活跃榜月榜和年榜", "去看榜", flow.ShowPotLeaderboard);
    }

    (Button button, RawImage skin, Text caption, Text subtitle) TaskRow(
        Transform content, int index, string title, string subtitle, string caption, Action action) {
        float y = index * RowHeight;
        Art(content, "Row", 20, y);
        Label(content, title, 39, y + 15, 442, 57, 31, Blue);
        Art(content, "SmallPacket", 40, y + 77).rectTransform.sizeDelta = new Vector2(25, 32);
        var sub = Label(content, subtitle, 76, y + 70, 410, 46, 24, Blue);
        var (button, skin) = ArtButton(content, "Claim", 489, y + 30, caption, 27, action);
        return (button, skin, skin.GetComponentInChildren<Text>(), sub);
    }

    void RenderTaskRows() {
        SetTask(elementaryTask, "去挑战", wallet?.elementaryClaimed == true, "已到账");
        SetTask(bachelorTask, "去挑战", wallet?.bachelorClaimed == true, "已到账");
        SetTask(eliteTask, "去挑战", wallet?.eliteClaimed == true, "已到账");
        SetTask(replayTask, "去观看", wallet?.replaysToday >= 10, "今日已领满");
        replayTaskCaption.text = wallet == null ? "完整观看 +1，每日最多 10 片" : $"已领 {wallet.replaysToday}/10 · 完整观看 +1";
        int earned = wallet?.clubTasks?.Sum(task => task == 0 ? 2 : task == 1 ? 3 : task == 2 ? 5 : 0) ?? 0;
        clubTaskCaption.text = $"今日 {earned}/10 · 点赞 +2 评论 +3 发帖 +5";
        clubTask.interactable = !busy && !ClubOpen;
        SetTask(recommendTask, "去推荐", wallet?.recommended == true);
        SetTask(communityTask, string.IsNullOrEmpty(wallet?.communityQr) ? "待开放" : "去看看", wallet?.communityClaimed == true);
        if (string.IsNullOrEmpty(wallet?.communityQr)) {
            communityTask.interactable = false;
            SetFrame(communityTask.GetComponent<RawImage>(), "Claimed");
        }
    }

    void SetTask(Button button, string caption, bool completed, string completedCaption = "已领取") {
        button.interactable = !busy && !completed;
        button.GetComponentInChildren<Text>().text = completed ? completedCaption : caption;
        SetFrame(button.GetComponent<RawImage>(), completed ? "Claimed" : "Claim");
    }

    void OpenClub() {
        if (busy || dialog || ClubOpen) return;
        clubDialog = PotClubRewardsView.Open(transform, CloseClub);
    }

    void CloseClub() {
        if (!ClubOpen) return;
        clubDialog.gameObject.SetActive(false);
        Destroy(clubDialog.gameObject);
        clubDialog = null;
        if (!busy) StartCoroutine(Request("state", "{}"));
    }

    void Recommend() {
        if (busy || !string.IsNullOrEmpty(recommendingOwner)) return;
        var account = Match3DInvitations.Instance;
        if (!account || !account.Ready) { StartCoroutine(Request("state", "{}")); return; }
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        recommendingOwner = account.State.inviteCode;
        PotFragmentRecommend(gameObject.name);
#else
        flow.Notice("请在微信小游戏内推荐");
#endif
    }

    [UnityEngine.Scripting.Preserve] public void OnPotFragmentRecommend(string result) {
        string requestOwner = recommendingOwner;
        recommendingOwner = null;
        if (string.IsNullOrEmpty(requestOwner)) return;
        if (result == "recommended") {
            PlayerPrefs.SetInt(RecommendationKey(requestOwner), 1);
            PlayerPrefs.Save();
            TrySendRecommendation();
        } else if (result == "unsupported") flow.Notice("当前微信版本暂不支持推荐");
    }

    bool TrySendRecommendation() {
        var account = Match3DInvitations.Instance;
        if (busy || !account || !account.Ready || !string.IsNullOrEmpty(status.text) || wallet == null || wallet.recommended ||
            account.State.inviteCode != owner || PlayerPrefs.GetInt(RecommendationKey(owner)) != 1) return false;
        StartCoroutine(Request("recommend", "{\"isRecommended\":true}"));
        return true;
    }

    void OpenCommunity() {
        if (dialog || string.IsNullOrEmpty(wallet?.communityQr)) return;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        var url = wallet.communityQr;
#endif
        OpenDialog().Configure("玩家社区", "加入官方玩家群后，从群欢迎语的领奖小游戏码进入游戏，10 片自动到账。",
            "返回", "查看群二维码", CloseDialog, () => {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
                PotFragmentCommunityPreview(url);
#else
                flow.Notice("请在微信小游戏内查看群二维码");
#endif
            });
    }
}
