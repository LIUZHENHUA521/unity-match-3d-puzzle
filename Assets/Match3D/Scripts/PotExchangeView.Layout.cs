using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class PotExchangeView {
    const float Width = 720, NavHeight = 168, RowHeight = 144, LedgerTop = 240;
    internal const float HeaderTabTop = 110f;
    const float HeaderTabLift = 6f;
    static readonly Color32 Navy = new Color32(9, 54, 98, 255);
    static readonly Color32 Blue = new Color32(16, 91, 192, 255);
    static readonly Color32 LedgerAmountBlue = new Color32(15, 95, 202, 255);
    static readonly Color32 Pink = new Color32(239, 89, 123, 255);
    static readonly Dictionary<string, ArtFrame> frames = new Dictionary<string, ArtFrame>();
    static Texture2D art;
    static Sprite rowBackground;
    RectTransform surface, nav, navInset, listFrame, ledgerContent;
    readonly List<Match3DRewards.FragmentEntry> ledgerEntries = new List<Match3DRewards.FragmentEntry>();
    readonly List<LedgerRow> ledgerPool = new List<LedgerRow>();
    GameObject tasks, ledger;
    RectTransform panels;
    RectMask2D panelMask;
    bool pendingSlide;
    ScrollRect ledgerScroll;
    RawImage claimSkin, redeemSkin, fill;
    Button taskButton, detailButton, claim, redeem, retry;
    Text balance, claimLabel, redeemLabel, dailyCount, status, empty;
    Font font, ledgerDigits;

    static void LoadArt() {
        if (art) return;
        art = Resources.Load<Texture2D>("Match3D/PotExchangeArt");
        var layout = Resources.Load<TextAsset>("Match3D/PotExchangeArt");
        foreach (var frame in JsonUtility.FromJson<ArtLayout>(layout.text).frames) frames[frame.name] = frame;
    }

    internal static Sprite RowBackground() {
        if (rowBackground) return rowBackground;
        LoadArt();
        var row = frames["Row"];
        var bounds = new Rect(row.x, art.height - row.y - row.h, row.w, row.h);
        rowBackground = Sprite.Create(art, bounds, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(22, 22, 22, 22));
        return rowBackground;
    }

    void Build() {
        LoadArt();
        font = Match3DDefaultFont.Current;
        if (!font) font = Resources.Load<Font>("Match3D/Fonts/DefaultChinese");
        surface = Rect("Exchange Layout", transform, 0, 0, Width, 1564);
        surface.anchorMin = surface.anchorMax = new Vector2(.5f, 1);
        surface.pivot = new Vector2(.5f, 1);
        surface.anchoredPosition = Vector2.zero;

        var content = Rect("Exchange tab content", surface, 0, 0, Width, 1396);
        content.pivot = new Vector2(.5f, .5f);
        Stretch(content);
        Art(content, "Header", 0, 0);
        (taskButton, _) = ArtButton(content, "TabOn", 16, HeaderTabTop, "任务列表", 32, () => Select(false));
        (detailButton, _) = ArtButton(content, "TabOff", 225, HeaderTabTop, "碎片明细", 32, () => Select(true));
        Art(content, "Divider", 0, 185);
        var viewport = Rect("Exchange panel viewport", content, 0, 0, 0, 0);
        Stretch(viewport);
        panelMask = viewport.gameObject.AddComponent<RectMask2D>();
        panelMask.enabled = false;
        panels = Rect("Exchange panels", viewport, 0, 0, 0, 0);
        Stretch(panels);
        tasks = Rect("Tasks", panels, 0, 0, Width, 646).gameObject;
        Art(tasks.transform, "Card", 20, 240);
        Art(tasks.transform, "BigPacket", 40, 290);
        Label(tasks.transform, "10 元奖学金", 112, 284, 335, 49, 38, Pink);
        balance = Label(tasks.transform, "", 112, 332, 340, 43, 28, Blue);
        balance.resizeTextForBestFit = true;
        balance.resizeTextMinSize = 18;
        balance.resizeTextMaxSize = 28;
        Art(tasks.transform, "Track", 40, 380);
        fill = Art(tasks.transform, "Fill", 42, 382);
        (redeem, redeemSkin) = ArtButton(tasks.transform, "Redeem", 456, 294, "", 28, ConfirmExchange);
        redeemLabel = redeemSkin.GetComponentInChildren<Text>();

        Art(tasks.transform, "Heading", 22, 455);
        BuildTaskRows();

        ledger = Rect("Ledger", panels, 0, 0, Width, 1564).gameObject;
        listFrame = Rect("Scroll Frame", ledger.transform, 0, LedgerTop, Width, 600);
        listFrame.gameObject.AddComponent<RectMask2D>();
        var scrollArea = listFrame.gameObject.AddComponent<Image>();
        scrollArea.color = Color.clear;
        ledgerScroll = listFrame.gameObject.AddComponent<ScrollRect>();
        ledgerContent = Rect("Entries", listFrame, 0, 0, Width, 0);
        ledgerScroll.viewport = listFrame;
        ledgerScroll.content = ledgerContent;
        ledgerScroll.horizontal = false;
        ledgerScroll.movementType = ScrollRect.MovementType.Clamped;
        ledgerScroll.scrollSensitivity = 40;
        empty = Label(listFrame, "", 20, 10, 680, 80, 26, Color.white, TextAnchor.MiddleCenter);
        ledgerScroll.onValueChanged.AddListener(_ => RenderLedgerRows());

        status = Label(content, "", 20, 647, 532, 62, 24, Color.white);
        var retryLabel = Label(content, "刷新", 550, 647, 150, 62, 26, Color.white, TextAnchor.MiddleRight);
        retry = Hit(retryLabel.rectTransform, Retry);

        nav = Rect("Navigation", surface, 0, 1396, Width, NavHeight);
        navInset = Rect("Bottom Safe Area", nav, 0, NavHeight - 1, Width, 1);
        var navBackground = navInset.gameObject.AddComponent<Image>();
        navBackground.color = new Color32(35, 139, 217, 255);
        var honor = Hit(Rect("Honor", nav, 144, 0, 144, NavHeight), flow.PotTabClick(PotBottomTabs.Tab.Glory, flow.ShowPotGlory));
        var home = Hit(Rect("Exchange Home", nav, 288, 0, 144, NavHeight), flow.PotTabClick(PotBottomTabs.Tab.Home, flow.ClosePotExchange));
        var ranking = Hit(Rect("Ranking", nav, 432, 0, 144, NavHeight), flow.PotTabClick(PotBottomTabs.Tab.Ranking, flow.ShowPotLeaderboard));
        var team = Hit(Rect("Exchange Team", nav, 576, 0, 144, NavHeight), flow.ShowPotTeamComingSoon);
        PotBottomTabs.Attach(nav, navInset, PotBottomTabs.Tab.Exchange, null, honor, home, ranking, team).Content = content;
        Fit();
    }

    void Fit() {
        if (!surface || !nav) return;
        var root = ((RectTransform)transform).rect.size;
        if (root.x <= 0 || Screen.height <= 0) return;
        float scale = root.x / Width;
        float height = root.y / scale;
        float bottom = Mathf.Clamp(Screen.safeArea.yMin / Screen.height * height, 0, NavHeight);
        float topInset = HeaderTopInset((Screen.height - Screen.safeArea.yMax) / Screen.height * root.y, scale);
        float top = topInset / scale;
        surface.localScale = Vector3.one * scale;
        surface.anchoredPosition = Vector2.down * topInset;
        surface.sizeDelta = new Vector2(Width, height - top);
        float navTop = height - top - bottom - NavHeight;
        nav.anchoredPosition = Vector2.down * navTop;
        navInset.sizeDelta = new Vector2(Width, bottom + 1);
        float statusTop = navTop - 62;
        status.rectTransform.anchoredPosition = new Vector2(20, -statusTop);
        ((RectTransform)retry.transform).anchoredPosition = new Vector2(550, -statusTop);
        float footer = string.IsNullOrEmpty(status.text) ? 12 : 62;
        taskViewport.sizeDelta = new Vector2(Width, Mathf.Max(40, navTop - TasksTop - footer));
        float listHeight = Mathf.Max(40, navTop - LedgerTop - footer);
        if (!Mathf.Approximately(listFrame.rect.height, listHeight)) {
            listFrame.sizeDelta = new Vector2(Width, listHeight);
            RenderLedgerRows();
        }
    }

    internal static float HeaderTopInset(float safeTop, float designScale) {
        // The room artwork can extend behind the notch. Only excess inset moves the tabs down.
        return Mathf.Clamp(safeTop - 92f * designScale, 0f, 80f * designScale);
    }

    internal static void SelectHeaderTab(Button tab, bool selected, bool immediate) {
        tab.interactable = !selected;
        SetFrame((RawImage)tab.targetGraphic, selected ? "TabOn" : "TabOff");
        float y = -HeaderTabTop + (selected ? HeaderTabLift : 0);
        PotBottomTabs.SetTabHeight((RectTransform)tab.transform, y, selected, immediate);
    }

    void Render() {
        tasks.SetActive(!details);
        ledger.SetActive(details);
        balance.text = wallet == null ? "奖学金碎片  — / 1000" : $"奖学金碎片  {wallet.balance}/{Cost}";
        fill.enabled = wallet != null && wallet.balance > 0;
        if (fill.enabled) fill.rectTransform.sizeDelta = new Vector2(402 * Mathf.Clamp01(wallet.balance / (float)Cost), 12);
        bool affordable = wallet != null && wallet.balance >= Cost;
        redeem.interactable = !busy && (affordable || pendingSequence != 0);
        SetFrame(redeemSkin, redeem.interactable ? "Redeem" : "Claimed");
        redeemLabel.text = pendingSequence != 0 ? "确认原兑换" : affordable ? "兑换 10 元" :
            wallet == null ? "兑换 10 元" : $"还差 {Cost - wallet.balance} 片";
        dailyCount.text = wallet == null ? "" : "+" + wallet.dailyReward;
        bool canClaim = wallet?.canClaim == true;
        claimLabel.text = wallet == null ? "领取" : canClaim ? "领取" : "已领取";
        SetFrame(claimSkin, wallet != null && !canClaim ? "Claimed" : "Claim");
        claim.interactable = !busy && canClaim;
        RenderTaskRows();
        retry.gameObject.SetActive(!busy && !string.IsNullOrEmpty(status.text));
        empty.text = ledgerLoaded && ledgerEntries.Count == 0 ? "还没有碎片明细" : "";
        RenderLedgerRows();
        // Wait for the first ledger page, then leave pagination and wallet refreshes stationary.
        if (pendingSlide && (!details || ledgerLoaded)) {
            pendingSlide = false;
            PotBottomTabs.SlideContent(panels, panelMask, details ? 1 : -1);
        }
    }

    void ClearLedger() {
        ledgerLoaded = false;
        nextCursor = -1;
        ledgerEntries.Clear();
        ledgerScroll.StopMovement();
        ledgerContent.sizeDelta = new Vector2(Width, 0);
        ledgerContent.anchoredPosition = Vector2.zero;
        foreach (var row in ledgerPool) {
            row.Index = -1;
            row.Rect.gameObject.SetActive(false);
        }
    }

    void AppendLedgerEntries(Match3DRewards.FragmentEntry[] entries) {
        if (entries != null) ledgerEntries.AddRange(entries);
        ledgerContent.sizeDelta = new Vector2(Width, ledgerEntries.Count * RowHeight);
    }

    void RenderLedgerRows() {
        if (!details) return;
        float offset = Mathf.Clamp(ledgerContent.anchoredPosition.y, 0, Mathf.Max(0, ledgerContent.rect.height - listFrame.rect.height));
        int first = Mathf.Max(0, Mathf.FloorToInt(offset / RowHeight) - 1);
        int visible = Mathf.CeilToInt(listFrame.rect.height / RowHeight) + 3;
        int count = Mathf.Min(visible, ledgerEntries.Count - first);
        while (ledgerPool.Count < count) ledgerPool.Add(CreateLedgerRow());
        int pooled = ledgerPool.Count;
        for (int slot = 0; slot < pooled; slot++) {
            var row = ledgerPool[slot];
            int index = first + (slot - first % pooled + pooled) % pooled;
            if (index >= first + count) {
                row.Rect.gameObject.SetActive(false);
                continue;
            }
            if (row.Index != index) BindLedgerRow(row, index);
            row.Rect.gameObject.SetActive(true);
        }
    }

    LedgerRow CreateLedgerRow() {
        var artRow = Art(ledgerContent, "DetailRow", 20, 0);
        var row = new LedgerRow {Rect = artRow.rectTransform};
        row.Title = Label(row.Rect, "", 20, 18, 445, 53, 32, Blue);
        row.Date = Label(row.Rect, "", 20, 71, 280, 41, 23, Blue);
        row.Packet = Art(row.Rect, "SmallPacket", 0, 41).rectTransform;
        row.Packet.sizeDelta = new Vector2(43, 53);
        row.Amount = Label(row.Rect, "", 500, 38, 161, 58, 36, LedgerAmountBlue, TextAnchor.MiddleRight);
        // The PSD uses Source Han Sans CN Bold. The subset already contains the bold outlines.
        if (!ledgerDigits) ledgerDigits = Resources.Load<Font>("Match3D/Fonts/PotLedgerDigits");
        row.Amount.font = ledgerDigits;
        row.Amount.fontStyle = FontStyle.Normal;
        row.Amount.alignByGeometry = true;
        row.Amount.horizontalOverflow = HorizontalWrapMode.Overflow;
        return row;
    }

    void BindLedgerRow(LedgerRow row, int index) {
        var entry = ledgerEntries[index];
        row.Index = index;
        row.Rect.anchoredPosition = new Vector2(20, -index * RowHeight);
        row.Title.text = entry.kind switch {
            "login" => "每日登录", "refund" => "兑换退回", "redeem" => "兑换 10 元奖学金",
            "elementary" => "首次挑战小学局", "bachelor" => "首次挑战本科局", "elite" => "首次挑战清北局",
            "clubJoin" => "首次加入游戏圈", "clubLike" => "游戏圈点赞", "clubComment" => "游戏圈评论", "clubPost" => "游戏圈发帖",
            "recommend" => "推荐游戏", "invite" => "邀请新玩家", "community" => "玩家社区入群礼",
            "ranking" => "排行榜奖励", "replayWatch" => "观看通关回放", "replayAuthor" => "回放被观看",
            _ => "奖学金碎片"
        };
        row.Date.text = DateTimeOffset.FromUnixTimeMilliseconds(entry.createdAt).ToOffset(Beijing).ToString("yyyy-MM-dd HH:mm");
        row.Amount.text = entry.delta.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture);
        // Keep the packet next to the sign when a recycled row switches between +1 and -1000.
        var amount = row.Amount.rectTransform;
        float packetRight = amount.anchoredPosition.x + amount.rect.width - row.Amount.preferredWidth - 12;
        row.Packet.anchoredPosition = new Vector2(packetRight - row.Packet.rect.width, row.Packet.anchoredPosition.y);
    }

    sealed class LedgerRow {
        public int Index = -1;
        public RectTransform Rect, Packet;
        public Text Title, Date, Amount;
    }

    internal static RawImage Art(Transform parent, string key, float x, float y) {
        LoadArt();
        var frame = frames[key];
        var image = Rect(key, parent, x, y, frame.w, frame.h).gameObject.AddComponent<RawImage>();
        image.texture = art;
        image.raycastTarget = false;
        SetFrame(image, key);
        return image;
    }

    internal static void SetFrame(RawImage image, string key) {
        var f = frames[key];
        image.uvRect = new Rect((f.x + .5f) / art.width, 1 - (f.y + f.h - .5f) / art.height,
            (f.w - 1f) / art.width, (f.h - 1f) / art.height);
    }

    (Button, RawImage) ArtButton(Transform parent, string key, float x, float y, string caption, int size, Action action) {
        var image = Art(parent, key, x, y);
        var frame = frames[key];
        var button = Hit(image.rectTransform, action);
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        bool redeemButton = key == "Redeem";
        bool claimButton = key == "Claim";
        var label = Label(image.transform, caption, 0, 0, frame.w - (redeemButton ? 12 : 8), frame.h - 9,
            size, Color.white, TextAnchor.MiddleCenter);
        if (redeemButton || claimButton) {
            // Center the actual glyphs on the colored face, above the baked shadow.
            float faceCenter = redeemButton ? 44 : 37;
            label.rectTransform.anchoredPosition = new Vector2(0, -faceCenter);
            label.rectTransform.pivot = new Vector2(0, .5f);
            label.gameObject.AddComponent<PotButtonCaptionCenter>();
        }
        return (button, image);
    }

    static Button Hit(RectTransform rect, Action action) {
        var graphic = rect.GetComponent<Graphic>();
        if (!graphic) {
            graphic = rect.gameObject.AddComponent<Image>();
            graphic.color = Color.clear;
        }
        graphic.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        Match3DUIView.AddClickListener(button, action);
        return button;
    }

    Text Label(Transform parent, string caption, float x, float y, float w, float h,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft) {
        var label = Rect("Label", parent, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = alignment;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.color = color;
        label.text = caption;
        label.raycastTarget = false;
        return label;
    }

    static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h) {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    [Serializable] sealed class ArtLayout { public ArtFrame[] frames; }
    [Serializable] sealed class ArtFrame { public string name; public int x, y, w, h; }
}
