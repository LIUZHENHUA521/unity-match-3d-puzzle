using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotGloryView : MonoBehaviour {
    public RectTransform safeContent, content;
    public RectTransform header;
    public float headerRatio;
    public Text status;
    public ScrollRect scroll;
    public PotGloryRow rowTemplate;
    public Button more, retry;

    public sealed class Position {
        public string owner;
        public PotReplayService.Honor[] honors;
        public int cursor;
        public bool hasMore;
        public float offset;
    }

    readonly List<PotGloryRow> rows = new List<PotGloryRow>();
    readonly List<PotReplayService.Honor> honors = new List<PotReplayService.Honor>();
    Match3DFlow flow;
    PotReplayService service;
    PotCertificateView certificatePrefab;
    Action dismiss;
    string owner, newest;
    Vector2 lastSize;
    int cursor;
    bool loading, hasMore, pageFailed, detailOpen, refreshPending;
    float? restoreOffset;

    static string Account() {
        var account = Match3DInvitations.Instance;
        return account ? account.PlayerId : null;
    }

    bool Current() => this && isActiveAndEnabled && Account() == owner;

    public void Connect(Match3DFlow flow, Action dismiss, Position position) {
        this.flow = flow;
        this.dismiss = dismiss;
        owner = Account();
        service = PotReplayService.Instance;
        certificatePrefab = Resources.Load<PotCertificateView>("Match3D/UI/PotCertificate");
        Match3DDefaultFont.Apply(gameObject);
        Match3DUIView.AddClickListener(more, () => Fetch(false));
        Match3DUIView.AddClickListener(retry, () => Fetch(true));
        if (service) service.Uploaded += Uploaded;
        if (position != null && !string.IsNullOrEmpty(owner) && position.owner == owner) {
            cursor = position.cursor;
            hasMore = position.hasMore;
            restoreOffset = position.offset;
            AddHonors(position.honors);
            RefreshStatus();
        } else {
            Fetch(true);
        }
    }

    public void FitInsets(Vector2 min, Vector2 max) {
        safeContent.offsetMin = min;
        float designScale = ((RectTransform)transform).rect.width / 720f;
        float top = PotExchangeView.HeaderTopInset(-max.y, designScale);
        safeContent.offsetMax = new Vector2(max.x, -top);
        var headerBottom = new Vector2(0, -safeContent.rect.width * headerRatio);
        header.offsetMin = headerBottom;
        scroll.viewport.offsetMax = headerBottom;
    }

    public Position SavePosition() => new Position {
        owner = owner, honors = honors.ToArray(), cursor = cursor, hasMore = hasMore,
        offset = content.anchoredPosition.y
    };

    void MarkSeen() {
        if (string.IsNullOrEmpty(owner) || string.IsNullOrEmpty(newest)) return;
        PlayerPrefs.SetString("pot.glory.seen." + owner, newest);
        PlayerPrefs.Save();
        rows[0].badge.SetActive(false);
    }

    void OnDestroy() {
        if (service) service.Uploaded -= Uploaded;
    }

    void Update() {
        if (!string.IsNullOrEmpty(owner) && Account() != owner) {
            dismiss();
            flow.Notice("账号已变化，请重新打开荣誉");
        } else if (refreshPending && !detailOpen && !loading && content.anchoredPosition.y < 1) {
            refreshPending = false;
            Fetch(true);
        }
    }

    void LateUpdate() {
        var size = scroll.viewport.rect.size;
        if (size != lastSize) LayoutRows();
        if (restoreOffset.HasValue && size.y > 0) {
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(restoreOffset.Value, 0, Mathf.Max(0, content.rect.height - size.y)));
            restoreOffset = null;
        }
    }

    void Uploaded(string account) {
        if (account == owner) refreshPending = true;
    }

    void Fetch(bool reset) {
        if (loading || detailOpen) return;
        if (string.IsNullOrEmpty(owner)) owner = Account();
        if (string.IsNullOrEmpty(owner)) {
            Failed("请先完成登录，再查看通关奖状");
            return;
        }
        if (!service && PotReplayService.Instance) {
            service = PotReplayService.Instance;
            service.Uploaded += Uploaded;
        }
        if (!service) {
            Failed("奖状暂时无法加载，请稍后重试");
            return;
        }

        loading = true;
        pageFailed = false;
        retry.gameObject.SetActive(false);
        if (rows.Count == 0) status.text = "正在加载奖状…";
        UpdatePageButton();
        StartCoroutine(Match3DStartupRunner.Run(service.Honors(reset ? 0 : cursor, reply => {
            if (!Current()) return;
            loading = false;
            if (reply?.ok != true) {
                Failed(reply?.error ?? "加载失败，请重试");
                return;
            }
            if (reset) ClearRows();
            var page = reply.honors ?? Array.Empty<PotReplayService.Honor>();
            cursor += page.Length;
            hasMore = reply.hasMore && page.Length > 0;
            AddHonors(page);
            RefreshStatus();
        }), error => {
            if (!Current()) return;
            loading = false;
            Failed("加载失败，请重试");
            Debug.LogWarning(error.Message);
        }));
    }

    void ClearRows() {
        foreach (var row in rows) {
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
        }
        rows.Clear();
        honors.Clear();
        newest = null;
        cursor = 0;
        scroll.StopMovement();
        content.anchoredPosition = Vector2.zero;
    }

    void Failed(string message) {
        if (rows.Count == 0) {
            status.text = message;
            retry.gameObject.SetActive(true);
        } else {
            pageFailed = true;
            flow.Notice(message);
        }
        UpdatePageButton();
    }

    void AddHonors(PotReplayService.Honor[] page) {
        foreach (var honor in page) {
            if (honor?.certificate == null) continue;
            bool first = rows.Count == 0;
            if (first) newest = honor.certificate.certificateKey;
            bool fresh = first && !string.IsNullOrEmpty(newest) && newest != PlayerPrefs.GetString("pot.glory.seen." + owner);
            var row = Instantiate(rowTemplate, content, false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 1);
            row.Configure(certificatePrefab, honor, fresh, () => OpenDetail(honor));
            row.gameObject.SetActive(true);
            rows.Add(row);
            honors.Add(honor);
        }
        LayoutRows();
    }

    void OpenDetail(PotReplayService.Honor honor) {
        if (!Current() || detailOpen) return;
        scroll.StopMovement();
        MarkSeen();
        detailOpen = true;
        flow.ShowPotCollectedCertificate(this, honor, owner, () => detailOpen = false);
    }

    void RefreshStatus() {
        status.text = rows.Count == 0 ? "还没有通关奖状\n通关本科局或清北局，获得第一张奖状" : "";
#if UNITY_EDITOR
        var account = Match3DInvitations.Instance;
        if (rows.Count == 0 && account && !string.IsNullOrEmpty(account.PotEditorPlayerId))
            status.text = "编辑器模拟登录\n暂无本地通关奖状";
#endif
        retry.gameObject.SetActive(false);
        UpdatePageButton();
    }

    void UpdatePageButton() {
        more.gameObject.SetActive(hasMore);
        more.interactable = !loading;
        more.GetComponentInChildren<Text>(true).text = loading ? "正在加载…" : pageFailed ? "加载失败，点击重试" : "加载更多";
        LayoutRows();
    }

    void LayoutRows() {
        lastSize = scroll.viewport.rect.size;
        float width = Mathf.Clamp(lastSize.x - 56, 1, 680);
        float top = 26;
        foreach (var row in rows) {
            row.Fit(width, top);
            top += ((RectTransform)row.transform).rect.height + 30;
        }
        ((RectTransform)more.transform).anchoredPosition = new Vector2(0, -top - 26);
        content.sizeDelta = new Vector2(0, top + (hasMore ? 78 : 0));
    }
}
