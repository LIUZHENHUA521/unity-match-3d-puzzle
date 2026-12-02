mergeInto(LibraryManager.library, {
    $GooseGameCommunity: { busy: false, manager: null, revision: 0, awaitingReturn: false, loading: false, returned: false },
    PotConsumeClubReturn__deps: ['$GooseGameCommunity'],
    PotConsumeClubReturn: function () {
        var returned = GooseGameCommunity.returned;
        GooseGameCommunity.returned = false;
        return returned ? 1 : 0;
    },
    GooseGameCommunityOpen__deps: ['$GooseGameCommunity'],
    GooseGameCommunityOpen: function (linkPointer) {
        function notice(message) {
            if (typeof wx !== 'undefined' && typeof wx.showToast === 'function') wx.showToast({ title: message, icon: 'none' });
            else if (typeof window !== 'undefined' && typeof window.alert === 'function') window.alert(message);
        }
        if (GooseGameCommunity.busy) return;
        // A failed or unsupported navigation also ends the pending return wait.
        GooseGameCommunity.returned = true;
        if (typeof wx === 'undefined') { notice('请在微信小游戏中打开游戏圈'); return; }
        if (typeof wx.createPageManager !== 'function') { notice('请升级微信后打开游戏圈'); return; }
        var openlink = UTF8ToString(linkPointer).trim();
        if (!openlink) { notice('游戏圈暂未配置，请稍后再试'); return; }
        GooseGameCommunity.returned = false;
        GooseGameCommunity.awaitingReturn = false;
        GooseGameCommunity.busy = true;
        GooseGameCommunity.loading = true;
        var revision = ++GooseGameCommunity.revision;
        var manager = null;
        var returnListener = null;
        function recordReturn() {
            if (!manager || GooseGameCommunity.manager !== manager || !GooseGameCommunity.awaitingReturn) return;
            GooseGameCommunity.awaitingReturn = false;
            GooseGameCommunity.returned = true;
        }
        function stopListening(){
            if(returnListener){wx.offShow(returnListener);returnListener=null;}
        }
        function cleanup() {
            stopListening();
            GooseGameCommunity.busy = false;
            if (GooseGameCommunity.manager === manager) GooseGameCommunity.manager = null;
            if (manager) { try { manager.destroy(); } catch (e) {} manager = null; }
        }
        function failed(error) {
            if (revision !== GooseGameCommunity.revision) return;
            console.warn('[GameCommunity] open failed', error);
            GooseGameCommunity.returned = true;
            GooseGameCommunity.awaitingReturn = false;
            cleanup();
            notice('游戏圈打开失败，请稍后重试');
        }
        try {
            manager = GooseGameCommunity.manager;
            if (!manager) {
                manager = wx.createPageManager();
                GooseGameCommunity.manager = manager;
                if (typeof wx.onShow==='function' && typeof wx.offShow==='function'){
                    returnListener=recordReturn;
                    wx.onShow(returnListener);
                }
                manager.on('destroy', function () {
                    if (manager && GooseGameCommunity.manager === manager) {
                        // The page can also close while load() is pending.
                        if (GooseGameCommunity.loading) GooseGameCommunity.returned = true;
                        recordReturn();
                        GooseGameCommunity.manager = null;
                        GooseGameCommunity.revision++;
                        GooseGameCommunity.busy = false;
                    }
                    manager = null;
                    stopListening();
                });
            }
            Promise.resolve(manager.load({ openlink: openlink })).then(function () {
                if (revision !== GooseGameCommunity.revision || !manager || GooseGameCommunity.manager !== manager) return;
                GooseGameCommunity.loading = false;
                GooseGameCommunity.awaitingReturn = true;
                return manager.show();
            }).then(function () {
                // Keep the page alive until WeChat emits destroy (the user closes it).
                if (revision === GooseGameCommunity.revision) GooseGameCommunity.busy = false;
            }).catch(failed);
        } catch (error) { failed(error); }
    }
});
