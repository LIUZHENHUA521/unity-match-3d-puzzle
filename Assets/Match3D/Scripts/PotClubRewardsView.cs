using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotClubRewardsView : MonoBehaviour {
    const float Width = 624, CompactHeight = 892, RowStep = 126;
    const float DailyX = 44, DailyY = 130, DailyWidth = 536, ProgressWidth = 530;
    static readonly Color Ink = new Color32(0, 87, 188, 255);
    static readonly int[] DailyAmounts = { 2, 3, 5 };
    static readonly string[] DailyTitles = { "like", "comment", "post" };
    static Dictionary<string, Sprite> lettering;

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotReadBenefits(string target, int club, int requestId);
    [DllImport("__Internal")] static extern int PotConsumeClubReturn();
#endif

    RectTransform panel, actions, join;
    Text notice;
    Image joinStatus, earned, hint, claimLabel, fill;
    readonly Image[] dailyStatuses = new Image[DailyAmounts.Length];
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
        if (lettering == null) {
            lettering = new Dictionary<string, Sprite>();
            foreach (var sprite in Resources.LoadAll<Sprite>("Match3D/PotClubRewardsSkin/pot-lettering"))
                lettering.Add(sprite.name, sprite);
        }
        panel = Rect(transform, "Panel", 0, 0, Width, CompactHeight + RowStep);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
        panel.anchoredPosition = Vector2.zero;
        var panelArt = Skin(panel, "Panel art", "pot-panel", 0, 0, 596, 874);
        panelArt.type = Image.Type.Sliced;
        panelArt.rectTransform.anchorMin = Vector2.zero;
        panelArt.rectTransform.anchorMax = Vector2.one;
        panelArt.rectTransform.offsetMin = new Vector2(14, 0);
        panelArt.rectTransform.offsetMax = new Vector2(-14, -18);
        Skin(panel, "Title", "pot-title", 88, 0, 445, 104);
        dismiss = Click(Skin(panel, "Close", "pot-close", 549, 0, 88, 88), close);

        var daily = Rect(panel, "Daily rewards", DailyX, DailyY, DailyWidth, 0);
        Copy(daily, "heading", 6, 20, 0);
        earned = Copy(daily, "total-0", 532, 23, 1);
        Skin(daily, "Track", "pot-progress-track", 0, 53, DailyWidth, 16);
        fill = Skin(daily, "Fill", "pot-progress-fill", 3, 55, ProgressWidth, 12);
        fill.type = Image.Type.Sliced;
        for (int i = 0; i < DailyTitles.Length; i++) {
            var row = TaskRow(daily, DailyTitles[i], DailyAmounts[i], i);
            dailyStatuses[i] = Copy(row, "pending", 516, 57, 1);
        }
        join = TaskRow(daily, "membership", 10, DailyTitles.Length);
        joinStatus = Copy(join, "pending", 516, 57, 1);

        actions = Rect(daily, "Actions", 0, 471, DailyWidth, 0);
        hint = Copy(actions, "hint", DailyWidth / 2, 19, .5f);
        notice = PotMasterReplayView.Label(actions, "Notice", "", 0, -4, DailyWidth, 46, 26);
        notice.color = Ink;
        notice.alignByGeometry = true;
        var enterArt = Skin(actions, "Enter game club", "pot-enter", 6, 57, 258, 104);
        Copy(enterArt.transform, "enter", 129, 42, .5f);
        go = Click(enterArt, OpenClub);
        var claimArt = Skin(actions, "Claim fragments", "pot-claim", 272, 57, 257, 103);
        claimLabel = Copy(claimArt.transform, "claim", 128.5f, 42, .5f);
        claim = Click(claimArt, () => StartCoroutine(Load("club")));
        var claimColors = claim.colors;
        claimColors.disabledColor = new Color32(174, 151, 158, 255);
        claim.colors = claimColors;

        var helpHit = Rect(actions, "Help", 0, 167, DailyWidth, 88).gameObject.AddComponent<Image>();
        helpHit.color = Color.clear;
        Copy(helpHit.transform, "stale", 12, 44, 0);
        Copy(helpHit.transform, "help", 520, 44, 1);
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
        help.Configure("任务没更新？", "完成后回到游戏，\n点<color=#085CA7><b>「领取碎片」</b></color>同步进度。\n<size=24><color=#526477>微信数据可能有延迟，稍等片刻再试。\n每日北京时间 00:00 刷新。</color></size>",
            "关闭", "知道了", CloseHelp, CloseHelp, richText: true);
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
        if (operation == "club" && Match3DFlow.Instance)
            Match3DFlow.Instance.ShowPotFragmentReceipt(reply.clubGranted, requestedOwner);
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
        panel.sizeDelta = new Vector2(Width, CompactHeight + (showJoin ? RowStep : 0));
        actions.anchoredPosition = new Vector2(0, -(471 + (showJoin ? RowStep : 0)));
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
        SetCopy(earned, $"total-{total}");
        fill.enabled = total > 0;
        fill.rectTransform.sizeDelta = new Vector2(ProgressWidth * total / 10f, 12);
        claim.interactable = !busy && !done;
        go.interactable = !busy;
        SetCopy(claimLabel, busy ? "busy" : done ? "done" : "claim");
        hint.enabled = message == null;
        notice.text = message ?? "";
    }

    int ProgressAt(int index) => wallet?.clubProgress != null && index < wallet.clubProgress.Length ? wallet.clubProgress[index] : -1;
    static bool Contains(int[] values, int index) => values != null && Array.IndexOf(values, index) >= 0;

    static void SetTask(Image label, bool collected, bool legacy, int progress) {
        SetCopy(label, collected ? "claimed" : legacy ? "legacy" : progress > 0 ? "available" : progress == 0 ? "incomplete" : "pending");
    }

    static string ReadError(string error) => error switch {
        "privacy" => "请确认小游戏隐私授权后重试",
        "denied" => "请在微信设置里允许读取游戏圈数据",
        "unsupported" => "当前微信版本不支持读取游戏圈数据",
        _ => "暂未读取到游戏圈任务，请稍后重试"
    };

    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height) =>
        PotMasterReplayView.Rect(parent, name, x, y, width, height);

    static RectTransform TaskRow(Transform parent, string title, int amount, int index) {
        var row = Rect(parent, title, 0, 84 + RowStep * index, DailyWidth, 114);
        Skin(row, "Task card", "pot-task-row", 0, 0, DailyWidth, 114);
        Copy(row, title, 20, 57, 0);
        Skin(row, "Reward fragment", "pot-fragment", 322, 33, 39, 48);
        Copy(row, $"reward-{amount}", 392, 57, .5f);
        return row;
    }

    static Image Copy(Transform parent, string key, float x, float y, float pivot) {
        var image = Rect(parent, key, x, y, 0, 0).gameObject.AddComponent<Image>();
        image.rectTransform.pivot = new Vector2(pivot, .5f);
        image.raycastTarget = false;
        SetCopy(image, key);
        return image;
    }

    static void SetCopy(Image image, string key) {
        var sprite = lettering[key];
        image.sprite = sprite;
        image.rectTransform.sizeDelta = sprite.rect.size;
    }

    static Image Skin(Transform parent, string name, string asset, float x, float y, float width, float height) {
        var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("Match3D/PotClubRewardsSkin/" + asset);
        image.raycastTarget = false;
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
