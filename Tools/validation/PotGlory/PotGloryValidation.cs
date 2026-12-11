using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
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
                    Capture("glory-short", 720, 1280);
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
                    break;
                case 3:
                    var detail = Detail();
                    Check(detail.number.text == "POT-fixture2" && detail.buttonLabel.text == "查看回放" &&
                          detail.actions.GetComponentsInChildren<Button>().Length == 1 && !detail.status.gameObject.activeSelf,
                          "detail opens the matching award and shows only the replay button");
                    Check(!detail.claim.IsInteractable(), "unavailable replay is disabled");
                    CheckSound(() => Tap(detail.claim.GetComponent<RectTransform>(), new Vector2(.5f, .5f), detail.claim), false, "disabled replay stays silent and does not dismiss");
                    CheckSound(() => Tap(detail.card, new Vector2(.5f, .5f), detail.GetComponent<Button>()), true, "tapping the enlarged award returns with click audio");
                    Check(Album() == album && Rows().Length == 12 && Mathf.Abs(album.SavePosition().offset - saved.offset) < 1, "back keeps pages and scroll offset");
                    Check(!Rows()[0].badge.activeSelf, "opening a certificate clears the new badge");
                    Press(Rows()[0].certificate);
                    break;
                case 4:
                    detail = Detail();
                    Capture("glory-detail", 720, 1280);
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
                    var ranking = home.GetComponentInChildren<PotLeaderboardView>();
                    Check(ranking && HasLabel(ranking, "HTTP fixture player"), "ranking tab loads authenticated HTTP results");
                    var render = typeof(PotLeaderboardView).GetMethod("Render", Flags);
                    var updatedProfile = JsonUtility.FromJson(
                        "{\"ok\":true,\"ready\":true,\"top\":[{\"rank\":1,\"value\":800,\"nickname\":\"Synced WeChat player\"}]}",
                        render.GetParameters()[0].ParameterType);
                    render.Invoke(ranking, new[] {updatedProfile});
                    Check(HasLabel(ranking, "Synced WeChat player"), "ranking redraws profiles even when the daily scores are unchanged");
                    CheckTabs(homeUI.Get<RectTransform>("Pot Home Tabs"), PotBottomTabs.Tab.Ranking);
                    Press(homeUI.Get<Button>("Tab Exchange"));
                    CheckEntering((RectTransform)((RectTransform)Get(flow, "modal")).Find("Exchange Layout/Exchange tab content"), -1, "exchange");
                    break;
                case 12:
                    var exchange = ((RectTransform)Get(flow, "modal")).GetComponent<PotExchangeView>();
                    Check(exchange, "exchange tab opens wallet");
                    var exchangeTabs = exchange.GetComponentInChildren<PotBottomTabs>();
                    CheckTeamNotice(exchangeTabs.transform.Find("Exchange Team").GetComponent<Button>());
                    Check((RectTransform)Get(flow, "modal") == exchange.transform, "team keeps the exchange wallet open");
                    CheckTabs((RectTransform)exchangeTabs.transform, PotBottomTabs.Tab.Exchange);
                    Press(exchangeTabs.transform.Find("Exchange Home").GetComponent<Button>());
                    CheckEntering(homeUI.Get<RectTransform>("Safe content"), 1, "home from exchange overlay");
                    break;
                case 13:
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
                case 14:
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
                      HasLabel(ranking, "我 · 模拟玩家"), "editor scholarship month displays podium and personal rank");
                var buttons = ranking.GetComponentsInChildren<Button>();
                CheckSound(buttons.Single(button => button.name == "年榜"), true, "year tab plays the game click");
                Check(HasLabel(ranking, "编辑器示例 · 年榜") && HasLabel(ranking, "¥240.00"),
                    "editor scholarship year displays different scores");
                CheckSound(buttons.Single(button => button.name == "活跃榜"), true, "activity tab plays the game click");
                Check(HasLabel(ranking, "编辑器示例 · 年榜") && HasLabel(ranking, "96 天") && HasLabel(ranking, "288 分钟"),
                    "editor activity year keeps the selected period and displays duration");
                CheckSound(buttons.Single(button => button.name == "月榜"), true, "month tab plays the game click");
                Check(HasLabel(ranking, "编辑器示例 · 月榜") && HasLabel(ranking, "12 天"),
                    "editor activity month switches scores");
                CheckSound(buttons.Single(button => button.name == "月榜"), false, "selected month tab stays silent");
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

    static void Capture(string name, int width, int height, int bottom = 0, int top = 0) {
        var canvas = (Canvas)Get(flow, "canvas");
        var camera = new GameObject("Capture").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10);
        camera.clearFlags = CameraClearFlags.SolidColor;
        var target = new RenderTexture(width, height, 24);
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
        typeof(PotGloryView).GetMethod("LayoutRows", Flags).Invoke(album, null);
        Canvas.ForceUpdateCanvases();

        var tab = homeUI.Get<RectTransform>("Pot Home Tabs");
        var corners = new Vector3[4];
        album.scroll.viewport.GetWorldCorners(corners);
        var listBottom = corners[0].y;
        var listTop = corners[1].y;
        album.header.GetWorldCorners(corners);
        Check(Mathf.Abs(corners[0].y - listTop) < .01f && album.header.GetComponentsInChildren<RawImage>().Length == 2 &&
              album.header.GetComponentsInChildren<Button>().Length == 0, name + " artwork and divider sit above the list without tabs");
        float headerTop = (1 - camera.WorldToViewportPoint(corners[1]).y) * height;
        float expectedTop = Mathf.Clamp(top - 92f * width / 720f, 0, 80f * width / 720f);
        Check(Mathf.Abs(headerTop - expectedTop) < 1, name + " uses the same top inset as exchange");
        tab.GetWorldCorners(corners);
        Check(Mathf.Abs(corners[1].y - listBottom) < .01f, name + " viewport stops at the fixed bottom bar");
        if (Get(flow, "modal") is RectTransform modal && modal) {
            var detail = modal.GetComponent<PotCertificateView>();
            detail.GetComponent<PotCertificateLayout>().Fit();
            Canvas.ForceUpdateCanvases();
            detail.card.GetWorldCorners(corners);
            var cardWidth = camera.WorldToViewportPoint(corners[2]).x - camera.WorldToViewportPoint(corners[0]).x;
            Check(cardWidth > .95f && cardWidth < 1.01f, "detail artwork fills the phone width");
        }
        camera.Render();
        RenderTexture.active = target;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        if (Get(flow, "modal") == null) {
            CheckDividers(texture, bottom + Mathf.RoundToInt(width * .09f), name + " renders all four tab separators");
            if (bottom > 0) CheckDividers(texture, bottom / 2, name + " continues the separators through the bottom inset");
        }
        File.WriteAllBytes(Out + name + ".png", texture.EncodeToPNG());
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

    static void CheckDividers(Texture2D texture, int y, string message) {
        for (int edge = 1; edge < 5; edge++) {
            int x = texture.width * edge / 5;
            float line = Mathf.Min(texture.GetPixel(x - 1, y).b, texture.GetPixel(x, y).b);
            float background = Mathf.Min(texture.GetPixel(x - 4, y).b, texture.GetPixel(x + 4, y).b);
            if (background - line < .12f) throw new Exception(message + " (boundary " + edge + ")");
        }
        Check(true, message);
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
