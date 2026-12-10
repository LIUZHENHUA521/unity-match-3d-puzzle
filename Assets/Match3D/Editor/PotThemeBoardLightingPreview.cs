using System;
using UnityEngine;

// Both renders use the same live camera and paused board. Restore the scene before returning.
internal sealed class PotThemeBoardLightingPreview : IDisposable {
    const int Width = 720;
    const int Height = 1280;
    public const float Aspect = (float)Width / Height;

    public RenderTexture Saved { get; } = new RenderTexture(Width, Height, 24) { hideFlags = HideFlags.HideAndDontSave };
    public RenderTexture Draft { get; } = new RenderTexture(Width, Height, 24) { hideFlags = HideFlags.HideAndDontSave };

    public void Capture(Match3DThemePresentation presentation, Color savedAmbient, float savedLight, Color draftAmbient, float draftLight) {
        var camera = Camera.main;
        var lighting = presentation.GetComponent<BoardLighting>();
        var light = lighting ? lighting.SourceLight : null;
        if (!camera || !light) throw new InvalidOperationException("关卡相机或顶灯尚未就绪。");

        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var previousAmbient = RenderSettings.ambientSkyColor;
        float previousIntensity = light.intensity;
        try {
            Render(presentation, camera, light, Saved, savedAmbient, savedLight);
            Render(presentation, camera, light, Draft, draftAmbient, draftLight);
        } finally {
            RenderSettings.ambientSkyColor = previousAmbient;
            light.intensity = previousIntensity;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            presentation.Fit();
            if (Match3DTray.Instance) Match3DTray.Instance.SendMessage("Layout");
        }
    }

    static void Render(Match3DThemePresentation presentation, Camera camera, Light light, RenderTexture target, Color ambient, float intensity) {
        RenderSettings.ambientSkyColor = ambient;
        light.intensity = intensity;
        camera.targetTexture = target;
        presentation.Fit();
        if (Match3DTray.Instance) Match3DTray.Instance.SendMessage("Layout");
        camera.Render();
    }

    public void Dispose() {
        UnityEngine.Object.DestroyImmediate(Saved);
        UnityEngine.Object.DestroyImmediate(Draft);
    }
}
