using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class PotThemeLightingWindow : EditorWindow {
    const string CatalogPath = "Assets/Match3D/Resources/Match3D/ModelThemes.asset";
    const float CardHeight = 112;
    const float CardGap = 6;

    [SerializeField] string themeId = "playful-toys";
    [SerializeField] float ambientDraft;
    [SerializeField] float lightDraft;
    [SerializeField] bool editing;
    [SerializeField] Vector2 scroll;
    [SerializeField] int stage = 2;
    [SerializeField] bool ownsPlayMode;
    [SerializeField] bool restoreStartScene;
    [SerializeField] SceneAsset previousStartScene;

    PotThemeLightingGallery gallery;
    PotThemeBoardLightingPreview board;
    bool boardQueued;
    bool boardStarted;
    bool boardReady;
    bool lightingChanged = true;
    int boardItemCount;
    float boardStartY;
    double boardDeadline;
    double settleUntil;
    string boardError;
    (Color savedAmbient, float savedLight, Color draftAmbient, float draftLight)? renderedLighting;

    [MenuItem("Pot/主题灯光配置")]
    public static void Open() {
        var window = GetWindow<PotThemeLightingWindow>("主题灯光配置");
        window.minSize = new Vector2(560, 440);
    }

    void OnEnable() {
        saveChangesMessage = "主题灯光还有未保存的调整。要保存到主题配置吗？";
        hasUnsavedChanges = editing;
        Undo.undoRedoPerformed += OnLightingChanged;
        EditorApplication.projectChanged += RefreshGallery;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += UpdateBoard;
        if (ownsPlayMode && EditorApplication.isPlaying) QueueBoard();
    }

    void OnDisable() {
        Undo.undoRedoPerformed -= OnLightingChanged;
        EditorApplication.projectChanged -= RefreshGallery;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= UpdateBoard;
        ReleaseGallery();
        ReleaseBoard();
    }

    void OnDestroy() {
        RestoreStartScene();
        if (ownsPlayMode) StopBoard();
    }

    void RefreshGallery() {
        ReleaseGallery();
        OnLightingChanged();
    }

    void OnLightingChanged() {
        lightingChanged = true;
        Repaint();
    }

    void ReleaseGallery() {
        gallery?.Dispose();
        gallery = null;
    }

    void ReleaseBoard() {
        board?.Dispose();
        board = null;
        renderedLighting = null;
    }

    static Match3DModelThemes LoadCatalog() => AssetDatabase.LoadAssetAtPath<Match3DModelThemes>(CatalogPath);

    Match3DModelThemes.Entry SelectedTheme(Match3DModelThemes catalog) =>
        catalog ? catalog.themes?.FirstOrDefault(entry => entry?.id == themeId) : null;

    void OnGUI() {
        var catalog = LoadCatalog();
        var themes = catalog ? catalog.themes?.Where(theme => theme != null).ToArray() : null;
        if (themes == null || themes.Length == 0) {
            EditorGUILayout.HelpBox("找不到模型主题配置。", MessageType.Warning);
            return;
        }

        int selected = Array.FindIndex(themes, theme => theme.id == themeId);
        if (selected < 0) {
            selected = 0;
            DiscardChanges();
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
            using (new EditorGUI.DisabledScope(editing)) {
                var titles = themes.Select(theme => string.IsNullOrEmpty(theme.title) ? theme.id : theme.title).ToArray();
                selected = EditorGUILayout.Popup("模型主题", selected, titles);
            }

            var theme = themes[selected];
            if (themeId != theme.id) {
                themeId = theme.id;
                scroll = Vector2.zero;
                RefreshGallery();
                if (ownsPlayMode) QueueBoard();
            }
            DrawLightingControls(theme);
            DrawSaveBar();
        }

        var activeTheme = themes[selected];
        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawGallery(activeTheme);
        EditorGUILayout.Space(12);
        DrawBoard();
        EditorGUILayout.EndScrollView();
    }

    void DrawLightingControls(Match3DModelThemes.Entry theme) {
        if (!editing) {
            ambientDraft = theme.ambientMultiplier;
            lightDraft = theme.lightMultiplier;
        }

        using (var check = new EditorGUI.ChangeCheckScope()) {
            ambientDraft = EditorGUILayout.Slider(new GUIContent("环境光倍率", "调整整体补光和背光面的亮度"), ambientDraft, .1f, 2f);
            lightDraft = EditorGUILayout.Slider(new GUIContent("顶灯倍率", "调整直射光强度"), lightDraft, .1f, 3f);
            if (check.changed) {
                editing = ambientDraft != theme.ambientMultiplier || lightDraft != theme.lightMultiplier;
                hasUnsavedChanges = editing;
                lightingChanged = true;
            }
        }

        EditorGUILayout.LabelField($"已保存   环境光 {theme.ambientMultiplier:0.###}×   ·   顶灯 {theme.lightMultiplier:0.###}×", EditorStyles.miniLabel);
    }

    void DrawGallery(Match3DModelThemes.Entry theme) {
        var models = theme.profile?.prefabs?.Where(prefab => prefab).Distinct().ToArray();
        if (models == null || models.Length == 0) {
            EditorGUILayout.HelpBox("这个主题没有可预览的模型。", MessageType.Info);
            return;
        }

        EditorGUILayout.LabelField($"主题物品（{models.Length} 件）", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("每件物品左侧为已保存，右侧为当前试调。", EditorStyles.miniLabel);
        int columns = Mathf.Max(2, Mathf.FloorToInt((position.width - 18) / 210));
        int rows = Mathf.CeilToInt((float)models.Length / columns);
        float height = rows * (CardHeight + CardGap) - CardGap;
        var area = GUILayoutUtility.GetRect(1, height, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint || area.width <= 1) return;

        gallery ??= new PotThemeLightingGallery();
        var lighting = Lighting(theme);
        int budget = 8;
        float width = (area.width - (columns - 1) * CardGap) / columns;
        for (int index = 0; index < models.Length; index++) {
            float y = area.y + index / columns * (CardHeight + CardGap);
            if (y + CardHeight < scroll.y || y > scroll.y + position.height) continue;
            float x = area.x + index % columns * (width + CardGap);
            DrawGalleryCard(new Rect(x, y, width, CardHeight), models[index], lighting, ref budget);
        }
    }

    void DrawGalleryCard(Rect rect, GameObject model, (Color savedAmbient, float savedLight, Color draftAmbient, float draftLight) lighting, ref int budget) {
        GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
        var label = new Rect(rect.x + 7, rect.y + 3, rect.width - 14, 20);
        EditorGUI.LabelField(label, new GUIContent(ThemeItemsEditorWindow.DisplayName(model), model.name));

        float width = (rect.width - 16) * .5f;
        var savedRect = new Rect(rect.x + 6, label.yMax, width, rect.yMax - label.yMax - 6);
        var draftRect = new Rect(savedRect.xMax + 4, savedRect.y, width, savedRect.height);
        var saved = gallery.Get(model, false, lighting.savedAmbient, lighting.savedLight, ref budget, out bool savedPending);
        var draft = gallery.Get(model, true, lighting.draftAmbient, lighting.draftLight, ref budget, out bool draftPending);
        if (saved) GUI.DrawTexture(savedRect, saved, ScaleMode.ScaleToFit, false);
        if (draft) GUI.DrawTexture(draftRect, draft, ScaleMode.ScaleToFit, false);
        if (savedPending || draftPending) Repaint();
    }

    (Color savedAmbient, float savedLight, Color draftAmbient, float draftLight) Lighting(Match3DModelThemes.Entry theme) => (
        BoardLighting.AmbientFor(theme),
        BoardLighting.IntensityFor(theme),
        editing ? BoardLighting.ItemAmbientColor * ambientDraft : BoardLighting.AmbientFor(theme),
        editing ? BoardLighting.ItemLightIntensity * lightDraft : BoardLighting.IntensityFor(theme)
    );

    void DrawBoard() {
        var heading = EditorGUILayout.GetControlRect();
        if (Event.current.type == EventType.Repaint) boardStartY = heading.y;
        EditorGUI.LabelField(heading, "真实关卡预览", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope()) {
            int selectedStage = EditorGUILayout.Popup(stage - 1, new[] { "第一关", "第二关" }, GUILayout.Width(100)) + 1;
            if (selectedStage != stage) {
                stage = selectedStage;
                if (ownsPlayMode) QueueBoard();
            }

            if (ownsPlayMode) {
                if (GUILayout.Button("重新摆盘", GUILayout.Width(80))) QueueBoard();
                if (GUILayout.Button("退出预览", GUILayout.Width(80))) StopBoard();
            } else {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)) {
                    if (GUILayout.Button("生成关卡预览", GUILayout.Width(110))) StartBoard();
                }
            }
        }

        if (!string.IsNullOrEmpty(boardError)) {
            EditorGUILayout.HelpBox(boardError, MessageType.Warning);
        } else if (!ownsPlayMode) {
            var hint = EditorApplication.isPlayingOrWillChangePlaymode
                ? "退出当前运行后，即可生成灯光预览。"
                : "在播放模式下用实际关卡配置摆盘，并从游戏相机渲染同一盘面的两种灯光。";
            EditorGUILayout.HelpBox(hint, MessageType.Info);
        } else if (!boardReady || board == null || !renderedLighting.HasValue) {
            EditorGUILayout.HelpBox(boardStarted ? "正在生成并稳定盘面…" : "正在启动游戏场景…", MessageType.Info);
        } else {
            EditorGUILayout.LabelField($"盘面已冻结 · 开局 {boardItemCount} 件物品", EditorStyles.miniLabel);
            DrawBoardComparison();
        }
    }

    void DrawBoardComparison() {
        const float gap = 16;
        const float scrollViewInset = 24;
        float width = Mathf.Min(360, (position.width - scrollViewInset - gap) * .5f);
        using (new EditorGUILayout.HorizontalScope()) {
            GUILayout.FlexibleSpace();
            DrawBoardImage(width, "已保存", board.Saved);
            GUILayout.Space(gap);
            DrawBoardImage(width, "当前试调", board.Draft);
            GUILayout.FlexibleSpace();
        }
    }

    static void DrawBoardImage(float width, string caption, Texture image) {
        float height = width / PotThemeBoardLightingPreview.Aspect;
        var area = GUILayoutUtility.GetRect(width, height + 22, GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));
        EditorGUI.LabelField(new Rect(area.x, area.y, area.width, 20), caption, EditorStyles.boldLabel);
        if (Event.current.type == EventType.Repaint) {
            var picture = new Rect(area.x, area.y + 22, area.width, area.height - 22);
            GUI.DrawTexture(picture, image, ScaleMode.ScaleToFit, false);
        }
    }

    void StartBoard() {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Match3DBuilder.Scene);
        if (!scene) {
            boardError = "找不到游戏场景。";
            return;
        }
        previousStartScene = EditorSceneManager.playModeStartScene;
        restoreStartScene = true;
        EditorSceneManager.playModeStartScene = scene;
        ownsPlayMode = true;
        boardError = null;
        EditorApplication.isPlaying = true;
    }

    void RestoreStartScene() {
        if (!restoreStartScene) return;
        EditorSceneManager.playModeStartScene = previousStartScene;
        restoreStartScene = false;
        previousStartScene = null;
    }

    void StopBoard() {
        if (!ownsPlayMode) return;
        ownsPlayMode = false;
        boardQueued = boardStarted = boardReady = false;
        boardError = null;
        ReleaseBoard();
        RestoreStartScene();
        EditorApplication.isPlaying = false;
    }

    void OnPlayModeChanged(PlayModeStateChange state) {
        if (state == PlayModeStateChange.EnteredPlayMode && ownsPlayMode) {
            RestoreStartScene();
            QueueBoard();
        } else if (state == PlayModeStateChange.EnteredEditMode) {
            RestoreStartScene();
            ownsPlayMode = boardQueued = boardStarted = boardReady = false;
            ReleaseBoard();
            Repaint();
        }
    }

    void QueueBoard() {
        boardQueued = true;
        boardStarted = boardReady = false;
        renderedLighting = null;
        boardError = null;
        settleUntil = 0;
        boardDeadline = EditorApplication.timeSinceStartup + 100;
        if (EditorApplication.isPlaying) EditorApplication.isPaused = false;
        Repaint();
    }

    void UpdateBoard() {
        if (!ownsPlayMode || !EditorApplication.isPlaying || (!boardQueued && !(boardReady && lightingChanged))) return;
        try {
            var flow = Match3DFlow.Instance;
            var theme = SelectedTheme(LoadCatalog());
            if (theme?.profile == null) throw new InvalidOperationException("当前主题没有关卡配置。");

            if (boardQueued && !AdvanceBoard(flow, theme)) return;
            var lighting = Lighting(theme);
            lightingChanged = false;
            if (renderedLighting.HasValue && renderedLighting.Value.Equals(lighting)) return;

            var pile = LayeredItemPile.Instance;
            var presentation = pile ? pile.PotStructurePresentation : null;
            if (!presentation || !presentation.Active) throw new InvalidOperationException("当前关卡已关闭，请重新摆盘。");
            board ??= new PotThemeBoardLightingPreview();
            board.Capture(presentation, lighting.savedAmbient, lighting.savedLight, lighting.draftAmbient, lighting.draftLight);
            renderedLighting = lighting;
            Repaint();
        } catch (Exception exception) {
            boardQueued = boardReady = false;
            boardError = exception.Message;
            if (EditorApplication.isPlaying) EditorApplication.isPaused = true;
            Repaint();
        }
    }

    bool AdvanceBoard(Match3DFlow flow, Match3DModelThemes.Entry theme) {
        double now = EditorApplication.timeSinceStartup;
        if (now > boardDeadline) throw new InvalidOperationException("生成关卡超时，请重新摆盘。");
        if (!flow || !flow.StartupComplete) return false;
        if (!boardStarted) {
            int environment = Array.FindIndex(flow.library.themes, entry => entry.sourceEnvironment == theme.profile.environment);
            if (environment < 0) throw new InvalidOperationException("当前主题没有可用的关卡场景。");
            flow.PreviewPotThemeLighting(environment, theme.id, stage);
            boardStarted = true;
            Repaint();
        }
        if (flow.CreationInProgress || !GameManager.Instance.GameIsPlaying()) return false;
        if (settleUntil == 0) settleUntil = now + 1.25;
        if (now < settleUntil) return false;

        EditorApplication.isPaused = true;
        boardItemCount = flow.InitialCount;
        boardReady = true;
        boardQueued = false;
        return true;
    }

    void DrawSaveBar() {
        using (new EditorGUILayout.HorizontalScope()) {
            EditorGUILayout.LabelField(editing ? "有未保存的调整，保存或还原后可切换主题。" : "拖动滑杆同时试调物品和关卡灯光。", EditorStyles.miniLabel);
            if (GUILayout.Button("到关卡预览", GUILayout.Width(90))) scroll.y = Mathf.Max(0, boardStartY - 4);
            using (new EditorGUI.DisabledScope(!editing)) {
                if (GUILayout.Button("还原", GUILayout.Width(66))) DiscardChanges();
                if (GUILayout.Button("保存灯光", GUILayout.Width(90))) SaveChanges();
            }
        }
    }

    public override void SaveChanges() {
        if (!editing) return;
        var catalog = LoadCatalog();
        var theme = SelectedTheme(catalog);
        if (theme == null) {
            EditorUtility.DisplayDialog("无法保存灯光", "主题配置已移动或删除，请检查项目资源。", "确定");
            return;
        }

        Undo.RecordObject(catalog, "调整主题灯光");
        theme.ambientMultiplier = ambientDraft;
        theme.lightMultiplier = lightDraft;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        DiscardChanges();
    }

    public override void DiscardChanges() {
        editing = false;
        hasUnsavedChanges = false;
        OnLightingChanged();
    }
}
