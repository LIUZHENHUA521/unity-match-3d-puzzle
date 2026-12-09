using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotGloryRow : MonoBehaviour {
    public GameObject badge;
    public Button certificate;
    RectTransform card;

    public void Configure(PotCertificateView prefab, PotReplayService.Honor honor, bool fresh, Action open) {
        // Keep the settlement controls and animation off the scroll surface.
        var preview = Instantiate(prefab, transform, false);
        preview.gameObject.SetActive(false);
        preview.ApplyCollected(honor.certificate);
        card = preview.card;
        card.SetParent(transform, false);
        card.SetAsFirstSibling();
        card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;
        Match3DDefaultFont.Apply(card.gameObject);
        Destroy(preview.gameObject);

        badge.SetActive(fresh);
        Match3DUIView.AddClickListener(certificate, open);
    }

    public void Fit(float width, float top) {
        var rect = (RectTransform)transform;
        float scale = width / card.rect.width;
        rect.sizeDelta = new Vector2(width, card.rect.height * scale);
        rect.anchoredPosition = new Vector2(0, -top);
        card.localScale = Vector3.one * scale;
    }
}
