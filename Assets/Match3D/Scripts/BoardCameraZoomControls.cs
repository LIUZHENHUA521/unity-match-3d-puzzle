using UnityEngine;
using UnityEngine.UI;

// Fixed HUD controls complement the two-finger gesture and work with a mouse.
public sealed class BoardCameraZoomControls : MonoBehaviour {
    RectTransform root;
    Button minus, plus, reset;
    Text value;
    bool replay;
    const string SkinPath = "Match3D/PotCameraZoomSkin/";
    public void Build(RectTransform header) {
        root = new GameObject("Camera zoom", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(header, false);
        root.anchorMin = root.anchorMax = new Vector2(.5f, 1);
        root.anchoredPosition = new Vector2(0, -131); root.sizeDelta = new Vector2(244, 58);
        minus = MakeButton("Zoom out", "img_btn_reduce", new Vector2(-94, -2));
        reset = MakeButton("Reset camera", "img_whiteLine_cube02", Vector2.zero);
        plus = MakeButton("Zoom in", "img_btn_add", new Vector2(94, -2));
        value = new GameObject("Live zoom ratio", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        value.transform.SetParent(reset.transform, false);
        value.rectTransform.anchorMin = Vector2.zero; value.rectTransform.anchorMax = Vector2.one;
        value.rectTransform.sizeDelta = Vector2.zero;
        value.font = Match3DDefaultFont.Current; value.fontSize = 32; value.fontStyle = FontStyle.Bold;
        value.alignment = TextAnchor.MiddleCenter; value.alignByGeometry = true;
        value.color = Color.white;
        value.text = "1.0 x"; value.raycastTarget = false;
        minus.onClick.AddListener(() => ChangeZoom(-.2f));
        plus.onClick.AddListener(() => ChangeZoom(.2f));
        reset.onClick.AddListener(() => ChangeZoom(0));
    }
    void ChangeZoom(float step) {
        var zoom = BoardCameraZoom.Instance;
        if (!zoom || !zoom.CanInteract || zoom.SuppressPick) return;
        var flow = Match3DFlow.Instance;
        if (step <= 0 && zoom.Zoom <= BoardCameraZoom.MinZoom + .001f) {
            flow.ShowTips(step == 0 ? "已是原始大小" : "已缩至最小");
            return;
        }
        if (step > 0 && zoom.Zoom >= BoardCameraZoom.MaxZoom - .001f) {
            flow.ShowTips("已放至最大");
            return;
        }
        if (!zoom.MotionReady) {
            flow.ShowTips("暂时无法缩放，请稍后再试");
            return;
        }
        // Only accepted actions play the shared click sound.
        flow.HomeClick();
        if (step == 0) zoom.Restore();
        else zoom.Step(step);
    }
    public void SetReplayMode() {
        replay=true;root.name="Pot replay speed";
        minus.onClick.RemoveAllListeners();plus.onClick.RemoveAllListeners();reset.onClick.RemoveAllListeners();
        minus.onClick.AddListener(()=>ChangeReplaySpeed(-.5f));
        plus.onClick.AddListener(()=>ChangeReplaySpeed(.5f));
        reset.onClick.AddListener(()=>ChangeReplaySpeed(0));
        minus.transition = reset.transition = plus.transition = Selectable.Transition.None;
    }
    void ChangeReplaySpeed(float step) {
        var player = PotReplayPlayer.Instance;
        if (!player || !player.ControlsEnabled) return;
        var flow = Match3DFlow.Instance;
        if (step == 0) {
            flow.ShowTips("点击两侧的加减号调整倍速");
            return;
        }
        float before = player.Speed;
        player.SetSpeed(before + step);
        if (player.Speed == before) {
            flow.ShowTips(step < 0 ? "已是最低倍速" : "已是最高倍速");
            return;
        }
        flow.HomeClick();
    }
    Button MakeButton(string name, string asset, Vector2 position) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(root, false);
        var sprite = Resources.Load<Sprite>(SkinPath + asset);
        if (!sprite) throw new System.InvalidOperationException("Missing pot camera zoom art: " + asset);
        rect.sizeDelta = sprite.rect.size; rect.anchoredPosition = position;
        var image = go.GetComponent<Image>(); image.sprite = sprite; image.color = Color.white;
        var button = go.GetComponent<Button>(); button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }
    void LateUpdate() {
        if (!root) return;
        if(replay){
            var player=PotReplayPlayer.Instance;root.gameObject.SetActive(PotReplayPlayer.Active);
            if(!PotReplayPlayer.Active)return;
            value.text=player.Speed.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+" ×";
            minus.interactable = reset.interactable = plus.interactable = player.ControlsEnabled;
            return;
        }
        var zoom = BoardCameraZoom.Instance;
        bool show = zoom && zoom.Available;
        root.gameObject.SetActive(show); if (!show) return;
        value.text = zoom.Zoom.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " x";
    }
}
