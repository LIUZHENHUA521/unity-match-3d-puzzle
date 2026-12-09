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
  }
});
