using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class PotThemeLightingGallery : IDisposable {
    const int Resolution = 96;
    readonly ThemeItemGamePreview renderer = new ThemeItemGamePreview();
    readonly Dictionary<GameObject, Thumbnail> saved = new Dictionary<GameObject, Thumbnail>();
    readonly Dictionary<GameObject, Thumbnail> draft = new Dictionary<GameObject, Thumbnail>();

    sealed class Thumbnail {
        public RenderTexture texture;
        public Color ambient;
        public float light;
    }

    public Texture Get(GameObject model, bool trial, Color ambient, float light, ref int budget, out bool pending) {
        var cache = trial ? draft : saved;
        cache.TryGetValue(model, out var thumbnail);
        bool stale = thumbnail == null || thumbnail.ambient != ambient || thumbnail.light != light;
        pending = stale && budget == 0;
        if (!stale || pending) return thumbnail?.texture;

        if (thumbnail == null) {
            thumbnail = new Thumbnail {
                texture = new RenderTexture(Resolution, Resolution, 0) { hideFlags = HideFlags.HideAndDontSave }
            };
            cache.Add(model, thumbnail);
        }

        var rect = new Rect(0, 0, Resolution, Resolution);
        var image = renderer.Render(model, rect, new Vector2(0, 90), 1, ambient, light, BoardLighting.TopDownRotation);
        var active = RenderTexture.active;
        try {
            Graphics.Blit(image, thumbnail.texture);
        } finally {
            RenderTexture.active = active;
        }
        thumbnail.ambient = ambient;
        thumbnail.light = light;
        budget--;
        return thumbnail.texture;
    }

    public void Dispose() {
        foreach (var thumbnail in saved.Values) UnityEngine.Object.DestroyImmediate(thumbnail.texture);
        foreach (var thumbnail in draft.Values) UnityEngine.Object.DestroyImmediate(thumbnail.texture);
        saved.Clear();
        draft.Clear();
        renderer.Dispose();
    }
}
