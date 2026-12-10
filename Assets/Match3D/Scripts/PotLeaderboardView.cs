using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using static PotMasterReplayView;

public sealed class PotLeaderboardView : MonoBehaviour {
    const float Width = 720f;
    const float RowStride = 88f;
    const float HeaderOffset = 120f;
    const float ListTop = 515f + HeaderOffset;
    const string Skin = "Match3D/PotLeaderboardSkin/";
    static readonly Color32 Navy = new Color32(19, 53, 88, 255);
    static readonly Color32 Blue = new Color32(17, 117, 197, 255);
    static readonly Color32 Pale = new Color32(235, 249, 249, 255);
    static readonly string[] PodiumArt = { "PotPodiumGold", "PotPodiumSilver", "PotPodiumBronze" };
    static readonly Color32[] PlaceOutlines = {
        new Color32(224, 80, 81, 255), new Color32(27, 108, 156, 255), new Color32(158, 57, 3, 255)
    };

    [Serializable] sealed class Score {
        public int rank;
        public long value, activeMs, scholarshipCents, activityCents;
        public string nickname, avatarUrl;
    }
    [Serializable] sealed class Reply {
        public bool ok, ready, updating, stale;
        public long startAt, cutoff, durationStart;
        public string error;
        public Score[] top;
        public Score mine;
    }
    [Serializable] sealed class Query {
        public string kind, period;
    }

    RectTransform root, safe, design, viewport, content, periodSelection;
    GameObject results, details;
    Text stamp, message;
    Button scholarship, active, month, year, retry;
    ScrollRect scroll;
    Coroutine fetch;
    UnityWebRequest transport;
    Reply shown;
    string endpoint, owner;
    float nextRefresh;
    bool activeBoard, annual;
    readonly List<(PotMasterReplayAvatar avatar, string url)> pendingAvatars = new List<(PotMasterReplayAvatar, string)>();

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [Serializable] sealed class RankProfile : Match3DUserProfileView.WechatData {
        public int requestId;
    }
    [DllImport("__Internal")] static extern void PotRankProfileRead(string target, int requestId, string owner);
    [DllImport("__Internal")] static extern void PotRankProfileCancel(int requestId);
    static int nextProfileRequest;
    int profileRequest;
    string profileOwner;
    bool profileSaved;
#endif

    public static PotLeaderboardView Open(Transform parent, string endpoint) {
        var rect = Rect(parent, "Pot Leaderboards", 0, 0, Width, 0);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.gameObject.AddComponent<Image>().color = Navy;
        var view = rect.gameObject.AddComponent<PotLeaderboardView>();
        view.root = rect;
        view.endpoint = endpoint.TrimEnd('/');
        view.Build();
        view.Fetch();
        return view;
    }

    internal RectTransform TabContent => safe;

    public void FitInsets(Vector2 min, Vector2 max) {
        safe.offsetMin = min;
        float top = PotExchangeView.HeaderTopInset(-max.y, root.rect.width / Width);
        safe.offsetMax = new Vector2(max.x, -top);
        Fit();
    }

    void Build() {
        safe = Rect(root, "Leaderboard safe area", 0, 0, Width, 0);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;
        design = Rect(safe, "Leaderboard layout", 0, 0, Width, 0);
        design.anchorMin = design.anchorMax = new Vector2(.5f, 1);
        design.pivot = new Vector2(.5f, 1);
        design.anchoredPosition = Vector2.zero;
        PotExchangeView.Art(design, "Header", 0, 0);
        scholarship = BoardTab("奖学金榜", 16, () => Select(false, annual));
        active = BoardTab("活跃榜", 225, () => Select(true, annual));
        PotExchangeView.Art(design, "Divider", 0, 185);
        BuildPeriodControls();
        stamp = Caption(design, "", 12, 155 + HeaderOffset, 696, 49, 22, Color.white);
        message = Caption(design, "", 18, 229 + HeaderOffset, 684, 65, 26, Color.white);
        retry = Control(design, "重试", 270, 303 + HeaderOffset, 180, 56, 25, Fetch);
        ApplySelection();
    }

    void Select(bool nextActive, bool nextAnnual) {
        activeBoard = nextActive;
        annual = nextAnnual;
        ApplySelection();
        ClearResults();
        Fetch();
    }

    void ApplySelection() {
        SelectBoardTab(scholarship, !activeBoard);
        SelectBoardTab(active, activeBoard);
        periodSelection.anchoredPosition = new Vector2(annual ? 118 : 6, -6);
        SelectPeriodTab(month, !annual);
        SelectPeriodTab(year, annual);
    }

    void BuildPeriodControls() {
        var track = SkinArt(design, "Period track", "PotLeaderboardTrack", 244, 100 + HeaderOffset, 232, 60);
        track.color = new Color32(17, 43, 72, 255);
        var selection = SkinArt(track.transform, "Selected period", "PotLeaderboardCapsule", 6, 6, 108, 48);
        selection.color = new Color32(201, 234, 254, 255);
        periodSelection = selection.rectTransform;
        month = PeriodTab(track.transform, "月榜", 2, false);
        year = PeriodTab(track.transform, "年榜", 114, true);

        var rules = Rect(design, "规则", 489, 87 + HeaderOffset, 84, 80);
        SkinArt(rules, "Rule tag", "PotLeaderboardRule", 13, 0, 58, 80);
        Caption(rules, "规则", 13, 33, 58, 38, 20, new Color32(100, 56, 11, 255));
        HitTarget(rules, ShowRules);
    }

    static Image SkinArt(Transform parent, string name, string sprite, float x, float y, float w, float h) {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>(Skin + sprite);
        image.raycastTarget = false;
        return image;
    }

    Button PeriodTab(Transform parent, string label, float x, bool nextAnnual) {
        var target = Rect(parent, label, x, 0, 116, 60);
        Caption(target, label, 0, 0, 116, 60, 26, Color.white);
        return HitTarget(target, () => Select(activeBoard, nextAnnual));
    }

    static Button HitTarget(RectTransform target, Action clicked) {
        var graphic = target.gameObject.AddComponent<Image>();
        graphic.color = Color.clear;
        var button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Match3DUIView.AddClickListener(button, clicked);
        return button;
    }

    Button BoardTab(string label, float x, Action clicked) {
        var art = PotExchangeView.Art(design, "TabOff", x, 106);
        art.name = label;
        art.raycastTarget = true;
        var button = art.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        var colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Caption(art.transform, label, 0, 0, art.rectTransform.sizeDelta.x - 8, 85, 32, Color.white);
        Match3DUIView.AddClickListener(button, clicked);
        return button;
    }

    static void SelectBoardTab(Button tab, bool selected) {
        tab.interactable = !selected;
        PotExchangeView.SetFrame((RawImage)tab.targetGraphic, selected ? "TabOn" : "TabOff");
    }

    static void SelectPeriodTab(Button button, bool selected) {
        button.interactable = !selected;
        button.GetComponentInChildren<Text>().color = selected ? Navy : new Color32(174, 201, 222, 255);
    }

    static Button Control(Transform parent, string label, float x, float y, float w, float h, int size, Action clicked) {
        var image = Card(parent, label, x, y, w, h, Blue);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Caption(image.transform, label, 0, 0, w, h, size, Color.white);
        Match3DUIView.AddClickListener(button, clicked);
        return button;
    }

    static Image Card(Transform parent, string name, float x, float y, float w, float h, Color tint) {
        var image = Art(parent, name, "pot-row", x, y, w, h);
        if (image.sprite && image.sprite.border.sqrMagnitude > 0) image.type = Image.Type.Sliced;
        image.color = tint;
        return image;
    }

    static Text Caption(Transform parent, string value, float x, float y, float w, float h, int size, Color color) {
        var text = Label(parent, "Label", value, x, y, w, h, size);
        text.color = color;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Min(size, 17);
        text.resizeTextMaxSize = size;
        return text;
    }

    void Update() {
        Fit();
        var account = Match3DInvitations.Instance;
        if (owner != null && (!account || account.PlayerId != owner)) {
            owner = null;
            CancelProfile();
            ClearResults();
            Fetch();
        } else if (fetch == null) {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
            if (profileSaved) {
                profileSaved = false;
                Fetch();
                return;
            }
#endif
            if (Time.realtimeSinceStartup >= nextRefresh) Fetch();
        }
    }

    void Fetch() {
        CancelFetch();
        nextRefresh = float.PositiveInfinity;
        retry.gameObject.SetActive(false);
#if UNITY_EDITOR
        var account = Match3DInvitations.Instance;
        if (account && !string.IsNullOrEmpty(account.PotEditorPlayerId)) {
            owner = account.PotEditorPlayerId;
            RenderEditorPreview();
            return;
        }
#endif
        if (shown == null) message.text = "正在加载排行…";
        fetch = StartCoroutine(Load());
    }

#if UNITY_EDITOR
    void RenderEditorPreview() {
        var top = new Score[12];
        const int playerRank = 6;
        for (int i = 0; i < top.Length; i++) {
            int count = (top.Length - i) * (annual ? 8 : 1);
            top[i] = new Score {
                rank = i + 1,
                nickname = i + 1 == playerRank ? "模拟玩家" : $"示例玩家 {i + 1}",
                value = activeBoard ? count : count * 250L,
                activeMs = count * 180000L,
                scholarshipCents = count * 200L,
                activityCents = count * 50L
            };
        }
        Render(new Reply { ok = true, ready = true, top = top, mine = top[playerRank - 1] });
        stamp.text = "编辑器示例 · " + (annual ? "年榜" : "月榜");
    }
#endif

    void OnDisable() {
        CancelProfile();
        CancelFetch();
    }

    void CancelProfile() {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        PotRankProfileCancel(profileRequest);
        profileRequest = 0;
        profileOwner = null;
        profileSaved = false;
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    void ReadRankProfile(string player) {
        if (profileOwner == player) return;
        CancelProfile();
        profileOwner = player;
        profileRequest = ++nextProfileRequest;
        gameObject.name = "Pot Leaderboards " + GetInstanceID();
        PotRankProfileRead(gameObject.name, profileRequest, player);
    }

    [UnityEngine.Scripting.Preserve]
    public void OnPotRankProfile(string json) {
        RankProfile profile;
        try { profile = JsonUtility.FromJson<RankProfile>(json); }
        catch (ArgumentException) { return; }
        var account = Match3DInvitations.Instance;
        var replay = PotReplayService.Instance;
        if (!isActiveAndEnabled || profile == null || profile.requestId != profileRequest ||
            !account || !account.Ready || account.PlayerId != profileOwner || !replay ||
            string.IsNullOrWhiteSpace(profile.nickName) || !Match3DUserProfileView.AllowedAvatar(profile.avatarUrl)) return;

        int requestedProfile = profileRequest;
        string nickname = profile.nickName.Trim();
        if (nickname.Length > 64) nickname = nickname.Substring(0, char.IsHighSurrogate(nickname[63]) ? 63 : 64);
        replay.SyncPublicProfile(profileOwner, nickname, profile.avatarUrl, saved => {
            if (this && isActiveAndEnabled && requestedProfile == profileRequest &&
                account && account.Ready && account.PlayerId == profileOwner) profileSaved = saved;
        });
    }
#endif

    void CancelFetch() {
        transport?.Abort();
        if (fetch != null) StopCoroutine(fetch);
        transport = null;
        fetch = null;
    }

    IEnumerator Load() {
        yield return null;
        var account = Match3DInvitations.Instance;
        bool ready = false;
        if (account) yield return account.EnsureReady(value => ready = value);
        if (!ready) {
            LoadFailed("登录后可查看排行");
            yield break;
        }

        string requestedOwner = account.State.inviteCode;
        owner = requestedOwner;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        ReadRankProfile(requestedOwner);
#endif
        string json = JsonUtility.ToJson(new Query {
            kind = activeBoard ? "active" : "scholarship", period = annual ? "year" : "month"
        });
        using (var request = new UnityWebRequest(endpoint + "/invites/pot-leaderboards", "POST")) {
            transport = request;
            request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + account.RecordToken);
            request.timeout = 10;
            yield return request.SendWebRequest();
            transport = null;
            if (!account || !account.Ready || account.State.inviteCode != requestedOwner) {
                owner = null;
                ClearResults();
                LoadFailed("账号已变化，请重试");
                yield break;
            }
            if (request.responseCode == 401) account.RefreshRecordLogin();
            Reply reply = null;
            try { reply = JsonUtility.FromJson<Reply>(request.downloadHandler.text); }
            catch (ArgumentException) { }
            if (reply?.ok != true) {
                LoadFailed(reply?.error ?? "排行加载失败，请重试");
                yield break;
            }
            fetch = null;
            nextRefresh = Time.realtimeSinceStartup + (reply.updating ? 3 : 60);
            if (!reply.ready && reply.updating) {
                message.text = "排行更新中…";
                retry.gameObject.SetActive(true);
                yield break;
            }
            Render(reply);
        }
    }

    void LoadFailed(string reason) {
        fetch = null;
        nextRefresh = Time.realtimeSinceStartup + 30f;
        if (shown == null) {
            message.text = reason;
            retry.gameObject.SetActive(true);
        } else {
            stamp.text = DateLabel(shown.cutoff) + " · 暂未更新";
        }
    }

    void ClearResults() {
        CloseRules();
        if (results) {
            results.SetActive(false);
            Destroy(results);
        }
        pendingAvatars.Clear();
        results = null;
        shown = null;
        content = viewport = null;
        stamp.text = "";
    }

    void Render(Reply reply) {
        if (reply.mine?.rank <= 0) reply.mine = null;
        var top = reply.top ?? Array.Empty<Score>();
        var previous = shown?.top ?? Array.Empty<Score>();
        if (shown != null && shown.cutoff == reply.cutoff && shown.startAt == reply.startAt &&
            SameScore(shown.mine, reply.mine) && SameRanking(previous, top)) {
            SetStamp(reply);
            return;
        }
        float position = results && scroll ? scroll.verticalNormalizedPosition : 1f;
        ClearResults();
        shown = reply;
        SetStamp(reply);
        message.text = "";
        results = Rect(design, "Rankings", 0, 0, Width, 0).gameObject;
        if (top.Length == 0) message.text = "本期暂无成绩";
        if (top.Length > 0) {
            var positions = new[] {248f, 16f, 480f};
            for (int i = 0; i < Mathf.Min(3, top.Length); i++)
                Podium(results.transform, top[i], positions[i], (i == 0 ? 199 : 216) + HeaderOffset);
        }

        viewport = Rect(results.transform, "Ranking scroll", 16, ListTop, 688, 0);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;
        int count = Mathf.Max(top.Length - 3, 0);
        content = Rect(viewport, "Rank rows", 0, 0, 688, count * RowStride);
        scroll.content = content;
        for (int i = 3; i < top.Length; i++) Row(content, top[i], (i - 3) * RowStride, false);
        scroll.onValueChanged.AddListener(_ => LoadVisibleAvatars());

        var personal = Rect(results.transform, "My ranking", 16, 0, 688, 80);
        personal.anchorMin = personal.anchorMax = new Vector2(0, 0);
        personal.anchoredPosition = new Vector2(16, 91);
        results.GetComponent<RectTransform>().anchorMin = Vector2.zero;
        results.GetComponent<RectTransform>().anchorMax = Vector2.one;
        results.GetComponent<RectTransform>().offsetMin = Vector2.zero;
        results.GetComponent<RectTransform>().offsetMax = Vector2.zero;
        Row(personal, reply.mine, 0, true);
        Fit();
        scroll.verticalNormalizedPosition = position;
        LoadVisibleAvatars();
    }

    static bool SameRanking(Score[] previous, Score[] current) {
        if (previous.Length != current.Length) return false;
        for (int i = 0; i < previous.Length; i++)
            if (!SameScore(previous[i], current[i])) return false;
        return true;
    }

    static bool SameScore(Score previous, Score current) {
        if (previous == current) return true;
        return previous != null && current != null && previous.rank == current.rank &&
            previous.value == current.value && previous.activeMs == current.activeMs &&
            previous.scholarshipCents == current.scholarshipCents && previous.activityCents == current.activityCents &&
            previous.nickname == current.nickname && previous.avatarUrl == current.avatarUrl;
    }

    void SetStamp(Reply reply) {
        var start = DateTimeOffset.FromUnixTimeMilliseconds(reply.startAt).ToOffset(TimeSpan.FromHours(8));
        string period = annual ? start.ToString("yyyy 年榜") : start.ToString("yyyy-MM 月榜");
        string update = reply.updating ? " · 更新中" : reply.stale ? " · 暂未更新" : " · 今日成绩次日更新";
        stamp.text = period + (reply.cutoff > reply.startAt ? " · " + DateLabel(reply.cutoff) : "") + update;
    }

    void Fit() {
        if (!safe || !design || safe.rect.width <= 0 || safe.rect.height <= 0) return;
        float scale = Mathf.Min(safe.rect.width / Width, safe.rect.height / (ListTop + 185f));
        var size = new Vector2(Width, safe.rect.height / scale);
        if (design.sizeDelta == size && design.localScale.x == scale) return;
        design.localScale = Vector3.one * scale;
        design.sizeDelta = size;
        FitViewport();
    }

    void FitViewport() {
        if (viewport && design) viewport.sizeDelta = new Vector2(688, Mathf.Max(80f, design.rect.height - ListTop - 100f));
    }

    void Podium(Transform parent, Score score, float x, float y) {
        int place = score.rank - 1;
        bool gold = place == 0;
        var podium = Rect(parent, "Podium " + score.rank, x, y, 224, 292);
        Caption(podium, score.nickname, 12, 0, 200, 34, 26, Color.white);
        Avatar(podium, score, gold ? 58 : 64, gold ? 59 : 72, gold ? 108 : 96, false);
        SkinArt(podium, "Podium artwork", PodiumArt[place], 0, 32, 224, 203);
        var label = Caption(podium, $"第 {score.rank} 名", 48, 191, 128, 32, 28, Color.white);
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = PlaceOutlines[place];
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        var pill = Card(podium, "Podium score", 20, 234, 184, 38, Blue);
        Caption(pill.transform, ScoreText(score), 6, 0, 172, 38, 28, Color.white);
        if (activeBoard) Caption(podium, TimeText(score.activeMs), 12, 272, 200, 20, 18, Pale);
    }

    void Row(Transform parent, Score score, float y, bool mine) {
        var rect = Rect(parent, mine ? "My score" : "Rank " + score.rank, 0, y, 688, 80);
        var card = rect.gameObject.AddComponent<Image>();
        card.sprite = PotExchangeView.RowBackground();
        card.type = Image.Type.Sliced;
        card.raycastTarget = false;
        if (score == null) {
            Caption(card.transform, "我的排名", 16, 8, 156, 64, 26, Navy);
            Caption(card.transform, "暂未上榜", 458, 8, 214, 64, 26, Navy);
            return;
        }
        Caption(card.transform, score.rank.ToString(CultureInfo.InvariantCulture), 10, 8, 90, 64, 28, Blue);
        Avatar(card.transform, score, 105, 10, 60, !mine);
        var player = Caption(card.transform, mine ? "我 · " + score.nickname : score.nickname, 180, 8, 264, 64, 27, Navy);
        player.alignment = TextAnchor.MiddleLeft;
        Caption(card.transform, ScoreText(score), 458, activeBoard ? 6 : 8, 212, activeBoard ? 40 : 64, 30, Navy);
        if (activeBoard) Caption(card.transform, TimeText(score.activeMs), 458, 44, 212, 25, 18, Blue);
    }

    void Avatar(Transform parent, Score score, float x, float y, float size, bool lazy) {
        var rect = Rect(parent, "Avatar", x, y, size, size);
        var image = rect.gameObject.AddComponent<PotAvatarGraphic>();
        image.color = new Color32(206, 228, 244, 255);
        image.raycastTarget = false;
        var avatar = rect.gameObject.AddComponent<PotMasterReplayAvatar>();
        if (!Match3DUserProfileView.AllowedAvatar(score.avatarUrl)) {
            string initial = string.IsNullOrWhiteSpace(score.nickname) ? "玩" : StringInfo.GetNextTextElement(score.nickname.Trim());
            Caption(rect, initial, 0, 0, size, size, Mathf.RoundToInt(size * .42f), Blue);
            return;
        }
        if (lazy && !string.IsNullOrEmpty(score.avatarUrl)) pendingAvatars.Add((avatar, score.avatarUrl));
        else avatar.Load(score.avatarUrl);
    }

    void LoadVisibleAvatars() {
        if (!viewport || !content) return;
        FitViewport();
        float offset = Mathf.Max(0f, content.anchoredPosition.y);
        for (int i = pendingAvatars.Count - 1; i >= 0; i--) {
            var pending = pendingAvatars[i];
            float row = -((RectTransform)pending.avatar.transform.parent).anchoredPosition.y;
            if (row + RowStride < offset || row > offset + viewport.rect.height) continue;
            pending.avatar.Load(pending.url);
            pendingAvatars.RemoveAt(i);
        }
    }

    string ScoreText(Score score) => activeBoard ? $"{score.value} 天" : Money(score.value);
    static string Money(long value) => "¥" + (value / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    static string TimeText(long ms) => ms >= 60000 ? $"{ms / 60000} 分钟" : $"{ms / 1000} 秒";
    static string DateLabel(long cutoff) => cutoff <= 0 ? "" :
        "统计至 " + DateTimeOffset.FromUnixTimeMilliseconds(cutoff).ToOffset(TimeSpan.FromHours(8)).AddDays(-1).ToString("M 月 d 日");

    void ShowRules() {
        if (details) return;
        string text = activeBoard
            ? "按本期有效闯关天数排行，同天数比实际游玩时长。完成闯关（通关或正常失败）计入，暂停、后台、回放及中途退出不计。"
            : "本期已领取的闯关奖学金与独立活动现金奖励合计。同一凭证兑换只计一次，碎片不计。";
        if (activeBoard && shown?.durationStart > 0)
            text += "\n时长从 " + DateTimeOffset.FromUnixTimeMilliseconds(shown.durationStart).ToOffset(TimeSpan.FromHours(8)).ToString("M 月 d 日") + " 起统计。";
        if (!activeBoard && shown?.mine != null)
            text += $"\n\n我的计分\n闯关奖学金  {Money(shown.mine.scholarshipCents)}\n活动现金  {Money(shown.mine.activityCents)}";
        var ui = Match3DUIView.Load("CommonDialog", root);
        details = ui.gameObject;
        var dialog = ui.GetComponent<Match3DCommonDialog>();
        dialog.Configure(activeBoard ? "活跃榜规则" : "奖学金榜规则", text, "", "知道了", CloseRules, CloseRules);
        dialog.left.gameObject.SetActive(false);
    }

    void CloseRules() {
        if (!details) return;
        details.SetActive(false);
        Destroy(details);
        details = null;
    }
}
