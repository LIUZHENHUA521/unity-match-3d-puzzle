mergeInto(LibraryManager.library, {
  PotFragmentRecommend: function (targetPtr) {
    var target = UTF8ToString(targetPtr);
    function send(status) { Module.SendMessage(target, 'OnPotFragmentRecommend', status); }
    if (typeof wx === 'undefined' || typeof wx.createPageManager !== 'function') { send('unsupported'); return; }
    try {
      var manager = wx.createPageManager();
      var settled = false;
      function finish(status) { if (!settled) { settled = true; send(status); } }
      Promise.resolve(manager.load({
        openlink: 'TWFRCqV5WeM2AkMXhKwJ03MhfPOieJfAsvXKUbWvQFQtLyyA5etMPabBehga950uzfZcH3Vi3QeEh41xRGEVFw'
      })).then(function () {
        manager.on('destroy', function (result) { finish(result && result.isRecommended === true ? 'recommended' : 'cancelled'); });
        return manager.show();
      }).catch(function () { finish('unsupported'); });
    } catch (_) { send('unsupported'); }
  },
  PotFragmentCommunityPreview: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    if (typeof wx !== 'undefined' && typeof wx.previewImage === 'function' && /^https:\/\//i.test(url)) {
      wx.previewImage({current:url, urls:[url]});
    }
  },
  PotPreviewPlayerCommunityQr: function (targetPtr, base64Ptr) {
    if (typeof wx === 'undefined' || typeof wx.previewImage !== 'function' ||
        typeof wx.getFileSystemManager !== 'function' || !wx.env || !wx.env.USER_DATA_PATH) return 0;
    var target = UTF8ToString(targetPtr);
    try {
      var qrPath = wx.env.USER_DATA_PATH + '/pot-player-community-qr.jpg';
      wx.getFileSystemManager().writeFileSync(qrPath, UTF8ToString(base64Ptr), 'base64');
      wx.previewImage({
        current: qrPath,
        urls: [qrPath],
        showmenu: true,
        fail: function () { Module.SendMessage(target, 'OnPotCommunityPreviewFailed', ''); }
      });
      return 1;
    } catch (_) {
      return 0;
    }
  }
});
