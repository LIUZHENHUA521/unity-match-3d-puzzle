mergeInto(LibraryManager.library, {
 PotOperatorScreenshotEntry: function() {
  try {
   var version = wx.getAccountInfoSync().miniProgram.envVersion;
   return version === 'trial' || version === 'develop' ? 1 : 0;
  } catch (_) { return 0; }
 },
 PotOperatorPanelOpen: function(urlPtr, tokenPtr) {
  var url = UTF8ToString(urlPtr) + '/invites/operator-transfer', token = UTF8ToString(tokenPtr);
  if (typeof wx === 'undefined') return;
  function request(operation, billId) {
    return new Promise(function(resolve,reject) {
      wx.request({url:url, method:'POST', timeout:40000, header:{Authorization:'Bearer '+token,'content-type':'application/json'},
        data:{operation:operation,billId:billId}, success:function(r){if(r.statusCode!==200||!r.data||r.data.error)reject(Error(r.data&&r.data.error||"待收款暂不可用"));else resolve(r.data)}, fail:reject});
    });
  }
  function modal(options) {
    return new Promise(function(resolve,reject){wx.showModal(Object.assign({},options,{success:resolve,fail:reject}))})
  }
  async function run() {
    wx.showLoading({title:'正在查待收款',mask:true})
    var data
    try { data=await request('inbox') }
    finally { wx.hideLoading() }
    if(data.pendingBinding) {
      var yes=await modal({title:'确认绑定运营账号',content:'运营账号：'+data.operatorName+'\n本人游戏 ID：'+data.playerId+'\n确认后，该运营账号可向本游戏账号发起待确认转账。',confirmText:'绑定本人'})
      if(!yes.confirm)return
      data=await request('confirmBinding')
      await modal({title:'已确认绑定',content:'返回管理后台刷新后即可发起转账。',showCancel:false})
      return
    }
    var bill=data.bill
    if(!bill){await modal({title:'我的待收款',content:'当前没有待收款。首次使用请先在管理后台申请绑定本游戏 ID。',showCancel:false});return}
    var states={SUCCESS:'已实际入账',CANCELLED:'已撤销',FAIL:'转账失败',CREATING:'建单结果待核实',CANCELING:'撤销中',WAIT_USER_CONFIRM:'待确认收款',ACCEPTED:'微信已受理',PROCESSING:'处理中'}
    if(bill.launch) {
      var answer=await modal({title:'我的待收款',content:'¥'+(bill.cents/100).toFixed(2)+'　'+bill.remark+'\n点「查看详情」打开微信收款页，截图后直接返回。',confirmText:'查看详情',cancelText:'返回'})
      if(answer.confirm) {
        if(typeof wx.requestMerchantTransfer!=='function')throw Error('请更新微信后再试')
        await new Promise(function(resolve){wx.requestMerchantTransfer(Object.assign({},bill.launch,{complete:resolve}))})
        var latest=await request('inbox')
        if(!latest.bill||latest.bill.id!==bill.id)return
        bill=latest.bill
      } else return
    }
    if(['WAIT_USER_CONFIRM','ACCEPTED','PROCESSING'].indexOf(bill.state)>=0) {
      var cancel=await modal({title:'撤销本笔',content:'截图完成后，可撤销 ¥'+(bill.cents/100).toFixed(2)+' 的转账。',confirmText:'撤销本笔',cancelText:'稍后'})
      if(!cancel.confirm)return
      bill=(await request('gameCancel',bill.id)).bill
    }
    await modal({title:'我的待收款',content:(states[bill.state]||bill.state)+'\n'+bill.id,showCancel:false})
  }
  run().catch(function(error){wx.showModal({title:'我的待收款',content:String(error.message||error.errMsg||'操作失败，请刷新').slice(0,200),showCancel:false})})
 }
});
