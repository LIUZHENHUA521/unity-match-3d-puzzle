using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotClubRewardsView : MonoBehaviour {
    const float Width = 620, FullHeight = 990, CompactHeight = 882;
    static readonly Color Ink = new Color32(19, 72, 118, 255);
    static readonly Color Pink = new Color32(191, 37, 79, 255);
    static readonly Color Muted = new Color32(76, 104, 131, 255);
    static readonly int[] DailyAmounts = { 2, 3, 5 };
    static readonly string[] DailyTitles = { "点赞一次", "评论一次", "发帖一次" };

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotReadBenefits(string target, int club, int requestId);
    [DllImport("__Internal")] static extern int PotConsumeClubReturn();
#endif

    RectTransform panel, daily, join;
    Text joinStatus, earned, notice, claimLabel;
    readonly Text[] dailyStatuses = new Text[3];
    RawImage fill, claimArt;
    Button dismiss, go, claim;
    Match3DCommonDialog help;
    Match3DRewards.Reply wallet;
    PotBenefits.Evidence evidence;
    string owner;
    int requestId;
    bool busy;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    bool waitingForReturn;
#endif
    float refreshAt;

    public static RectTransform Open(Transform parent, Action close) {
        var rect = Rect(parent, "Pot Club Rewards " + Guid.NewGuid().ToString("N"), 0, 0, 0, 0);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .64f);
        var view = rect.gameObject.AddComponent<PotClubRewardsView>();
        view.Build(close);
        Match3DModalMotion.Play(rect.gameObject);
        view.StartCoroutine(view.Load(null));
        return rect;
    }

    void Build(Action close) {
        panel = Rect(transform, "Panel", 0, 0, Width, FullHeight);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
        panel.anchoredPosition = Vector2.zero;
        var panelArt = SpriteArt(panel, "Panel art", "InviteSkinPS/弹窗背景", 0, 0, Width, FullHeight).rectTransform;
        panelArt.anchorMin = Vector2.zero;
        panelArt.anchorMax = Vector2.one;
        panelArt.offsetMin = panelArt.offsetMax = Vector2.zero;
        var closeImage = SpriteArt(panel, "Close", "InviteSkinPS/img_exit_x", 554, 97, 74, 74);
        dismiss = Click(closeImage, close);
        var title = Label(panel, "Title", "游戏圈好礼", 62, 119, 496, 70, 53, Color.white);
        Outline(title, new Color32(21, 93, 177, 255), 3);

        join = Rect(panel, "First membership", 43, 218, 534, 108);
        SpriteArt(join, "Membership card", "SignInSkinPS/image_yellowSign_cube", 0, 0, 534, 108);
        Atlas(join, "SmallPacket", 22, 23, 46, 58);
        var brown = new Color32(125, 69, 13, 255);
        Label(join, "Membership title", "首次加入游戏圈", 92, 16, 292, 46, 28, brown, TextAnchor.MiddleLeft);
        Label(join, "Membership frequency", "每个账号限领一次", 92, 61, 292, 30, 20, brown, TextAnchor.MiddleLeft);
        Label(join, "Membership reward", "+10 片", 384, 16, 127, 42, 25, brown, TextAnchor.MiddleRight);
        joinStatus = Label(join, "Membership progress", "—", 384, 59, 127, 31, 20, Muted, TextAnchor.MiddleRight);

        daily = Rect(panel, "Daily rewards", 43, 349, 534, 545);
        Label(daily, "Daily header", "每日任务", 0, 0, 214, 43, 30, Ink, TextAnchor.MiddleLeft);
        earned = Label(daily, "Daily total", "今日已领 0 / 10", 256, 0, 278, 43, 25, Ink, TextAnchor.MiddleRight);
        Atlas(daily, "Track", 0, 52, 534, 15);
        fill = Atlas(daily, "Fill", 0, 52, 0, 15);
        for (int i = 0; i < DailyTitles.Length; i++) {
            var row = Rect(daily, DailyTitles[i], 0, 88 + 93 * i, 534, 81);
            Atlas(row, "Row", 0, 0, 534, 81);
            Atlas(row, "SmallPacket", 22, 23, 29, 36);
            Label(row, "Task", DailyTitles[i], 67, 0, 259, 81, 27, Ink, TextAnchor.MiddleLeft);
            Label(row, "Reward", $"+{DailyAmounts[i]} 片", 324, 0, 95, 81, 25, Pink, TextAnchor.MiddleRight);
            dailyStatuses[i] = Label(row, "Progress", "—", 420, 0, 91, 81, 20, Muted, TextAnchor.MiddleRight);
        }
        notice = Label(daily, "Notice", "", 0, 378, 534, 39, 22, Ink);
        go = PotMasterReplayView.MakeButton(daily, "Enter game club", "进入游戏圈", 0, 422, 258, 88, 28);
        Match3DUIView.AddClickListener(go, OpenClub);
        claimArt = Atlas(daily, "Redeem", 276, 422, 258, 88);
        claim = Click(claimArt, () => StartCoroutine(Load("club")));
        claimLabel = Label(claimArt.transform, "Claim caption", "领取碎片", 0, 2, 258, 70, 28, Color.white);
        Outline(claimLabel, new Color32(157, 35, 66, 255), 2);
        var helpHit = Rect(daily, "Help", 0, 516, 534, 46).gameObject.AddComponent<Image>();
        helpHit.color = Color.clear;
        Label(helpHit.transform, "Help prompt", "任务没更新？", 12, 0, 237, 46, 20, Muted, TextAnchor.MiddleLeft);
        Label(helpHit.transform, "Help action", "查看说明 ›", 274, 0, 248, 46, 20, Ink, TextAnchor.MiddleRight);
        Click(helpHit, OpenHelp);
        Render();
    }

    void LateUpdate() {
        var bounds = ((RectTransform)transform).rect;
        panel.localScale = Mathf.Min(1, Mathf.Max(.01f,
            Mathf.Min((bounds.width - 64) / Width, (bounds.height - 48) / panel.rect.height))) * Vector3.one;
    }

    void Update() {
        if (busy) return;
        if ((wallet != null && CurrentOwner() != owner) || Time.realtimeSinceStartup >= refreshAt) {
            wallet = null;
            StartCoroutine(Load(null));
            return;
        }
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        if (waitingForReturn && PotConsumeClubReturn() != 0) {
            waitingForReturn = false;
            StartCoroutine(Load("club-preview"));
        }
#endif
    }

    void OpenClub() {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        PotConsumeClubReturn();
        waitingForReturn = true;
#endif
        Match3DGameCommunity.Open();
    }

    void OpenHelp() {
        if (help) return;
        help = Match3DUIView.Load("CommonDialog", transform).GetComponent<Match3DCommonDialog>();
        help.Configure("任务没更新？", "完成后回到游戏，点「领取碎片」同步进度。\n微信数据可能有延迟，可以稍等片刻再试。\n每日任务北京时间零点刷新。",
            "关闭", "知道了", CloseHelp, CloseHelp);
        Match3DModalMotion.Play(help.gameObject);
    }

    void CloseHelp() {
        if (!help) return;
        help.gameObject.SetActive(false);
        Destroy(help.gameObject);
        help = null;
    }

    static string CurrentOwner() {
        var account = Match3DInvitations.Instance;
        return account && account.Ready ? account.State.inviteCode : null;
    }

    IEnumerator Load(string operation) {
        if (busy) yield break;
        busy = true;
        refreshAt = Time.realtimeSinceStartup + 30;
        Render(operation == "club" ? "正在领取碎片…" : "正在同步任务…");
        var account = Match3DInvitations.Instance;
        var service = Match3DRewards.Instance;
        bool ready = false;
        if (account && service) yield return account.EnsureReady(ok => ready = ok);
        if (!ready) {
            Finish("请在微信小游戏中登录后领取");
            yield break;
        }
        string requestedOwner = CurrentOwner();
        if (owner != requestedOwner) wallet = null;
        owner = requestedOwner;
        string json = "{}";
        if (operation != null) {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
            evidence = null;
            PotReadBenefits(gameObject.name, 1, ++requestId);
            float deadline = Time.realtimeSinceStartup + 120;
            while (evidence == null && Time.realtimeSinceStartup < deadline) {
                if (CurrentOwner() != owner) break;
                yield return null;
            }
            if (CurrentOwner() != owner) {
                wallet = null;
                Finish("账号已变化，请刷新");
                yield break;
            }
            if (string.IsNullOrEmpty(evidence?.encryptedData) || string.IsNullOrEmpty(evidence?.iv)) {
                Finish(ReadError(evidence?.error));
                yield break;
            }
            evidence.clubMembership = true;
            evidence.date = wallet?.date;
            json = JsonUtility.ToJson(evidence);
#else
            Finish("请在微信小游戏中读取游戏圈任务");
            yield break;
#endif
        }
        Match3DRewards.Reply reply = null;
        if (operation == "club") dismiss.interactable = false;
        yield return service.Request("pot-fragments/" + (operation ?? "state"), json, result => reply = result);
        dismiss.interactable = true;
        if (CurrentOwner() != owner) {
            wallet = null;
            Finish("账号已变化，请刷新");
            yield break;
        }
        if (reply?.ok != true) {
            bool stale = reply?.code == "pot_fragments_refresh";
            if (stale) wallet = null;
            Finish(reply?.error ?? "同步失败，请稍后重试");
            if (stale) refreshAt = 0;
            yield break;
        }
        wallet = reply;
        refreshAt = Time.realtimeSinceStartup + Mathf.Clamp((reply.nextRefreshAt - reply.serverNow) / 1000f, 1, 86400);
        string resultMessage = null;
        if (operation == "club")
            resultMessage = reply.clubGranted > 0 ? $"获得 {reply.clubGranted} 个红包碎片" : "暂无可领取的新奖励";
        Finish(resultMessage);
    }

    [UnityEngine.Scripting.Preserve]
    public void OnPotBenefits(string json) {
        var result = JsonUtility.FromJson<PotBenefits.Evidence>(json);
        if (busy && result?.requestId == requestId) evidence = result;
    }

    void Finish(string message) {
        busy = false;
        Render(message);
    }

    void Render(string message = null) {
        bool showJoin = wallet?.clubJoined != true;
        join.gameObject.SetActive(showJoin);
        panel.sizeDelta = new Vector2(Width, showJoin ? FullHeight : CompactHeight);
        daily.anchoredPosition = new Vector2(43, showJoin ? -349 : -241);
        SetTask(joinStatus, false, false, ProgressAt(3));
        int total = 0;
        bool done = !showJoin;
        for (int i = 0; i < DailyAmounts.Length; i++) {
            bool collected = Contains(wallet?.clubTasks, i);
            bool legacy = Contains(wallet?.clubLegacyTasks, i);
            if (collected) total += DailyAmounts[i];
            done &= collected || legacy;
            SetTask(dailyStatuses[i], collected, legacy, ProgressAt(i));
        }
        earned.text = $"今日已领 {total} / 10";
        fill.rectTransform.sizeDelta = new Vector2(534 * total / 10f, 15);
        var claimColors = claim.colors;
        claimColors.disabledColor = done ? Color.white : ColorBlock.defaultColorBlock.disabledColor;
        claim.colors = claimColors;
        PotExchangeView.SetFrame(claimArt, done ? "Claimed" : "Redeem");
        claim.interactable = !busy && !done;
        go.interactable = !busy;
        claimLabel.text = busy ? "同步中…" : done ? "今日已领完" : "领取碎片";
        notice.text = message ?? "在游戏圈完成任务后，回来领取红包碎片";
    }

    int ProgressAt(int index) => wallet?.clubProgress != null && index < wallet.clubProgress.Length ? wallet.clubProgress[index] : -1;
    static bool Contains(int[] values, int index) => values != null && Array.IndexOf(values, index) >= 0;

    static void SetTask(Text label, bool collected, bool legacy, int progress) {
        label.text = collected ? "已领取" : legacy ? "旧版已领" : progress > 0 ? "可领取" : progress == 0 ? "未完成" : "待同步";
        label.color = collected || legacy ? new Color32(35, 111, 68, 255) : progress > 0 ? new Color32(163, 48, 19, 255) : Muted;
    }

    static string ReadError(string error) => error switch {
        "privacy" => "请确认小游戏隐私授权后重试",
        "denied" => "请在微信设置里允许读取游戏圈数据",
        "unsupported" => "当前微信版本不支持读取游戏圈数据",
        _ => "暂未读取到游戏圈任务，请稍后重试"
    };

    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height) =>
        PotMasterReplayView.Rect(parent, name, x, y, width, height);

    static Text Label(Transform parent, string name, string value, float x, float y,
        float width, float height, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter) {
        var label = PotMasterReplayView.Label(parent, name, value, x, y, width, height, size);
        label.color = color;
        label.alignment = align;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = size - 5;
        label.resizeTextMaxSize = size;
        return label;
    }

    static void Outline(Text label, Color color, float distance) {
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(distance, -distance);
    }

    static Image SpriteArt(Transform parent, string name, string path, float x, float y, float width, float height) {
        var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("Match3D/" + path);
        image.raycastTarget = false;
        return image;
    }

    static RawImage Atlas(Transform parent, string frame, float x, float y, float width, float height) {
        var image = PotExchangeView.Art(parent, frame, x, y);
        image.rectTransform.sizeDelta = new Vector2(width, height);
        return image;
    }

    static Button Click(Graphic art, Action action) {
        art.raycastTarget = true;
        var button = art.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Match3DUIView.AddClickListener(button, action);
        return button;
    }
}
