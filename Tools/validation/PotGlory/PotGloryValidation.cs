using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

public static class PotGloryValidation {
    const string Out = "work/pot-glory-validation/";
    const string Owner = "pot-glory-fixture-alice";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static Match3DFlow flow;
    static Match3DInvitations account;
    static Match3DHomeView home;
    static PotGloryView album;
    static Match3DUIView homeUI;
    static PotGloryView.Position saved;
    static PotLeaderboardView leaderboard;
    static Match3DCommonDialog rewardModal;
    static float leaderboardOffset;
    static int step;
    static double due;
    static string report = "";
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;

    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Flags).SetValue(obj, value);
    static object Get(object obj, string name) => obj.GetType().GetField(name, Flags).GetValue(obj);
    static void Check(bool ok, string message) {
        if (!ok) throw new Exception(message);
        report += "PASS " + message + "\n";
    }

    public static void Run() {
        PotGloryBuilder.Build();
        Directory.CreateDirectory(Out);
        oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        EditorApplication.update += Tick;
        due = EditorApplication.timeSinceStartup + 3;
        EditorApplication.isPlaying = true;
    }

    static PotGloryRow[] Rows() => album.content.GetComponentsInChildren<PotGloryRow>();
    static PotCertificateView Detail() => ((RectTransform)Get(flow, "modal")).GetComponent<PotCertificateView>();
    static PotGloryView Album() => home.GetComponentInChildren<PotGloryView>();
    static void Tick() {
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < due) return;
        try {
            switch (step++) {
                case 0:
                    new GameObject("Event System fixture", typeof(EventSystem));
                    flow = new GameObject("Pot glory fixture").AddComponent<Match3DFlow>();
                    flow.enabled = false;
                    flow.library = Resources.Load<Match3DTheme>("Match3D/ThemeLibrary");
                    ((CanvasGroup)Get(flow, "startupInput")).interactable = true;
                    Set(flow, "effects", flow.gameObject.AddComponent<AudioSource>());
                    flow.gameObject.AddComponent<AudioListener>();
                    Set(flow, "<ScreenName>k__BackingField", "home");
                    var page = (RectTransform)Get(flow, "page");
                    foreach (Transform child in page) child.gameObject.SetActive(false);
                    home = Match3DHomeView.Create(flow, page);
                    homeUI = home.GetComponent<Match3DUIView>();
                    CheckTabs(homeUI.Get<RectTransform>("Pot Home Tabs"), PotBottomTabs.Tab.Home);
                    account = new GameObject("Account fixture").AddComponent<Match3DInvitations>();
                    account.enabled = false;
                    var service = new GameObject("Glory transport fixture").AddComponent<PotReplayService>();
                    Set(service, "endpoint", File.ReadAllText(Out + "endpoint").Trim());
                    Set(flow, "endpoint", File.ReadAllText(Out + "endpoint").Trim());
                    typeof(PotReplayService).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, service);
                    CheckEditorLogin();
                    Set(account, "<State>k__BackingField", new Match3DInvitations.Reply { inviteCode = Owner });
                    Set(account, "token", "fixture");
                    PlayerPrefs.DeleteKey("pot.glory.seen." + Owner);
                    CheckSound(homeUI.Get<Button>("Tab Glory"), true, "honor tab plays the game click");
                    album = Album();
                    CheckEntering(album.safeContent, -1, "honor");
                    break;
                case 1:
                    Check(album && Rows().Length == 10, "first page fetched through HTTP");
                    CheckSettled(album.safeContent, "honor");
                    CheckTabs(homeUI.Get<RectTransform>("Pot Home Tabs"), PotBottomTabs.Tab.Glory);
                    Check(homeUI.Get<Button>("Tab Home").IsInteractable() && !homeUI.Get<Button>("Tab Glory").IsInteractable(), "bottom navigation stays visible and selects honor");
                    CheckSound(homeUI.Get<Button>("Tab Glory"), false, "selected honor tab is silent");
                    var first = Rows()[0];
                    var labels = first.GetComponentsInChildren<Text>();
                    Check(labels.Any(t => t.text == "POT-fixture0") && labels.Any(t => t.text == "清北局毕业奖状") &&
                          labels.Any(t => t.text == "3分28秒"), "full certificate shows tier, number and duration");
                    Check(Rows()[1].GetComponentsInChildren<Text>().Any(t => t.text == "本科局毕业奖状"), "bachelor uses matching certificate");
                    Check(first.transform.Find("Certificate card/Stamp").GetComponent<Image>().sprite, "card includes issued seal");
                    Check(first.badge.activeSelf && first.GetComponentsInChildren<Button>().Length == 1, "card shows new badge and provides one tap target");
                    Capture("glory-long", 720, 1564);
                    Capture("glory-short", 720, 1280, checkCorners: true);
                    Capture("glory-narrow", 411, 890, 24);
                    Capture("glory-wide", 1080, 2340, 90);
                    Capture("glory-tablet", 768, 1024);
                    Capture("glory-safe-area", 820, 1792, 68, 96);
                    Capture("glory-deep-inset", 820, 1792, 68, 152);
                    CheckSound(album.more, true, "load more plays the game click");
                    break;
                case 2:
                    Check(Rows().Length == 12 && !album.more.gameObject.activeSelf, "pagination appends without duplicates");
                    Canvas.ForceUpdateCanvases();
                    album.scroll.verticalNormalizedPosition = .75f;
                    saved = album.SavePosition();
                    Check(saved.offset > 0, "album is scrolled before opening detail");
                    CheckSound(Rows()[2].certificate, true, "award card plays the game click");
                    CheckDetailEntrance();
                    return;
                case 3:
                    var detail = Detail();
                    CheckDetailSettled(detail);
                    Check(detail.number.text == "POT-fixture2" && detail.buttonLabel.text == "查看回放" &&
                          detail.actions.GetComponentsInChildren<Button>().Length == 1 && !detail.status.gameObject.activeSelf,
                          "detail opens the matching award and shows only the replay button");
                    Check(!detail.claim.IsInteractable(), "unavailable replay is disabled");
                    CheckSound(() => Tap(detail.claim.GetComponent<RectTransform>(), new Vector2(.5f, .5f), detail.claim), false, "disabled replay stays silent and does not dismiss");
                    CheckSound(() => Tap(detail.card, new Vector2(.5f, .5f), detail.GetComponent<Button>()), true, "tapping the enlarged award returns with click audio");
                    Check(Album() == album && Rows().Length == 12 && Mathf.Abs(album.SavePosition().offset - saved.offset) < 1, "back keeps pages and scroll offset");
                    Check(!Rows()[0].badge.activeSelf, "opening a certificate clears the new badge");
                    Press(Rows()[0].certificate);
                    CheckDetailEntrance();
                    return;
                case 4:
                    detail = Detail();
                    CheckDetailSettled(detail);
                    Capture("glory-detail", 720, 1280, checkCorners: true);
                    var replay = detail.claim;
                    Check(replay.IsInteractable(), "ready replay is only available in detail");
                    CheckSound(() => Tap(replay.GetComponent<RectTransform>(), new Vector2(.5f, .5f), replay), true, "watch replay plays the game click");
                    Check(!replay.IsInteractable(), "in-flight replay cannot start twice");
                    break;
                case 5:
                    detail = Detail();
                    Check(detail.claim.IsInteractable(), "failed download re-enables replay in detail");
                    CheckSound(() => Tap((RectTransform)detail.transform, new Vector2(.1f, .9f), detail.GetComponent<Button>()), true, "tapping blank backdrop returns with click audio");
                    Check(Get(flow, "modal") == null, "blank backdrop dismisses detail");
                    Press(homeUI.Get<Button>("Tab Home"));
                    typeof(Match3DFlow).GetMethod("ShowPotGlory", Flags, null, new[] { typeof(PotGloryView.Position) }, null).Invoke(flow, new object[] { saved });
                    album = Album();
                    break;
                case 6:
                    Check(Rows().Length == 12 && Mathf.Abs(album.SavePosition().offset - saved.offset) < 1, "replay return restores loaded awards and scroll offset");
                    CheckSound(homeUI.Get<Button>("Tab Home"), true, "home tab leaves honor with the game click");
                    Check(!Album() && !homeUI.Get<Button>("Tab Home").IsInteractable(), "home page restores its normal bottom navigation");
                    CheckEntering(homeUI.Get<RectTransform>("Safe content"), 1, "home");
                    File.WriteAllText(Out + "mode", "error");
                    Press(homeUI.Get<Button>("Tab Glory"));
                    album = Album();
                    CheckEntering(album.safeContent, -1, "honor after immediately leaving home");
                    break;
                case 7:
                    CheckSettled(homeUI.Get<RectTransform>("Safe content"), "interrupted home transition");
                    Check(album.retry.gameObject.activeSelf && Rows().Length == 0, "HTTP error offers retry");
                    File.WriteAllText(Out + "mode", "empty");
                    CheckSound(album.retry, true, "retry plays the game click");
                    break;
                case 8:
                    Check(album.status.text.Contains("还没有") && Rows().Length == 0, "empty collection shows how to earn first award");
                    Capture("glory-empty", 720, 1564);
                    Press(homeUI.Get<Button>("Tab Home"));
                    File.WriteAllText(Out + "mode", "ready");
                    Press(homeUI.Get<Button>("Tab Glory"));
                    album = Album();
                    break;
                case 9:
                    Press(Rows()[0].certificate);
                    Set(account, "<State>k__BackingField", new Match3DInvitations.Reply { inviteCode = "bob" });
                    break;
                case 10:
                    Check(!Album() && Get(flow, "modal") == null, "account switch dismisses album and its detail");
                    Press(homeUI.Get<Button>("Tab Ranking"));
                    CheckEntering((RectTransform)home.GetComponentInChildren<PotLeaderboardView>().transform.Find("Leaderboard safe area"), 1, "ranking");
                    break;
                case 11:
                    leaderboard = home.GetComponentInChildren<PotLeaderboardView>();
                    Check(leaderboard && HasLabel(leaderboard, "HTTP fixture player"), "ranking tab loads authenticated HTTP results");
                    Check(HasLabel(leaderboard, "1,000 片"), "leaderboard shows reward policy received from the HTTP endpoint");
                    CheckRankRows();
                    Capture("pot-ranking-overview", 720, 1280, ranking:leaderboard);
                    Capture("pot-ranking-narrow", 411, 890, 24, 52, leaderboard);
                    var medalAmounts = leaderboard.GetComponentsInChildren<Text>()
                        .Where(label => label.transform.parent.name == "Medal fragments").ToArray();
                    Check(medalAmounts.Length == 3 && medalAmounts.All(label => label.cachedTextGenerator.characterCountVisible > 0),
                        "all three medal reward numbers produce visible glyphs");
                    Capture("pot-ranking-safe-area", 820, 1792, 68, 152, leaderboard);
                    var fullPeriod = JsonUtility.ToJson(Get(leaderboard, "shown"));
                    RenderRanking(fullPeriod, SetMidPeriodLaunch);
                    Capture("pot-ranking-mid-period", 720, 1280, ranking:leaderboard);
                    RenderRanking(fullPeriod);
                    Canvas.ForceUpdateCanvases();
                    var rankingScroll = (ScrollRect)Get(leaderboard, "scroll");
                    rankingScroll.verticalNormalizedPosition = 0;
                    Canvas.ForceUpdateCanvases();
                    var last = (RectTransform)rankingScroll.content.Find("Rank 100");
                    var lastBottom = rankingScroll.viewport.InverseTransformPoint(last.TransformPoint(last.rect.min));
                    Check(lastBottom.y >= rankingScroll.viewport.rect.yMin - .1f &&
                          lastBottom.y + last.rect.height <= rankingScroll.viewport.rect.yMax + .1f,
                        "last ranking card is fully visible at the scroll limit");
                    rankingScroll.verticalNormalizedPosition = .8f;
                    leaderboardOffset = rankingScroll.content.anchoredPosition.y;
                    Press(RankButton(leaderboard, "七档奖励"));
                    rewardModal = leaderboard.GetComponentInChildren<Match3DCommonDialog>();
                    Check(((Image)rewardModal.right.targetGraphic).sprite ==
                          Resources.Load<Sprite>("Match3D/SettingsSkinPS/image_btn_blue02"),
                        "reward confirmation uses the game's blue button artwork");
                    Check(HasRewardTier(rewardModal, 51, "第 51–100 名", "30 片"), "monthly modal reads all seven reward tiers");
                    Check(rewardModal.GetComponent<Match3DModalMotion>().Playing, "reward dialog starts its entrance animation");
                    break;
                case 12:
                    Check(!rewardModal.GetComponent<Match3DModalMotion>().Playing &&
                          rewardModal.transform.Find("Modal motion").localScale == Vector3.one,
                        "reward entrance settles at full size");
                    var rankingScrollSettled = (ScrollRect)Get(leaderboard, "scroll");
                    Capture("pot-ranking-rewards", 720, 1280, ranking:leaderboard);
                    var bodyScroll = rewardModal.body.GetComponentInParent<ScrollRect>();
                    Check(bodyScroll.content.rect.height <= bodyScroll.viewport.rect.height + 1,
                        "all monthly tiers and settlement notes fit the reward dialog on a short screen");
                    leaderboardOffset = rankingScrollSettled.content.anchoredPosition.y;
                    File.WriteAllText(Out + "mode", "rank-year-slow");
                    CheckSound(RankButton(rewardModal, "年榜奖励"), true, "reward year tab plays the game click");
                    Check(RewardCopy(rewardModal).Contains("加载中…") && !RewardCopy(rewardModal).Contains("30 片"),
                        "changing dialog periods clears old tiers while loading");
                    CheckSound(RankButton(rewardModal, "年榜奖励"), false, "selected reward period stays silent");
                    break;
                case 13:
                    Check(RewardCopy(rewardModal).Contains("年榜") && RewardCopy(rewardModal).Contains("150 片") &&
                          RewardCopy(rewardModal).Contains("将于北京时间") && RewardCopy(rewardModal).Contains("单独按北京时间"),
                        "annual modal shows scheduled tiers while the annual ranking snapshot updates");
                    var current = JsonUtility.ToJson(Get(leaderboard, "shown"));
                    RenderRanking(current.Replace("HTTP fixture player", "Synced WeChat player"));
                    Check(HasLabel(leaderboard, "Synced WeChat player"), "ranking redraws profiles even when the daily scores are unchanged");
                    Check(leaderboard.GetComponentInChildren<Match3DCommonDialog>() == rewardModal &&
                          !RankButton(rewardModal, "年榜奖励").interactable &&
                          Mathf.Abs(((RectTransform)Get(leaderboard, "content")).anchoredPosition.y - leaderboardOffset) < 1,
                        "background ranking refresh preserves the reward modal, selected period and scroll offset");
                    CheckSound(RankButton(rewardModal, "月榜奖励"), false, "reward month switch respects sound settings", false);
                    File.WriteAllText(Out + "mode", "rank-year-error");
                    Press(RankButton(rewardModal, "年榜奖励"));
                    break;
                case 14:
                    Check(RewardCopy(rewardModal).Contains("奖励加载失败") && rewardModal.rightLabel.text == "重试",
                        "alternate period transport failure offers retry");
                    File.WriteAllText(Out + "mode", "rank-year-empty");
                    CheckSound(rewardModal.right, true, "reward retry plays the game click");
                    break;
                case 15:
                    Check(RewardCopy(rewardModal).Contains("本期碎片奖励尚未开放") && RewardCopy(rewardModal).Contains("年榜"),
                        "successful annual response without policy shows the unavailable state");
                    Press(RankButton(rewardModal, "月榜奖励"));
                    File.WriteAllText(Out + "mode", "rank-year-long");
                    Press(RankButton(rewardModal, "年榜奖励"));
                    break;
                case 16:
                    Press(rewardModal.close);
                    Press(RankButton(leaderboard, "七档奖励"));
                    rewardModal = leaderboard.GetComponentInChildren<Match3DCommonDialog>();
                    Check(RewardCopy(rewardModal).Contains("月榜") && RewardCopy(rewardModal).Contains("30 片"),
                        "reopening the modal resets comparison to the current board period");
                    Press(RankButton(rewardModal, "年榜奖励"));
                    Press(RankButton(rewardModal, "月榜奖励"));
                    break;
                case 17:
                    Check(RewardCopy(rewardModal).Contains("月榜") && RewardCopy(rewardModal).Contains("30 片") &&
                          !RewardCopy(rewardModal).Contains("150 片"), "cancelled year replies cannot overwrite the reopened monthly dialog");
                    Check(!RankButton(leaderboard, "月榜").interactable, "comparison keeps the underlying ranking period");
                    CheckRewardEdgeStates();
                    File.WriteAllText(Out + "mode", "ready");
                    Press(rewardModal.close);
                    CheckSound(RankButton(leaderboard, "活跃榜"), false, "activity switch respects muted effects", false);
                    Check((int)Get(leaderboard, "pendingSlide") == 1 && !((RectMask2D)Get(leaderboard, "boardMask")).enabled,
                        "activity entrance waits for HTTP results");
                    break;
                case 18:
                    Check(HasLabel(leaderboard, "800 天") && (int)Get(leaderboard, "pendingSlide") == 0 &&
                          ((RectTransform)Get(leaderboard, "boardContent")).anchoredPosition == Vector2.zero &&
                          !((RectMask2D)Get(leaderboard, "boardMask")).enabled, "HTTP activity results settle after sliding in");
                    Press(RankButton(leaderboard, "七档奖励"));
                    Set(account, "<State>k__BackingField", new Match3DInvitations.Reply { inviteCode = "charlie" });
                    break;
                case 19:
                    Check(!leaderboard.GetComponentInChildren<Match3DCommonDialog>(), "account switch closes the reward dialog");
                    CheckTabs(homeUI.Get<RectTransform>("Pot Home Tabs"), PotBottomTabs.Tab.Ranking);
                    new GameObject("Exchange fixture").AddComponent<Match3DRewards>().Initialize(File.ReadAllText(Out + "endpoint").Trim());
                    Press(homeUI.Get<Button>("Tab Exchange"));
                    CheckEntering((RectTransform)((RectTransform)Get(flow, "modal")).Find("Exchange Layout/Exchange tab content"), -1, "exchange");
                    break;
                case 20:
                    var wallet = ((RectTransform)Get(flow, "modal")).GetComponent<PotExchangeView>();
                    var task = (Button)Get(wallet, "taskButton");
                    var ledgerButton = (Button)Get(wallet, "detailButton");
                    var panels = (RectTransform)Get(wallet, "panels");
                    var mask = (RectMask2D)Get(wallet, "panelMask");
                    Check(!mask.enabled && panels.anchoredPosition == Vector2.zero && ((Text)Get(wallet, "balance")).text.Contains("128"),
                        "exchange opens with a stationary task panel and wallet balance");
                    CheckSound(task, false, "selected task tab stays silent");
                    CheckSound(ledgerButton, true, "ledger tab plays the game click");
                    Check((bool)Get(wallet, "pendingSlide") && !mask.enabled, "ledger slide waits for the first page");
                    CheckSound(ledgerButton, false, "selected ledger tab stays silent");
                    CheckSound(task, true, "task tab plays the game click");
                    Check(mask.enabled && panels.anchoredPosition.x < 0, "tasks enter from the left while the ledger is loading");
                    CheckSound(ledgerButton, false, "ledger switch respects muted effects", false);
                    Check(!mask.enabled && panels.anchoredPosition == Vector2.zero, "switching back cancels the unfinished task slide");
                    break;
                case 21:
                    var exchange = ((RectTransform)Get(flow, "modal")).GetComponent<PotExchangeView>();
                    Check(exchange, "exchange tab opens wallet");
                    var taskTab = (RectTransform)((Button)Get(exchange, "taskButton")).transform;
                    var ledgerTab = (RectTransform)((Button)Get(exchange, "detailButton")).transform;
                    Check(ledgerTab.anchoredPosition.y > taskTab.anchoredPosition.y && !(bool)Get(exchange, "pendingSlide") &&
                          !((RectMask2D)Get(exchange, "panelMask")).enabled &&
                          ((RectTransform)Get(exchange, "panels")).anchoredPosition == Vector2.zero &&
                          exchange.GetComponentsInChildren<Text>().Any(label => label.text == "+100"),
                        "delayed ledger rows settle under the raised ledger tab after rapid switches");
                    var exchangeTabs = exchange.GetComponentInChildren<PotBottomTabs>();
                    CheckTeamNotice(exchangeTabs.transform.Find("Exchange Team").GetComponent<Button>());
                    Check((RectTransform)Get(flow, "modal") == exchange.transform, "team keeps the exchange wallet open");
                    CheckTabs((RectTransform)exchangeTabs.transform, PotBottomTabs.Tab.Exchange);
                    Press(exchangeTabs.transform.Find("Exchange Home").GetComponent<Button>());
                    CheckEntering(homeUI.Get<RectTransform>("Safe content"), 1, "home from exchange overlay");
                    break;
                case 22:
                    CheckTabs(homeUI.Get<RectTransform>("Pot Home Tabs"), PotBottomTabs.Tab.Home);
                    var team = homeUI.Get<Button>("Tab Team");
                    CheckSound(() => CheckTeamNotice(team), true, "team plays the click sound");
                    CheckSound(team, false, "team respects the sound setting", effectsEnabled: false);
                    team.interactable = false;
                    CheckSound(team, false, "disabled team button is silent");
                    team.interactable = true;
                    Check(flow.ScreenName == "home" && !homeUI.Get<Button>("Tab Home").interactable,
                        "team keeps home selected");
                    flow.ShowCollection();
                    break;
                case 23:
                    Check(flow.ScreenName == "collection", "existing collection screen still opens directly");
                    var collectionTabs = UnityEngine.Object.FindObjectOfType<PotBottomTabs>();
                    CheckTabs((RectTransform)collectionTabs.transform, PotBottomTabs.Tab.Collection);
                    Finish(null);
                    return;
            }
            due = EditorApplication.timeSinceStartup + 1.5;
        } catch (Exception error) { Finish(error); }
    }

    static void CheckEntering(RectTransform content, int direction, string name) {
        var motion = (RectTransform)content.Find("Tab content slide");
        Check(motion && motion.anchoredPosition.x * direction > 0 && Mathf.Approximately(motion.anchoredPosition.y, 0) &&
              content.GetComponent<RectMask2D>().enabled, name + " slides in from the " + (direction < 0 ? "left" : "right"));
    }

    static void CheckSettled(RectTransform content, string name) {
        var motion = (RectTransform)content.Find("Tab content slide");
        Check(motion && motion.anchoredPosition == Vector2.zero && !content.GetComponent<RectMask2D>().enabled,
            name + " content returns to its layout position");
    }

    static void CheckEditorLogin() {
        const string preference = Match3DInvitations.PotEditorPlayerIdPreference;
        const string simulated = "pot-test-123";
        string original = EditorPrefs.HasKey(preference) ? EditorPrefs.GetString(preference) : null;
        string endpoint = File.ReadAllText(Out + "endpoint").Trim();
        try {
            EditorPrefs.SetString(preference, "   ");
            account.Initialize(endpoint);
            Press(homeUI.Get<Button>("Tab Glory"));
            Check(Album().status.text.Contains("请先完成登录"), "blank editor player ID keeps honor logged out");
            Press(homeUI.Get<Button>("Tab Home"));

            EditorPrefs.SetString(preference, "  " + simulated + "  ");
            account.Initialize(endpoint);
            Check(account.PlayerId == simulated && !account.Ready && string.IsNullOrEmpty(account.RecordToken),
                "editor login trims the ID and leaves server authentication unavailable");
            var profile = UnityEngine.Object.Instantiate(Resources.Load<Match3DUserProfileView>("Match3D/UI/UserProfile"));
            profile.Connect(account);
            try {
                Check(profile.userId.text == simulated && profile.copy.interactable, "profile displays the simulated ID");
                Press(homeUI.Get<Button>("Tab Glory"));
                Check(Album().status.text.Contains("暂无本地通关奖状") && !Album().retry.gameObject.activeSelf,
                    "honor opens its local empty state with an editor login");
                Press(homeUI.Get<Button>("Tab Ranking"));
                var ranking = home.GetComponentInChildren<PotLeaderboardView>();
                Check(HasLabel(ranking, "编辑器示例 · 月榜") && HasLabel(ranking, "¥30.00") &&
                      HasLabel(ranking, "我 · 模拟玩家"), "editor scholarship month displays medal and personal rank");
                var buttons = ranking.GetComponentsInChildren<Button>();
                var rewardsButton = buttons.Single(button => button.name == "七档奖励");
                Check(HasLabel(ranking, "1,000 片") && HasLabel(ranking, "月榜前 100 名可获奖学金碎片"),
                    "monthly medal and reward strip show the monthly policy");
                CheckSound(rewardsButton, true, "fragment rewards button plays the game click");
                var rewardsDialog = ranking.GetComponentInChildren<Match3DCommonDialog>();
                Check(RewardCopy(rewardsDialog).Contains("奖学金榜 · 月榜") && HasRewardTier(rewardsDialog, 51, "第 51–100 名", "30 片") &&
                    RewardCopy(rewardsDialog).Contains("按最终名次自动发放"), "monthly rewards explain tiers and settlement");
                CheckSound(rewardsDialog.right, true, "fragment rewards confirmation plays the game click");
                CheckSound(rewardsButton, false, "fragment rewards respect the sound setting", effectsEnabled: false);
                rewardsDialog = ranking.GetComponentInChildren<Match3DCommonDialog>();
                CheckSound(rewardsDialog.close, true, "fragment rewards close plays the game click");
                rewardsButton.interactable = false;
                CheckSound(rewardsButton, false, "disabled fragment rewards button stays silent");
                Check(!ranking.GetComponentInChildren<Match3DCommonDialog>(), "disabled fragment rewards button does not open a dialog");
                rewardsButton.interactable = true;
                var board = (RectTransform)Get(ranking, "boardContent");
                var mask = (RectMask2D)Get(ranking, "boardMask");
                var capsule = (RectTransform)Get(ranking, "periodSelection");
                var scholarship = (RectTransform)RankButton(ranking, "奖学金榜").transform;
                var activity = (RectTransform)RankButton(ranking, "活跃榜").transform;
                Check(!mask.enabled && board.anchoredPosition == Vector2.zero, "initial results do not replay the page entrance");
                CheckSound(buttons.Single(button => button.name == "年榜"), true, "year tab plays the game click");
                DG.Tweening.DOTween.Goto(capsule, .06f, true);
                Check(capsule.anchoredPosition.x > 109 && capsule.anchoredPosition.x < 373 &&
                      mask.enabled && board.anchoredPosition.x > 0, "annual capsule and results slide from the month selection");
                CheckSound(RankButton(ranking, "年榜"), false, "selected year tab stays silent");
                Check(HasLabel(ranking, "编辑器示例 · 年榜") && HasLabel(ranking, "¥240.00"),
                    "editor scholarship year displays different scores");
                CheckSound(buttons.Single(button => button.name == "活跃榜"), true, "activity tab plays the game click");
                DG.Tweening.DOTween.Complete(capsule);
                DG.Tweening.DOTween.Complete(activity);
                DG.Tweening.DOTween.Complete(scholarship);
                Check(activity.anchoredPosition.y > scholarship.anchoredPosition.y && capsule.anchoredPosition.x == 373 &&
                      board.anchoredPosition.x > 0 && mask.enabled, "activity lifts and slides in without interrupting the year selection");
                CheckSound(RankButton(ranking, "活跃榜"), false, "selected activity tab stays silent");
                Check(HasLabel(ranking, "编辑器示例 · 年榜") && HasLabel(ranking, "96 天") && HasLabel(ranking, "288 分钟"),
                    "editor activity year keeps the selected period and displays duration");
                CheckActivityRow((RectTransform)((RectTransform)Get(ranking, "content")).GetChild(0), "Row score");
                var personal = ((RectTransform)Get(ranking, "viewport")).parent.Find("My ranking");
                CheckActivityRow((RectTransform)personal.Find("My score"), "Row score");
                Press(RankButton(ranking, "规则"));
                var rules = ranking.GetComponentInChildren<Match3DCommonDialog>();
                Check(rules.title.text == "活跃榜规则" && rules.GetComponent<Match3DModalMotion>().Playing,
                    "activity rules use the same entrance animation");
                CheckSound(rules.close, true, "rules can close with a click during entrance");
                Check(HasLabel(ranking, "5,000 片") && HasLabel(ranking, "年榜前 100 名可获奖学金碎片"),
                    "annual medal shows five times the monthly rewards and the strip follows the selected period");
                Press(rewardsButton);
                rewardsDialog = ranking.GetComponentInChildren<Match3DCommonDialog>();
                Check(RewardCopy(rewardsDialog).Contains("活跃榜 · 年榜") && HasRewardTier(rewardsDialog, 51, "第 51–100 名", "150 片"),
                    "annual activity rewards display their matching tiers");
                Press(rewardsDialog.close);
                CheckSound(buttons.Single(button => button.name == "月榜"), true, "month tab plays the game click");
                Check(board.anchoredPosition.x < 0 && mask.enabled, "month results slide in from the left");
                DG.Tweening.DOTween.Goto(capsule, .05f, true);
                Press(RankButton(ranking, "年榜"));
                Press(RankButton(ranking, "月榜"));
                DG.Tweening.DOTween.Complete(capsule);
                DG.Tweening.DOTween.Complete(board);
                Check(capsule.anchoredPosition.x == 109 && board.anchoredPosition == Vector2.zero && !mask.enabled,
                    "rapid period changes settle on the final selection without a residual mask");
                Check(HasLabel(ranking, "编辑器示例 · 月榜") && HasLabel(ranking, "12 天"),
                    "editor activity month switches scores");
                DG.Tweening.DOTween.Complete(ranking.transform.Find("Leaderboard safe area/Tab content slide"));
                var bar = homeUI.Get<RectTransform>("Pot Home Tabs");
                DG.Tweening.DOTween.Complete(bar.Find("Tab artwork/Icon Home"));
                DG.Tweening.DOTween.Complete(bar.Find("Tab artwork/Icon Ranking"));
                Capture("pot-activity-ranking", 720, 1564, ranking: ranking);
                CheckSound(buttons.Single(button => button.name == "月榜"), false, "selected month tab stays silent");
                CheckSound(RankButton(ranking, "奖学金榜"), true, "scholarship tab plays the game click");
                Check(board.anchoredPosition.x < 0 && mask.enabled, "scholarship slides in from the left");
                CheckSound(RankButton(ranking, "奖学金榜"), false, "selected scholarship tab stays silent");
                Press(homeUI.Get<Button>("Tab Home"));
            } finally {
                UnityEngine.Object.DestroyImmediate(profile.gameObject);
            }
            EditorPrefs.DeleteKey(preference);
            account.Initialize(endpoint);
            Check(account.PlayerId == null, "clearing the editor ID restores logged-out startup");
        } finally {
            if (original == null) EditorPrefs.DeleteKey(preference);
            else EditorPrefs.SetString(preference, original);
        }
    }

    static bool HasLabel(PotLeaderboardView ranking, string value) =>
        ranking.GetComponentsInChildren<Text>().Any(label => label.text == value);

    static void CheckActivityRow(RectTransform card, string scorePath) {
        var texts = card.Find(scorePath).GetComponentsInChildren<Text>();
        Check(texts.Length == 2 && texts[0].text.EndsWith(" 天") && texts[1].text.EndsWith(" 分钟") &&
              texts[0].rectTransform.anchoredPosition.y - texts[0].rectTransform.rect.height >= texts[1].rectTransform.anchoredPosition.y,
            card.name + " separates active days and play duration");
    }

    static string RewardCopy(Match3DCommonDialog dialog) =>
        string.Join("\n", dialog.GetComponentsInChildren<Text>().Select(label => label.text));

    static bool HasRewardTier(Match3DCommonDialog dialog, int firstRank, string ranks, string amount) {
        var labels = dialog.GetComponentsInChildren<RectTransform>()
            .Single(tier => tier.name == "Reward tier " + firstRank).GetComponentsInChildren<Text>();
        return labels.Any(label => label.text == ranks) && labels.Any(label => label.text == amount);
    }

    static Button RankButton(Component parent, string name) =>
        parent.GetComponentsInChildren<Button>().Single(button => button.name == name);

    static void CheckRankRows() {
        var rows = (RectTransform)Get(leaderboard, "content");
        Check(rows.childCount == 100 && rows.Cast<RectTransform>().Select((row, i) => row.name == $"Rank {i + 1}" &&
                  row.anchoredPosition.y == -132f * i && row.GetComponent<Image>().sprite.name == "PotRankCard").All(ok => ok),
            "ranking lists places 1 to 100 continuously on the artist's cards");
        var medals = new[] { "PotRankGold", "PotRankSilver", "PotRankBronze" };
        Check(rows.Cast<RectTransform>().Take(3).Select((row, i) => row.Find("Medal").GetComponent<Image>().sprite.name == medals[i]).All(ok => ok),
            "the first three scrolling cards carry gold, silver and bronze medals");
        Check(rows.Cast<RectTransform>().Skip(3).All(row => !row.Find("Medal") &&
              row.GetComponentsInChildren<Text>().All(label => !label.text.Contains("片"))),
            "ordinary rows show scores without medals or reward amounts");
        Check(rows.Cast<RectTransform>().All(row => row.Find("Row score/Crown").GetComponent<Image>().sprite &&
              row.Find("Row score/Score background").GetComponent<Image>().sprite),
            "all scores use the crown and blue badge artwork");
        var mine = rows.parent.parent.Find("My ranking").GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
        Check(mine.Contains("12") && mine.Contains("¥7.12") && mine.Contains("我 · 玩家 12") &&
            mine.All(label => !label.Contains("片")), "pinned personal card shows rank, name and score");
        Check(HasLabel(leaderboard, "月榜前 100 名可获奖学金碎片"), "reward strip announces the top 100");
    }

    static void RenderRanking(string json, Action<object> setup = null) {
        var render = typeof(PotLeaderboardView).GetMethod("Render", Flags);
        var reply = JsonUtility.FromJson(json, render.GetParameters()[0].ParameterType);
        setup?.Invoke(reply);
        render.Invoke(leaderboard, new[] { reply });
    }

    static void SetMidPeriodLaunch(object reply) {
        var policy = reply.GetType().GetField("fragmentRewards").GetValue(reply);
        policy.GetType().GetField("eligibleFrom").SetValue(policy, 1797065400000L);
    }

    static void CheckRewardEdgeStates() {
        var current = JsonUtility.ToJson(Get(leaderboard, "shown"));
        RenderRanking(current, reply => {
            var mine = reply.GetType().GetField("mine").GetValue(reply);
            mine.GetType().GetField("rank").SetValue(mine, 101);
        });
        var list = (RectTransform)Get(leaderboard, "viewport");
        var personalLabels = list.parent.Find("My ranking").GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
        Check(personalLabels.Contains("101") && personalLabels.Contains("¥7.12") &&
            HasLabel(leaderboard, "月榜前 100 名可获奖学金碎片"), "rank 101 keeps its personal score and the strip shows the reward threshold");
        RenderRanking(current, SetMidPeriodLaunch);
        var inlineLabels = ((GameObject)Get(leaderboard, "results")).GetComponentsInChildren<Text>();
        Check(inlineLabels.Where(label => label.transform.parent.name == "Medal fragments")
              .Select(label => label.text).SequenceEqual(new[] { "1,000 片", "600 片", "400 片" }) &&
              HasLabel(leaderboard, "本期奖学金碎片单独排名，前 100 名有奖") &&
              RewardCopy(rewardModal).Contains("本期奖励单独按北京时间"),
            "mid-period launch shows the three medal tiers and explains separate reward scoring");
        RenderRanking(current, reply => {
            var policy = reply.GetType().GetField("fragmentRewards").GetValue(reply);
            policy.GetType().GetField("active").SetValue(policy, false);
        });
        Check(!((GameObject)Get(leaderboard, "results")).GetComponentsInChildren<Text>()
              .Any(label => label.transform.parent.name == "Medal fragments"),
            "scheduled tiers do not appear on medals before activation");
        RenderRanking(current, reply => {
            var type = reply.GetType();
            var top = type.GetField("top");
            top.SetValue(reply, Array.CreateInstance(top.FieldType.GetElementType(), 0));
            type.GetField("mine").SetValue(reply, null);
        });
        Check(HasLabel(leaderboard, "暂未上榜") && HasLabel(leaderboard, "本期暂无成绩") &&
              HasRewardTier(rewardModal, 51, "第 51–100 名", "30 片"), "empty ranking keeps the announced rewards accessible");
        RenderRanking(current, reply => reply.GetType().GetField("fragmentRewards").SetValue(reply, null));
        Check(!HasLabel(leaderboard, "1,000 片") && !HasLabel(leaderboard, "月榜前 100 名可获奖学金碎片") &&
              RewardCopy(rewardModal).Contains("本期碎片奖励尚未开放"),
            "older responses without a reward policy still render a score-only leaderboard");
        RenderRanking(current);
    }

    static void CheckDetailEntrance() {
        var detail = Detail();
        Check(detail.Playing && detail.card.anchoredPosition.y < 0 && detail.mainGroup.alpha == 0 &&
              detail.stampGroup.alpha == 0 && detail.StampSoundCount == 0, "each award detail starts before the stamp lands");
        Check(detail.actionsGroup.alpha == 0 && !detail.claim.IsInteractable() && !detail.actionsGroup.blocksRaycasts,
            "hidden replay button cannot intercept taps");
        due = EditorApplication.timeSinceStartup + 2;
    }

    static void CheckDetailSettled(PotCertificateView detail) {
        Check(!detail.Playing && detail.card.anchoredPosition == Vector2.zero && detail.mainGroup.alpha == 1 &&
              detail.bannerGroup.alpha == 1 && detail.footerGroup.alpha == 1 && detail.stampGroup.alpha == 1 &&
              detail.actionsGroup.alpha == 1, "award detail settles with all elements visible");
        Check(detail.StampSoundCount == (flow.SettingsEffects ? 1 : 0), "stamp plays once when effects are enabled");
    }

    static void Press(Button button) {
        ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
            ExecuteEvents.pointerClickHandler);
    }

    static void CheckTeamNotice(Button button) {
        Press(button);
        var tips = UnityEngine.Object.FindObjectOfType<Match3DTips>();
        Check(tips && tips.GetComponent<Match3DUIView>().Get<Text>("Message").text == "尽情期待", "team shows 尽情期待");
    }

    static void CheckTabs(RectTransform bar, PotBottomTabs.Tab selected) {
        var art = bar.Find("Tab artwork");
        var normalTab = selected == PotBottomTabs.Tab.Exchange ? PotBottomTabs.Tab.Glory : PotBottomTabs.Tab.Exchange;
        var normalUV = art.Find("Background " + normalTab).GetComponent<RawImage>().uvRect;
        foreach (PotBottomTabs.Tab tab in Enum.GetValues(typeof(PotBottomTabs.Tab))) {
            string name = tab == PotBottomTabs.Tab.Collection && selected != PotBottomTabs.Tab.Collection ? "Team" : tab.ToString();
            var tile = art.Find("Background " + name).GetComponent<RawImage>();
            var icon = (RectTransform)art.Find("Icon " + name);
            var label = (RectTransform)art.Find("Label " + name);
            Check(tile.texture && (tile.uvRect != normalUV) == (tab == selected) &&
                  Mathf.Abs(icon.anchoredPosition.y - (tab == selected ? 50 : 26)) < .1f &&
                  Mathf.Abs(label.anchoredPosition.y - 10) < .1f, selected + " selected state for " + tab);
        }
    }

    static void Tap(RectTransform rect, Vector2 fraction, Button expected) {
        Canvas.ForceUpdateCanvases();
        rect.GetComponentInParent<PotCertificateLayout>().Fit();
        Canvas.ForceUpdateCanvases();
        var local = new Vector2(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, fraction.x), Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, fraction.y));
        var pointer = new PointerEventData(EventSystem.current) {
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local)),
            button = PointerEventData.InputButton.Left
        };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != expected.gameObject)
            throw new Exception("Incorrect details tap target: " + (hits.Count > 0 ? hits[0].gameObject.name : "no hit"));
        ExecuteEvents.Execute(expected.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    static void CheckSound(Button button, bool expected, string message, bool effectsEnabled = true) =>
        CheckSound(() => Press(button), expected, message, effectsEnabled);

    static void CheckSound(Action click, bool expected, string message, bool effectsEnabled = true) {
        var audio = (AudioSource)Get(flow, "effects");
        bool had = PlayerPrefs.HasKey("goose.effects");
        int old = PlayerPrefs.GetInt("goose.effects", 1);
        try {
            PlayerPrefs.SetInt("goose.effects", effectsEnabled ? 1 : 0);
            audio.Stop();
            click();
            Check(audio.isPlaying == expected, message);
        } finally {
            if (had) PlayerPrefs.SetInt("goose.effects", old);
            else PlayerPrefs.DeleteKey("goose.effects");
        }
    }

    static void Capture(string name, int width, int height, int bottom = 0, int top = 0,
        PotLeaderboardView ranking = null, bool checkCorners = false) {
        var canvas = (Canvas)Get(flow, "canvas");
        var camera = new GameObject("Capture").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10);
        camera.clearFlags = CameraClearFlags.SolidColor;
        var target = new RenderTexture(width, height, 24);
        if (checkCorners) target.depthStencilFormat = GraphicsFormat.D16_UNorm;
        target.Create();
        camera.targetTexture = target;
        var old = RenderTexture.active;
        var mode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        Canvas.ForceUpdateCanvases();
        var apply = typeof(Match3DHomeView).GetMethod("ApplyLayout", Flags);
        apply.Invoke(home, new object[] { new Vector2Int(width, height), new Rect(0, bottom, width, height - bottom - top) });
        Canvas.ForceUpdateCanvases();
        if (ranking) typeof(PotLeaderboardView).GetMethod("Fit", Flags).Invoke(ranking, null);
        else typeof(PotGloryView).GetMethod("LayoutRows", Flags).Invoke(album, null);
        Canvas.ForceUpdateCanvases();

        var tab = homeUI.Get<RectTransform>("Pot Home Tabs");
        var corners = new Vector3[4];
        float expectedTop = Mathf.Clamp(top - 92f * width / 720f, 0, 80f * width / 720f);
        if (ranking) {
            var layout = (RectTransform)Get(ranking, "design");
            Check(!layout.Find("排行榜") && layout.Find("Board tabs").GetComponent<RectTransform>().anchoredPosition.y == 0,
                name + " starts with board tabs without a banner");
            foreach (string label in new[] { "奖学金榜", "活跃榜" }) {
                ((RectTransform)RankButton(ranking, label).transform).GetWorldCorners(corners);
                float tabTop = height - camera.WorldToScreenPoint(corners[1]).y;
                Check(tabTop >= top && tabTop <= expectedTop + 110f * width / 720f + 1,
                    name + " keeps " + label + " below the safe area without a title gap");
            }
            var badges = ranking.GetComponentsInChildren<Image>().Where(image => image.name == "Score background").ToArray();
            Check(badges.Length > 1 && badges.All(image => image.type == Image.Type.Sliced &&
                  image.sprite.border == new Vector4(16, 16, 16, 16)), name + " preserves all score badge corners");
            var list = (RectTransform)Get(ranking, "viewport");
            var personal = (RectTransform)list.parent.Find("My ranking");
            list.GetWorldCorners(corners);
            float listBottom = corners[0].y;
            personal.GetWorldCorners(corners);
            float cardBottom = corners[0].y;
            float cardTop = corners[1].y;
            list.GetWorldCorners(corners);
            float listTop = corners[1].y;
            ((RectTransform)RankButton(ranking, "七档奖励").transform).GetWorldCorners(corners);
            Check(corners[0].y > listTop, name + " places the seven-tier reward entry above the scroll list");
            tab.GetWorldCorners(corners);
            Check(listBottom > cardTop && cardBottom > corners[1].y,
                name + " separates the ranking viewport, pinned personal card and bottom navigation");
        } else {
            album.scroll.viewport.GetWorldCorners(corners);
            var listBottom = corners[0].y;
            var listTop = corners[1].y;
            album.header.GetWorldCorners(corners);
            Check(Mathf.Abs(corners[0].y - listTop) < .01f && album.header.GetComponentsInChildren<RawImage>().Length == 2 &&
                  album.header.GetComponentsInChildren<Button>().Length == 0, name + " artwork and divider sit above the list without tabs");
            float headerTop = (1 - camera.WorldToViewportPoint(corners[1]).y) * height;
            Check(Mathf.Abs(headerTop - expectedTop) < 1, name + " uses the same top inset as exchange");
            tab.GetWorldCorners(corners);
            Check(Mathf.Abs(corners[1].y - listBottom) < .01f, name + " viewport stops at the fixed bottom bar");
        }
        Image diploma = null;
        if (Get(flow, "modal") is RectTransform modal && modal) {
            var detail = modal.GetComponent<PotCertificateView>();
            detail.GetComponent<PotCertificateLayout>().Fit();
            Canvas.ForceUpdateCanvases();
            detail.card.GetWorldCorners(corners);
            var cardWidth = camera.WorldToViewportPoint(corners[2]).x - camera.WorldToViewportPoint(corners[0]).x;
            Check(cardWidth > .95f && cardWidth < 1.01f, "detail artwork fills the phone width");
            diploma = detail.diplomaArtwork;
        }
        camera.Render();
        RenderTexture.active = target;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        if (Get(flow, "modal") == null) {
            CheckDividers(texture, bottom, name);
        }
        File.WriteAllBytes(Out + name + ".png", texture.EncodeToPNG());
        if (checkCorners) {
            Check(target.depthStencilFormat == GraphicsFormat.D16_UNorm, name + " uses a depth buffer without stencil");
            if (!diploma) diploma = Rows()[0].transform.Find("Certificate card/Diploma").GetComponent<Image>();
            CheckCertificateCorners(name, camera, target, texture, diploma);
        }
        canvas.renderMode = mode;
        canvas.worldCamera = oldCamera;
        RenderTexture.active = old;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(texture);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(camera.gameObject);
        Canvas.ForceUpdateCanvases();
        apply.Invoke(home, new object[] { new Vector2Int(Screen.width, Screen.height), Screen.safeArea });
    }

    static void CheckCertificateCorners(string name, Camera camera, RenderTexture target, Texture2D frame, Image diploma) {
        var rect = diploma.rectTransform.rect;
        var points = new Vector2Int[8];
        var colors = new Color[points.Length];
        for (int corner = 0; corner < 4; corner++) {
            bool right = (corner & 1) != 0;
            bool top = (corner & 2) != 0;
            points[corner * 2] = PixelAt(3, 3);
            // The "new" badge can cover the artwork immediately inside the top-right corner.
            points[corner * 2 + 1] = PixelAt(20, 70);

            Vector2Int PixelAt(float xInset, float yInset) {
                var local = new Vector3(right ? rect.xMax - xInset : rect.xMin + xInset,
                    top ? rect.yMax - yInset : rect.yMin + yInset);
                var screen = camera.WorldToScreenPoint(diploma.rectTransform.TransformPoint(local));
                return new Vector2Int(Mathf.FloorToInt(screen.x), Mathf.FloorToInt(screen.y));
            }
        }
        for (int i = 0; i < points.Length; i++) colors[i] = frame.GetPixel(points[i].x, points[i].y);

        diploma.enabled = false;
        try {
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
            frame.Apply();
            for (int i = 0; i < points.Length; i++) {
                Color difference = colors[i] - frame.GetPixel(points[i].x, points[i].y);
                float distance = Mathf.Abs(difference.r) + Mathf.Abs(difference.g) + Mathf.Abs(difference.b);
                if (i % 2 == 0 && distance > .02f || i % 2 == 1 && distance < .08f)
                    throw new Exception(name + " unexpected certificate pixel " + i + " at " + points[i] + " (difference " + distance + ")");
            }
            Check(true, name + " renders all four rounded corners and keeps the adjacent artwork visible");
        } finally {
            diploma.enabled = true;
        }
    }

    static void CheckDividers(Texture2D texture, int bottom, string name) {
        var dividerColor = new Color32(20, 86, 154, 255);
        int expected = Mathf.Max(1, Mathf.RoundToInt(texture.width * 2f / 720f));
        int y = bottom + Mathf.RoundToInt(texture.width * .09f);
        for (int edge = 1; edge < 5; edge++) {
            float center = texture.width * edge / 5f;
            int x = Mathf.FloorToInt(center);
            int pixels = 0;
            int first = -1;
            for (int column = x - expected - 1; column <= x + expected + 1; column++) {
                Color32 pixel = texture.GetPixel(column, y);
                bool divider = pixel.Equals(dividerColor);
                if (bottom > 0 && divider != ((Color32)texture.GetPixel(column, bottom / 2)).Equals(dividerColor))
                    throw new Exception(name + $" divider {edge} misaligned with inset at {column}");
                if (!divider) continue;
                if (pixels == 0) first = column;
                if (column != first + pixels) throw new Exception(name + $" split divider {edge}");
                pixels++;
            }
            if (pixels != expected || Mathf.Abs(first + pixels * .5f - center) > .501f)
                throw new Exception(name + $" divider {edge} at {first} has {pixels}px, expected {expected}px centered on {center}");
        }
        Check(true, name + $" renders four aligned {expected}px tab separators" + (bottom > 0 ? " through the bottom inset" : ""));
    }

    static void Finish(Exception error) {
        EditorApplication.update -= Tick;
        EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
        EditorSettings.enterPlayModeOptions = oldOptions;
        report += error == null ? "COMPLETE\n" : "FAIL " + error + "\n";
        File.WriteAllText(Out + "checks.txt", report);
        Debug.Log(report);
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}
