using System;
using UnityEngine;
using UnityEngine.UI;

public partial class Match3DFlow {
    bool potReplayReturnToGlory;
    PotGloryView.Position potReplayGloryPosition;
    Match3DHomeView potGloryHome;
    PotCertificateView potGloryDetail;

    public void ShowPotGlory() => ShowPotGlory(null);

    void ShowPotGlory(PotGloryView.Position position) {
        if (PotReplayPlayer.Active || potGloryHome) return;
        var home = page.GetComponentInChildren<Match3DHomeView>();
        if (!home || ScreenName != "home") return;
        CloseModal();
        CancelPotReplayDownloadTip();
        potGloryHome = home;
        BlocksGameplay = true;
        home.OpenGlory().Connect(this, ClosePotGlory, position);
    }

    public void ClosePotGlory() {
        if (!potGloryHome) return;
        if (potGloryDetail) CloseModal();
        potGloryDetail = null;
        CancelPotReplayDownloadTip();
        potGloryHome.CloseGlory();
        potGloryHome = null;
        BlocksGameplay = false;
    }

    public void ShowPotCollectedCertificate(PotGloryView album, PotReplayService.Honor honor, string owner, Action closed) {
        var view = OpenModal("PotCertificate").GetComponent<PotCertificateView>();
        potGloryDetail = view;
        bool Current() => view && view.isActiveAndEnabled && PotOwnerMatches(owner);
        void Back() {
            CancelPotReplayDownloadTip();
            CloseModal();
            potGloryDetail = null;
            BlocksGameplay = true;
            closed();
        }
        Button replay = null;
        replay = view.ConfigureCollection(honor, owner, Back, () => {
            if (!Current() || !replay.interactable) return;
            replay.interactable = false;
            var position = album.SavePosition();
            OpenPotReplay(honor.replayId, Current, _ => { if (Current()) replay.interactable = true; },
                started: () => potReplayGloryPosition = position);
        });
        view.GuardCollection(owner, () => {
            ClosePotGlory();
            Notice("账号已变化，请重新打开荣誉");
        });
    }

    public void ShowPotGloryRecordings(bool masters) {
        ClosePotGlory();
        CancelPotReplayDownloadTip();
        CloseModal();
        potReplayReturnToGlory = true;
        ShowPotReplays(masters);
    }
}
