using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using static PotMasterReplayView;

public sealed class PotLeaderboardView : MonoBehaviour {
    const float Width = 720f;
    const float CardWidth = 692f, CardHeight = 120f, RowStride = 132f;
    const float PeriodTop = 214f, StampTop = PeriodTop + 76f;
    const float RewardStripTop = StampTop + 52f, ListTop = RewardStripTop + 66f;
    const float PersonalTop = 122f, ListBottom = PersonalTop + 10f;
    const float MonthX = 109f, YearX = 373f;
    const string Skin = "Match3D/PotLeaderboardSkin/";
    const string FragmentIcon = "Match3D/PotClubRewardsSkin/pot-fragment";
    static readonly Color32 Navy = new Color32(19, 53, 88, 255);
    static readonly Color32 Blue = new Color32(17, 117, 197, 255);
    static readonly Color32 Pale = new Color32(235, 249, 249, 255);
    static readonly Color32 Gold = new Color32(255, 219, 149, 255);
    static readonly Color32 RewardInk = new Color32(110, 63, 32, 255);
    static readonly Color32 RewardPaper = new Color32(251, 241, 221, 255);
    static readonly Color32[] PodiumRewardRows = {
        new Color32(253, 239, 208, 255), new Color32(233, 239, 247, 255), new Color32(250, 233, 220, 255)
    };
    static Sprite roundedSurface;
    static readonly string[] Medals = { "PotRankGold", "PotRankSilver", "PotRankBronze" };
    static readonly Color32 RankInk = new Color32(8, 73, 166, 255);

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
        public FragmentRewards fragmentRewards;
    }
    [Serializable] sealed class FragmentRewards {
        public bool active;
        public long eligibleFrom, settlesAt;
        public FragmentTier[] tiers;
    }
    [Serializable] sealed class FragmentTier {
        public int throughRank, amount;
    }
    [Serializable] sealed class Query {
        public string kind, period;
    }

    RectTransform root, safe, design, viewport, content, periodSelection, boardContent;
    RectTransform backdrop;
    RectMask2D boardMask;
    int pendingSlide;
    GameObject results, details;
    Text stamp, message, rewardSummary;
    Button scholarship, active, month, year, retry;
    ScrollRect scroll;
    Coroutine fetch;
    UnityWebRequest transport;
    Reply shown, latestReply;
    Match3DCommonDialog rewardDialog;
    RectTransform rewardSheet;
    Reply rewardPolicyShown;
    Button rewardMonth, rewardYear;
    bool rewardAnnual;
    Coroutine rewardFetch;
    UnityWebRequest rewardTransport;
    int rewardRequest;
    string endpoint, owner;
    float nextRefresh;
    bool activeBoard, annual;
    readonly List<(PotMasterReplayAvatar avatar, string url)> pendingAvatars = new List<(PotMasterReplayAvatar, string)>();
    readonly Dictionary<string, Sprite> artwork = new Dictionary<string, Sprite>();

#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [Serializable] sealed class RankProfile : Match3DUserProfileView.WechatData {
        public int requestId;
        public bool tapped;
    }
    [DllImport("__Internal")] static extern void PotRankProfileRead(string target, int requestId, string owner);
    [DllImport("__Internal")] static extern void PotRankProfileCancel(int requestId);
    [DllImport("__Internal")] static extern void PotRankProfileBounds(int requestId, float x, float y,
        float width, float height, float screenWidth, float screenHeight);
    static int nextProfileRequest;
    int profileRequest;
    string profileOwner;
    bool profileSaved, profileSaving;
    Image profileSync;
    Text profileSyncLabel;
    readonly Vector3[] profileCorners = new Vector3[4];
    Rect profileBounds;
    Vector2Int profileScreen;
#endif

    public static PotLeaderboardView Open(Transform parent, string endpoint) {
        var rect = Rect(parent, "Pot Leaderboards", 0, 0, Width, 0);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.gameObject.AddComponent<Image>().color = new Color32(12, 53, 93, 255);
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
        var header = PotExchangeView.Art(root, "Header", 0, 0);
        backdrop = header.rectTransform;
        // The shared header includes a navy strip below the kitchen. End the photo at the divider.
        var uv = header.uvRect;
        uv.yMin += 22f / header.texture.height;
        header.uvRect = uv;
        safe = Rect(root, "Leaderboard safe area", 0, 0, Width, 0);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;
        design = Rect(safe, "Leaderboard layout", 0, 0, Width, 0);
        design.anchorMin = design.anchorMax = new Vector2(.5f, 1);
        design.pivot = new Vector2(.5f, 1);
        design.anchoredPosition = Vector2.zero;
        var tabs = Rect(design, "Board tabs", 0, 0, Width, 216);
        scholarship = BoardTab(tabs, "奖学金榜", 16, () => Select(false, annual));
        active = BoardTab(tabs, "活跃榜", 225, () => Select(true, annual));
        PotExchangeView.Art(tabs, "Divider", 0, 185);
        BuildPeriodControls();
        stamp = Caption(design, "", 18, StampTop, 564, 46, 21, new Color32(211, 229, 244, 255));
        stamp.alignment = TextAnchor.MiddleLeft;
        message = Caption(design, "", 18, ListTop + 32, 684, 65, 26, Color.white);
        retry = Control(design, "重试", 270, ListTop + 106, 180, 56, 25, Fetch);
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        profileSync = Surface(tabs, "Sync ranking profile", 478, 128, 212, 48, Blue);
        profileSyncLabel = Caption(profileSync.transform, "同步头像昵称", 0, 0, 212, 48, 21, Color.white);
        profileSyncLabel.raycastTarget = false;
        profileSync.gameObject.SetActive(false);
#endif
        boardMask = design.gameObject.AddComponent<RectMask2D>();
        boardMask.enabled = false;
        boardContent = Rect(design, "Board content", 0, 0, 0, 0);
        boardContent.anchorMin = Vector2.zero;
        boardContent.anchorMax = Vector2.one;
        BuildRewardStrip();
        PotExchangeView.SelectHeaderTab(scholarship, true, true);
        PotExchangeView.SelectHeaderTab(active, false, true);
        SelectPeriod(true);
    }

    void Select(bool nextActive, bool nextAnnual) {
        bool boardChanged = activeBoard != nextActive;
        if (!boardChanged && annual == nextAnnual) return;
        activeBoard = nextActive;
        annual = nextAnnual;
        if (boardChanged) {
            PotExchangeView.SelectHeaderTab(scholarship, !activeBoard, false);
            PotExchangeView.SelectHeaderTab(active, activeBoard, false);
        } else {
            SelectPeriod(false);
        }
        boardContent.DOKill();
        ClearResults();
        // Keep the direction until the new scores arrive, even on a slow connection.
        pendingSlide = (boardChanged ? activeBoard : annual) ? 1 : -1;
        Fetch();
    }

    void SelectPeriod(bool immediate) {
        month.interactable = annual;
        year.interactable = !annual;
        periodSelection.DOKill();
        float x = annual ? YearX : MonthX;
        if (immediate) periodSelection.anchoredPosition = new Vector2(x, 0);
        else periodSelection.DOAnchorPosX(x, PotBottomTabs.SlideDuration).SetEase(Ease.OutCubic).SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.CompleteOnDisable);
    }

    void BuildPeriodControls() {
        var periods = Rect(design, "Period tabs", 0, PeriodTop, Width, 76);
        SkinArt(periods, "Month background", "PotRankPeriodOff", MonthX, 0, 239, 76);
        SkinArt(periods, "Year background", "PotRankPeriodOff", YearX, 0, 239, 76);
        periodSelection = SkinArt(periods, "Selected period", "PotRankPeriodOn", MonthX, 0, 239, 76).rectTransform;
        month = PeriodTab(periods, "月榜", MonthX, false);
        year = PeriodTab(periods, "年榜", YearX, true);

        var rules = RewardControl(design, "规则", 596, StampTop + 2, 108, 41, 21, ShowRules);
        rules.targetGraphic.color = new Color32(35, 81, 121, 255);
        var rulesLabel = rules.GetComponentInChildren<Text>();
        rulesLabel.rectTransform.sizeDelta = new Vector2(82, 41);
        rulesLabel.color = Pale;
        Caption(rules.transform, ">", 75, 0, 20, 41, 18, Pale);
    }

    void BuildRewardStrip() {
        var strip = RewardControl(boardContent, "七档奖励", 16, RewardStripTop, 688, 55, 24, ShowFragmentRewards);
        strip.targetGraphic.color = new Color32(47, 71, 91, 255);
        var action = strip.GetComponentInChildren<Text>();
        action.rectTransform.anchoredPosition = new Vector2(498, 0);
        action.rectTransform.sizeDelta = new Vector2(148, 55);
        action.alignment = TextAnchor.MiddleRight;
        action.color = Gold;
        Caption(strip.transform, ">", 653, 0, 21, 55, 22, Gold);
        AddFragmentIcon(strip.transform, 19, 11, 25, 31);
        rewardSummary = Caption(strip.transform, "", 58, 0, 434, 55, 23, new Color32(255, 235, 198, 255));
        rewardSummary.alignment = TextAnchor.MiddleLeft;
        SetRewardSummary(null);
    }

    void SetRewardSummary(FragmentRewards rewards) {
        if (rewards?.active != true || rewards.tiers == null || rewards.tiers.Length == 0) {
            rewardSummary.text = "红包碎片奖励";
            return;
        }
        int lastRank = rewards.tiers[rewards.tiers.Length - 1].throughRank;
        rewardSummary.text = $"{(annual ? "年榜" : "月榜")}前 {lastRank} 名可获红包碎片";
    }

    Image SkinArt(Transform parent, string name, string sprite, float x, float y, float w, float h) {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        if (!artwork.TryGetValue(sprite, out var art)) artwork[sprite] = art = Resources.Load<Sprite>(Skin + sprite);
        image.sprite = art;
        image.raycastTarget = false;
        return image;
    }

    Button PeriodTab(Transform parent, string label, float x, bool nextAnnual) {
        var target = Rect(parent, label, x, 0, 239, 76);
        Caption(target, label, 0, 0, 239, 70, 34, Color.white);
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

    Button BoardTab(Transform tabs, string label, float x, Action clicked) {
        var art = PotExchangeView.Art(tabs, "TabOff", x, PotExchangeView.HeaderTabTop);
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

    static Button Control(Transform parent, string label, float x, float y, float w, float h, int size,
        Action clicked, Color? fill = null, Color? ink = null) {
        var image = Card(parent, label, x, y, w, h, fill ?? Blue);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Caption(image.transform, label, 0, 0, w, h, size, ink ?? Color.white);
        Match3DUIView.AddClickListener(button, clicked);
        return button;
    }

    static Image Card(Transform parent, string name, float x, float y, float w, float h, Color tint) {
        var image = Art(parent, name, "pot-row", x, y, w, h);
        if (image.sprite && image.sprite.border.sqrMagnitude > 0) image.type = Image.Type.Sliced;
        image.color = tint;
        return image;
    }

    static Image Surface(Transform parent, string name, float x, float y, float w, float h, Color tint) {
        if (!roundedSurface) {
            var capsule = Resources.Load<Sprite>(Skin + "PotLeaderboardCapsule");
            roundedSurface = Sprite.Create(capsule.texture, capsule.rect, new Vector2(.5f, .5f), 100,
                0, SpriteMeshType.FullRect, new Vector4(48, 47, 48, 47));
        }
        var surface = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        surface.sprite = roundedSurface;
        surface.type = Image.Type.Sliced;
        surface.pixelsPerUnitMultiplier = 4;
        surface.color = tint;
        surface.raycastTarget = false;
        return surface;
    }

    static Button RewardControl(Transform parent, string label, float x, float y, float w, float h, int size, Action click) {
        var image = Surface(parent, label, x, y, w, h, RewardPaper);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Caption(image.transform, label, 0, 0, w, h, size, RewardInk);
        Match3DUIView.AddClickListener(button, click);
        return button;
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
        var reply = EditorRewards(annual);
        reply.ready = true;
        reply.top = top;
        reply.mine = top[playerRank - 1];
        Render(reply);
        stamp.text = "编辑器示例 · " + (annual ? "年榜" : "月榜");
    }

    static Reply EditorRewards(bool forYear) {
        var now = DateTimeOffset.Now.ToOffset(TimeSpan.FromHours(8));
        var start = new DateTimeOffset(now.Year, forYear ? 1 : now.Month, 1, 0, 0, 0, now.Offset);
        var end = forYear ? start.AddYears(1) : start.AddMonths(1);
        int[] limits = { 1, 2, 3, 10, 20, 50, 100 };
        int[] amounts = { 1000, 600, 400, 200, 100, 60, 30 };
        var tiers = new FragmentTier[limits.Length];
        for (int i = 0; i < tiers.Length; i++)
            tiers[i] = new FragmentTier { throughRank = limits[i], amount = amounts[i] * (forYear ? 5 : 1) };
        return new Reply {
            ok = true,
            startAt = start.ToUnixTimeMilliseconds(),
            fragmentRewards = new FragmentRewards {
                active = true, eligibleFrom = start.ToUnixTimeMilliseconds(),
                settlesAt = end.AddHours(6).ToUnixTimeMilliseconds(), tiers = tiers
            }
        };
    }
#endif

    void OnDisable() {
        CancelProfile();
        CancelFetch();
        CloseRules();
    }

    void CancelProfile() {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        PotRankProfileCancel(profileRequest);
        profileRequest = 0;
        profileOwner = null;
        profileSaved = profileSaving = false;
        profileBounds = UnityEngine.Rect.zero;
        SetProfileSync(null);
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

    void SetProfileSync(string label) {
        profileSync.gameObject.SetActive(label != null);
        if (label != null) profileSyncLabel.text = label;
    }

    void LateUpdate() {
        var bounds = UnityEngine.Rect.zero;
        var size = new Vector2Int(Screen.width, Screen.height);
        var mask = safe.GetComponent<RectMask2D>();
        if (profileSync.gameObject.activeInHierarchy && !profileSaving && !details && (!mask || !mask.enabled)) {
            var canvas = profileSync.canvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            profileSync.rectTransform.GetWorldCorners(profileCorners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, profileCorners[0]);
            var topRight = RectTransformUtility.WorldToScreenPoint(camera, profileCorners[2]);
            bounds = UnityEngine.Rect.MinMaxRect(bottomLeft.x, size.y - topRight.y, topRight.x, size.y - bottomLeft.y);
        }
        if (bounds == profileBounds && size == profileScreen) return;
        profileBounds = bounds;
        profileScreen = size;
        PotRankProfileBounds(profileRequest, bounds.x, bounds.y, bounds.width, bounds.height, size.x, size.y);
    }

    [UnityEngine.Scripting.Preserve]
    public void OnPotRankProfile(string json) {
        RankProfile profile;
        try { profile = JsonUtility.FromJson<RankProfile>(json); }
        catch (ArgumentException) { return; }
        var account = Match3DInvitations.Instance;
        var replay = PotReplayService.Instance;
        if (!isActiveAndEnabled || profile == null || profile.requestId != profileRequest || profileSaving ||
            !account || !account.Ready || account.PlayerId != profileOwner) return;
        if (profile.tapped) Match3DFlow.Instance.HomeClick();
        if (profile.state == "unavailable") {
            SetProfileSync(null);
            return;
        }
        string nickname = profile.nickName?.Trim();
        if (profile.state != "ready" || string.IsNullOrEmpty(nickname) ||
            !Match3DUserProfileView.AllowedAvatar(profile.avatarUrl)) {
            // The native button is destroyed after a successful callback, even if the returned data is incomplete.
            if (profile.state == "ready") profileBounds = UnityEngine.Rect.zero;
            SetProfileSync("同步头像昵称");
            return;
        }
        if (!replay) {
            profileBounds = UnityEngine.Rect.zero;
            SetProfileSync("重试资料同步");
            return;
        }

        int requestedProfile = profileRequest;
        if (nickname.Length > 64) nickname = nickname.Substring(0, char.IsHighSurrogate(nickname[63]) ? 63 : 64);
        profileSaving = true;
        profileBounds = UnityEngine.Rect.zero;
        if (profile.tapped) SetProfileSync("同步中…");
        replay.SyncPublicProfile(profileOwner, nickname, profile.avatarUrl, saved => {
            if (!this || !isActiveAndEnabled || requestedProfile != profileRequest ||
                !account || !account.Ready || account.PlayerId != profileOwner) return;
            profileSaving = false;
            profileSaved = saved;
            SetProfileSync(saved ? null : "重试资料同步");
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
        using (var request = CreateRequest(account, activeBoard, annual)) {
            transport = request;
            yield return request.SendWebRequest();
            transport = null;
            if (!account || !account.Ready || account.State.inviteCode != requestedOwner) {
                owner = null;
                ClearResults();
                LoadFailed("账号已变化，请重试");
                yield break;
            }
            if (request.responseCode == 401) account.RefreshRecordLogin();
            var reply = ReadReply(request);
            if (reply?.ok != true) {
                LoadFailed(reply?.error ?? "排行加载失败，请重试");
                yield break;
            }
            fetch = null;
            nextRefresh = Time.realtimeSinceStartup + (reply.updating ? 3 : 60);
            if (!reply.ready && reply.updating) {
                SetLatestReply(reply);
                message.text = "排行更新中…";
                retry.gameObject.SetActive(true);
                yield break;
            }
            Render(reply);
        }
    }

    UnityWebRequest CreateRequest(Match3DInvitations account, bool forActive, bool forYear) {
        string json = JsonUtility.ToJson(new Query {
            kind = forActive ? "active" : "scholarship", period = forYear ? "year" : "month"
        });
        var request = new UnityWebRequest(endpoint + "/invites/pot-leaderboards", "POST") {
            uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json)),
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = 10
        };
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + account.RecordToken);
        return request;
    }

    static Reply ReadReply(UnityWebRequest request) {
        try { return JsonUtility.FromJson<Reply>(request.downloadHandler.text); }
        catch (ArgumentException) { return null; }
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
        pendingSlide = 0;
        CloseRules();
        latestReply = null;
        SetRewardSummary(null);
        ReleaseResults();
        stamp.text = "";
    }

    void ReleaseResults() {
        if (results) {
            results.SetActive(false);
            Destroy(results);
        }
        pendingAvatars.Clear();
        results = null;
        shown = null;
        content = viewport = null;
    }

    void Render(Reply reply) {
        SetLatestReply(reply);
        if (reply.mine?.rank <= 0) reply.mine = null;
        var top = reply.top ?? Array.Empty<Score>();
        var previous = shown?.top ?? Array.Empty<Score>();
        if (shown != null && shown.cutoff == reply.cutoff && shown.startAt == reply.startAt &&
            SameScore(shown.mine, reply.mine) && SameRanking(previous, top) &&
            SameFragmentRewards(shown.fragmentRewards, reply.fragmentRewards)) {
            shown = reply;
            SetStamp(reply);
            return;
        }
        float offset = content ? content.anchoredPosition.y : 0f;
        if (!rewardDialog) CloseRules();
        ReleaseResults();
        shown = reply;
        SetStamp(reply);
        message.text = "";
        results = Rect(boardContent, "Rankings", 0, 0, Width, 0).gameObject;
        if (top.Length == 0) message.text = "本期暂无成绩";

        viewport = Rect(results.transform, "Ranking scroll", 14, ListTop, CardWidth, 0);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;
        content = Rect(viewport, "Rank rows", 0, 0, CardWidth, top.Length * RowStride);
        scroll.content = content;
        for (int i = 0; i < top.Length; i++) Row(content, top[i], i * RowStride);
        scroll.onValueChanged.AddListener(_ => LoadVisibleAvatars());

        var personal = Rect(results.transform, "My ranking", 14, 0, CardWidth, CardHeight);
        personal.anchorMin = personal.anchorMax = Vector2.zero;
        personal.anchoredPosition = new Vector2(14, PersonalTop);
        results.GetComponent<RectTransform>().anchorMin = Vector2.zero;
        results.GetComponent<RectTransform>().anchorMax = Vector2.one;
        results.GetComponent<RectTransform>().offsetMin = Vector2.zero;
        results.GetComponent<RectTransform>().offsetMax = Vector2.zero;
        Row(personal, reply.mine, 0, personal: true);
        Fit();
        FitViewport();
        content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, Mathf.Max(0, content.rect.height - viewport.rect.height)));
        LoadVisibleAvatars();
        if (pendingSlide != 0) {
            PotBottomTabs.SlideContent(boardContent, boardMask, pendingSlide);
            pendingSlide = 0;
        }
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

    static bool SameFragmentRewards(FragmentRewards previous, FragmentRewards current) {
        if (previous == current) return true;
        if (previous == null || current == null || previous.active != current.active ||
            previous.eligibleFrom != current.eligibleFrom || previous.settlesAt != current.settlesAt) return false;
        var oldTiers = previous.tiers ?? Array.Empty<FragmentTier>();
        var newTiers = current.tiers ?? Array.Empty<FragmentTier>();
        if (oldTiers.Length != newTiers.Length) return false;
        for (int i = 0; i < oldTiers.Length; i++) {
            if (oldTiers[i].throughRank != newTiers[i].throughRank || oldTiers[i].amount != newTiers[i].amount) return false;
        }
        return true;
    }

    int FragmentAmount(int rank) {
        if (!ShowsRankAmounts) return 0;
        var tiers = shown.fragmentRewards.tiers;
        int tier = FindTier(tiers, rank);
        return tier < 0 ? 0 : tiers[tier].amount;
    }

    static int FindTier(FragmentTier[] tiers, int rank) {
        if (tiers == null || rank <= 0) return -1;
        for (int i = 0; i < tiers.Length; i++)
            if (rank <= tiers[i].throughRank) return i;
        return -1;
    }

    static string RankRange(int first, int last) => first == last ? $"第 {first} 名" : $"第 {first}–{last} 名";

    bool ShowsRankAmounts => shown?.fragmentRewards?.active == true && shown.fragmentRewards.tiers?.Length > 0 &&
        shown.fragmentRewards.eligibleFrom == shown.startAt;

    void SetStamp(Reply reply) {
        var start = DateTimeOffset.FromUnixTimeMilliseconds(reply.startAt).ToOffset(TimeSpan.FromHours(8));
        string period = annual ? start.ToString("yyyy 年榜") : start.ToString("yyyy-MM 月榜");
        string update = reply.updating ? " · 更新中" : reply.stale ? " · 暂未更新" : " · 今日成绩次日更新";
        stamp.text = period + (reply.cutoff > reply.startAt ? " · " + DateLabel(reply.cutoff) : "") + update;
    }

    void Fit() {
        if (!safe || !design || safe.rect.width <= 0 || safe.rect.height <= 0) return;
        float scale = Mathf.Min(safe.rect.width / Width, safe.rect.height / (ListTop + ListBottom + 2 * RowStride));
        var size = new Vector2(Width, safe.rect.height / scale);
        backdrop.sizeDelta = new Vector2(root.rect.width, 190 * scale - safe.offsetMax.y);
        if (design.sizeDelta == size && design.localScale.x == scale) return;
        design.localScale = Vector3.one * scale;
        design.sizeDelta = size;
        FitViewport();
    }

    void FitViewport() {
        if (!viewport || !design) return;
        float height = design.rect.height - ListTop - ListBottom;
        // Avoid showing just the top rim of the next card against the pinned row.
        float remainder = height % RowStride;
        if (remainder < 16f) height -= remainder;
        viewport.sizeDelta = new Vector2(CardWidth, height);
    }

    void Row(Transform parent, Score score, float y, bool personal = false) {
        var card = SkinArt(parent, personal ? "My score" : "Rank " + score.rank,
            "PotRankCard", 0, y, CardWidth, CardHeight).rectTransform;
        if (personal)
            Surface(card, "Personal background", 6, 6, CardWidth - 12, CardHeight - 12, new Color32(255, 245, 211, 255));
        if (score == null) {
            Caption(card, "我的排名", 22, 0, 156, CardHeight, 30, RankInk);
            Caption(card, "暂未上榜", 450, 0, 212, CardHeight, 28, RankInk).alignment = TextAnchor.MiddleRight;
            return;
        }

        bool medal = !personal && score.rank >= 1 && score.rank <= Medals.Length;
        if (medal) SkinArt(card, "Medal", Medals[score.rank - 1], 15, 18, 68, 85);
        else Caption(card, score.rank.ToString(CultureInfo.InvariantCulture), 8, 0, 84, CardHeight, 40, RankInk);
        Avatar(card, score, 96, 15, 90, !personal);
        int amount = medal ? FragmentAmount(score.rank) : 0;
        var name = Caption(card, personal ? "我 · " + score.nickname : score.nickname,
            208, 14, 242, amount > 0 ? 48 : 92, 32, RankInk);
        name.alignment = TextAnchor.MiddleLeft;
        if (amount > 0) {
            var prize = Rect(card, "Medal fragments", 208, 62, 236, 40);
            AddFragmentIcon(prize, 0, 4, 26, 32);
            Caption(prize, amount.ToString("N0", CultureInfo.InvariantCulture) + " 片", 35, 0, 190, 40, 24, Blue)
                .alignment = TextAnchor.MiddleLeft;
        }

        var divider = Rect(card, "Score divider", 464, 19, 2, 82).gameObject.AddComponent<Image>();
        divider.raycastTarget = false;
        divider.color = new Color32(113, 195, 249, 255);
        var scoreArea = Rect(card, "Row score", 482, 0, 190, CardHeight);
        float scoreY = activeBoard ? 15 : 34;
        SkinArt(scoreArea, "Score background", "PotRankScore", 0, scoreY, 190, 52).type = Image.Type.Sliced;
        SkinArt(scoreArea, "Crown", "PotRankCrown", 7, scoreY + 5, 50, 43);
        Caption(scoreArea, ScoreText(score), 58, scoreY, 124, 52, 30, Color.white);
        if (activeBoard)
            Caption(scoreArea, TimeText(score.activeMs), 0, 69, 190, 38, 24, RankInk);
    }

    static void AddFragmentIcon(Transform parent, float x, float y, float width, float height) {
        var icon = Rect(parent, "Fragment icon", x, y, width, height).gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>(FragmentIcon);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
    }

    void Avatar(Transform parent, Score score, float x, float y, float size, bool lazy) {
        SkinArt(parent, "Default avatar", "PotRankAvatar", x, y, size, size);
        if (!Match3DUserProfileView.AllowedAvatar(score.avatarUrl)) return;
        // Keep the PSD rim and fallback visible until the downloaded portrait is ready.
        var rect = Rect(parent, "Avatar", x + 5, y + 5, size - 10, size - 10);
        var image = rect.gameObject.AddComponent<PotAvatarGraphic>();
        image.color = Color.clear;
        image.raycastTarget = false;
        var avatar = rect.gameObject.AddComponent<PotMasterReplayAvatar>();
        if (lazy) pendingAvatars.Add((avatar, score.avatarUrl));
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
        ShowDialog(activeBoard ? "活跃榜规则" : "奖学金榜规则", text);
    }

    void ShowFragmentRewards() {
        if (details) return;
        var ui = Match3DUIView.Load("CommonDialog", root);
        details = ui.gameObject;
        rewardDialog = ui.GetComponent<Match3DCommonDialog>();
        rewardDialog.body.fontSize = 24;
        rewardDialog.body.lineSpacing = .96f;
        var tabs = Rect(rewardDialog.Panel, "Reward periods", 0, 111, 520, 50);
        tabs.anchorMin = tabs.anchorMax = new Vector2(.5f, 1);
        tabs.anchoredPosition = new Vector2(-260, -111);
        Surface(tabs, "Period background", 0, 0, 520, 50, new Color32(232, 239, 246, 255));
        rewardMonth = RewardControl(tabs, "月榜奖励", 4, 4, 254, 42, 24, () => SelectRewardPeriod(false));
        rewardYear = RewardControl(tabs, "年榜奖励", 262, 4, 254, 42, 24, () => SelectRewardPeriod(true));
        if (rewardDialog.right.targetGraphic is Image confirm) {
            confirm.sprite = Resources.Load<Sprite>("Match3D/SettingsSkinPS/image_btn_blue02");
            confirm.type = Image.Type.Simple;
            confirm.preserveAspect = true;
            confirm.color = Color.white;
            confirm.rectTransform.sizeDelta = new Vector2(224, 98);
            rewardDialog.rightLabel.rectTransform.anchoredPosition = new Vector2(0, 8);
            if (rewardDialog.rightLabel.TryGetComponent<Match3DTextStroke>(out var stroke))
                stroke.color = new Color32(0, 106, 190, 255);
        }
        SelectRewardPeriod(annual);
        Match3DModalMotion.Play(details, allowInteraction: true);
    }

    void SelectRewardPeriod(bool forYear) {
        CancelRewardFetch();
        ClearRewardSheet();
        rewardAnnual = forYear;
        StyleRewardTab(rewardMonth, !forYear);
        StyleRewardTab(rewardYear, forYear);
        if (forYear == annual && latestReply != null) {
            ShowRewardPolicy(latestReply);
            return;
        }
#if UNITY_EDITOR
        var account = Match3DInvitations.Instance;
        if (account && !string.IsNullOrEmpty(account.PotEditorPlayerId)) {
            ShowRewardPolicy(EditorRewards(forYear));
            return;
        }
#endif
        SetRewardContent("加载中…");
        rewardFetch = StartCoroutine(LoadRewardPolicy(rewardDialog, rewardRequest, activeBoard, forYear));
    }

    static void StyleRewardTab(Button tab, bool selected) {
        tab.targetGraphic.color = selected ? Color.white : Color.clear;
        tab.GetComponentInChildren<Text>().color = selected ? RewardInk : Navy;
        var colors = tab.colors;
        colors.disabledColor = Color.white;
        tab.colors = colors;
        tab.interactable = !selected;
    }

    void SetLatestReply(Reply reply) {
        latestReply = reply;
        SetRewardSummary(reply.fragmentRewards);
        if (!rewardDialog || rewardAnnual != annual) return;
        CancelRewardFetch();
        ShowRewardPolicy(reply);
    }

    IEnumerator LoadRewardPolicy(Match3DCommonDialog dialog, int requestId, bool forActive, bool forYear) {
        yield return null;
        var account = Match3DInvitations.Instance;
        bool ready = false;
        if (account) yield return account.EnsureReady(value => ready = value);
        if (!IsCurrentRewardRequest(dialog, requestId, forActive, forYear)) yield break;
        if (!ready) {
            rewardFetch = null;
            SetRewardContent("登录后可查看奖励。", true);
            yield break;
        }

        string requestedOwner = account.PlayerId;
        owner ??= requestedOwner;
        using (var request = CreateRequest(account, forActive, forYear)) {
            rewardTransport = request;
            yield return request.SendWebRequest();
            if (!IsCurrentRewardRequest(dialog, requestId, forActive, forYear)) yield break;
            rewardFetch = null;
            rewardTransport = null;
            if (Match3DInvitations.Instance != account || !account || account.PlayerId != requestedOwner) {
                CloseRules();
                yield break;
            }
            if (request.responseCode == 401) account.RefreshRecordLogin();
            var reply = ReadReply(request);
            if (request.result != UnityWebRequest.Result.Success || reply?.ok != true)
                SetRewardContent("奖励加载失败，请重试。", true);
            else
                ShowRewardPolicy(reply);
        }
    }

    bool IsCurrentRewardRequest(Match3DCommonDialog dialog, int requestId, bool forActive, bool forYear) =>
        rewardDialog && rewardDialog == dialog && requestId == rewardRequest && forActive == activeBoard && forYear == rewardAnnual;

    void CancelRewardFetch() {
        rewardRequest++;
        rewardTransport?.Abort();
        if (rewardFetch != null) StopCoroutine(rewardFetch);
        rewardTransport = null;
        rewardFetch = null;
    }

    void ShowRewardPolicy(Reply reply) {
        var rewards = reply.fragmentRewards;
        if (rewards?.tiers == null || rewards.tiers.Length == 0) {
            SetRewardContent("本期碎片奖励尚未开放。");
            return;
        }

        if (rewardPolicyShown != null && rewardPolicyShown.startAt == reply.startAt &&
            SameFragmentRewards(rewardPolicyShown.fragmentRewards, rewards)) return;
        ClearRewardSheet();
        rewardPolicyShown = reply;
        rewardDialog.body.gameObject.SetActive(false);
        const float width = 520;
        rewardSheet = Rect(rewardDialog.body.transform.parent, "Reward tiers", 0, 0, width, 0);
        float y = 0;
        Caption(rewardSheet, RewardBoardTitle(), 7, y, 330, 40, 23, Navy).alignment = TextAnchor.MiddleLeft;
        Caption(rewardSheet, "红包碎片", 332, y, 169, 40, 22, RewardInk).alignment = TextAnchor.MiddleRight;
        y += 42;
        if (!rewards.active)
            y += RewardNote($"将于北京时间 {RewardTime(rewards.eligibleFrom)} 开放。", y, 45);

        int firstRank = 1;
        foreach (var tier in rewards.tiers) {
            var fill = firstRank <= PodiumRewardRows.Length ? PodiumRewardRows[firstRank - 1] : new Color32(240, 246, 252, 255);
            var row = Surface(rewardSheet, "Reward tier " + firstRank, 0, y, width, 36, fill).transform;
            Caption(row, RankRange(firstRank, tier.throughRank), 16, 0, 255, 36, 22, Navy)
                .alignment = TextAnchor.MiddleLeft;
            AddFragmentIcon(row, 377, 8, 16, 20);
            Caption(row, $"{tier.amount} 片", 399, 0, 104, 36, 23, RewardInk)
                .alignment = TextAnchor.MiddleRight;
            firstRank = tier.throughRank + 1;
            y += 40;
        }
        y += 4;
        if (rewards.eligibleFrom > reply.startAt)
            y += RewardNote($"本期奖励单独按北京时间 {RewardTime(rewards.eligibleFrom)} 起的成绩排名。", y, 60);
        y += RewardNote($"北京时间 {RewardTime(rewards.settlesAt)} 起，按最终名次自动发放。\n到账后可在碎片明细查看。", y, 76);
        rewardSheet.gameObject.AddComponent<LayoutElement>().preferredHeight = y;
        ConfigureRewardDialog("", false);
    }

    float RewardNote(string text, float y, float height) {
        var note = Caption(rewardSheet, text, 15, y, 490, height, 20, Navy);
        note.fontStyle = FontStyle.Normal;
        note.alignment = TextAnchor.MiddleLeft;
        note.lineSpacing = .94f;
        return height;
    }

    string RewardBoardTitle() => (activeBoard ? "活跃榜" : "奖学金榜") + " · " + (rewardAnnual ? "年榜" : "月榜");

    void ClearRewardSheet() {
        rewardPolicyShown = null;
        if (!rewardSheet) return;
        rewardSheet.gameObject.SetActive(false);
        Destroy(rewardSheet.gameObject);
        rewardSheet = null;
    }

    void SetRewardContent(string text, bool retryReward = false) {
        ClearRewardSheet();
        rewardDialog.body.gameObject.SetActive(true);
        ConfigureRewardDialog(RewardBoardTitle() + "\n" + text, retryReward);
    }

    void ConfigureRewardDialog(string body, bool retryReward) {
        string action = retryReward ? "重试" : "知道了";
        Action confirm = retryReward ? () => SelectRewardPeriod(rewardAnnual) : CloseRules;
        rewardDialog.Configure("红包碎片奖励", body, "", action, CloseRules, confirm, headerHeight: 62, minBodyHeight: 420);
    }

    static string RewardTime(long millis) => DateTimeOffset.FromUnixTimeMilliseconds(millis)
        .ToOffset(TimeSpan.FromHours(8)).ToString("M 月 d 日 HH:mm", CultureInfo.InvariantCulture);

    void ShowDialog(string title, string text) {
        var ui = Match3DUIView.Load("CommonDialog", root);
        details = ui.gameObject;
        ui.GetComponent<Match3DCommonDialog>().Configure(title, text, "", "知道了", CloseRules, CloseRules);
        Match3DModalMotion.Play(details, allowInteraction: true);
    }

    void CloseRules() {
        if (!details) return;
        CancelRewardFetch();
        ClearRewardSheet();
        rewardDialog = null;
        details.SetActive(false);
        Destroy(details);
        details = null;
    }
}
