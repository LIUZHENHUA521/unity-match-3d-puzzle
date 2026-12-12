using UnityEngine;

// Distances in a 720-wide viewport, measured from its safe bottom.
public static class GameplayBoardLayout {
    public const float ProbeWidth = 720, ProbeHeight = 210;
    public const float ProbeArtScale = 1.15f;
    public const float StoreClearance = 70;
    const float ProbeBottom = 296; // Main tray bounds end at 292.
    const float HeaderClearance = 180; // Timer and zoom controls, including the header lift.
    public static bool Enabled => ComboProbeController.Instance && ComboProbeController.Instance.Running;
    public static float SafeBottom => Match3DGameplayHUD.SafeBottom;
    public static float Height(Camera camera) => 720f / camera.aspect;
    public static float WorldPerPoint(Camera camera) => camera.orthographicSize * 2 * camera.aspect / 720;
    public static Vector3 Point(Camera camera, float x, float y, float depth) =>
        camera.ViewportToWorldPoint(new Vector3(.5f + x / 720, (y + SafeBottom) / Height(camera), depth));

    // Keep the HUD, world-space trays and their hit regions at the same scale.
    // On a short portrait screen use the height budget instead of filling the width.
    public static float RegionScale(Camera camera) {
        if (!Enabled) return 1;
        float usable = Height(camera) - SafeBottom - Match3DGameplayHUD.SafeTop;
        // A wide desktop window can be shorter than half the design height.
        return Mathf.Clamp(usable / 1500f, .01f, 1);
    }
    public static float ProbeY(Camera camera) =>
        (ProbeBottom + ProbeHeight * .5f + StoreClearance * BoardToolVisual.StoreExpansion) * RegionScale(camera);
    public static Rect ProbeRect {
        get {
            var camera = Camera.main;
            float scale = RegionScale(camera);
            return new Rect(-ProbeWidth * .5f * scale, ProbeY(camera) - ProbeHeight * .5f * scale,
                ProbeWidth * scale, ProbeHeight * scale);
        }
    }
    // Desktop windows often have zero inset below the native title bar.
    // Keep a small margin there without adding it to a phone's status bar.
    public static float HeaderTop(float scale) => Mathf.Max(Match3DGameplayHUD.SafeTop, 16 * scale);
    public static float BoardTop(Camera camera) {
        float scale = RegionScale(camera);
        return Height(camera) - HeaderTop(scale) - HeaderClearance * scale;
    }

    public static void FitBoard(Camera camera, Vector3 bowlCenter, float radius) {
        float height = Height(camera);
        // Reserve the fully opened storage row even while hidden. Moving items
        // between trays must never change the camera during a flight.
        float bottom = SafeBottom + (ProbeBottom + ProbeHeight + StoreClearance + 12) * RegionScale(camera);
        float top = BoardTop(camera);
        float available = Mathf.Max(1, top - bottom);
        camera.orthographicSize = Mathf.Max(Match3DThemePresentation.Size(camera.aspect), radius * height / available);
        float unit = WorldPerPoint(camera);
        var up = camera.transform.up;
        float center = height * .5f + Vector3.Dot(bowlCenter - camera.transform.position, up) / unit;
        float target = Mathf.Clamp(center, bottom + radius / unit, top - radius / unit);
        camera.transform.position += up * ((center - target) * unit);
    }
}
