const {test}=require('node:test');const assert=require('node:assert/strict');const vm=require('node:vm');const fs=require('node:fs');
function setup(wx){const events=[],library={},ctx={LibraryManager:{library},mergeInto:Object.assign,UTF8ToString:x=>x,Module:{SendMessage:(target,method,json)=>events.push({target,method,...JSON.parse(json)})},wx};vm.createContext(ctx);vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../../Assets/Match3D/Plugins/WebGL/PotProfile.jslib'),'utf8'),ctx);ctx.GooseProfile=library.$GooseProfile;return {events,library,ctx};}
test('already authorized reads profile without prompting and requests no sensitive login data',()=>{let reads=0;const {events,library}=setup({getSetting:o=>o.success({authSetting:{'scope.userInfo':true}}),getUserInfo:o=>{reads++;assert.equal(o.withCredentials,false);o.success({userInfo:{nickName:'测试玩家',gender:0}});}});library.GooseProfileOpen('profile');assert.equal(reads,1);assert.equal(events[0].nickName,'测试玩家');assert.equal(events[0].gender,0);});
test('first permission uses actual user tap, scales render pixels to logical pixels, handles rejection then success',()=>{let native,tap,reads=0;const {events,library}=setup({getSetting:o=>o.success({authSetting:{}}),getUserInfo:()=>reads++,getWindowInfo:()=>({windowWidth:360,windowHeight:640}),createUserInfoButton:o=>{native={style:o.style,onTap:f=>tap=f,destroy:()=>{native.destroyed=true}};return native;}});library.GooseProfileOpen('profile');assert.equal(events[0].state,'authorize');assert.equal(reads,0);library.GooseProfileBounds(100,600,220,60,720,1280);assert.equal(native.style.left,50);assert.equal(native.style.top,300);assert.equal(native.style.width,110);tap({errMsg:'getUserInfo:fail auth deny'});assert.equal(events.at(-1).state,'denied');tap({userInfo:{nickName:'昵称',avatarUrl:'https://thirdwx.qlogo.cn/a',gender:2,city:'杭州'}});assert.equal(events.at(-1).state,'ready');library.GooseProfileBounds(200,800,220,60,720,1280);assert.equal(native.style.left,100);library.GooseProfileClose();assert.equal(native.destroyed,true);const count=events.length;tap({userInfo:{nickName:'late'}});assert.equal(events.length,count);});
test('late callbacks from old popup cannot overwrite a newly opened account',()=>{const callbacks=[];const {events,library}=setup({getSetting:o=>callbacks.push(o.success)});library.GooseProfileOpen('old');library.GooseProfileClose();library.GooseProfileOpen('new');callbacks[0]({authSetting:{}});assert.equal(events.length,0);callbacks[1]({authSetting:{}});assert.equal(events[0].target,'new');});
test('clipboard copies full account ID and reports failures',()=>{let value;const {events,library}=setup({getSetting:o=>o.fail(),setClipboardData:o=>{value=o.data;o.fail();}});library.GooseProfileOpen('profile');library.GooseProfileCopy('abc'.repeat(22));assert.equal(value.length,66);assert.equal(events.at(-1).state,'copyFailed');});
test('unsupported host degrades without exception',()=>{const {events,library}=setup(undefined);library.GooseProfileOpen('profile');library.GooseProfileBounds(0,0,20,20,720,1280);library.GooseProfileClose();assert.equal(events[0].state,'unavailable');});
test('slow initial authorization read does not overwrite a newer native tap',()=>{let finishSetting,tap;const {events,library}=setup({getSetting:o=>finishSetting=o.success,getWindowInfo:()=>({windowWidth:360,windowHeight:640}),createUserInfoButton:o=>({style:o.style,onTap:f=>tap=f,destroy(){}})});library.GooseProfileOpen('profile');library.GooseProfileBounds(0,100,200,50,720,1280);tap({userInfo:{nickName:'new'}});finishSetting({authSetting:{}});assert.equal(events.length,1);assert.equal(events[0].nickName,'new');});

test('ranking reads already-authorized nickname and avatar independently of the profile popup',()=>{
 const avatarUrl='https://thirdwx.qlogo.cn/avatar';
 let privacy=0;
 const {events,library,ctx}=setup({
  getSetting:o=>o.success({authSetting:{'scope.userInfo':true}}),
  requirePrivacyAuthorize:o=>{privacy++;o.success();},
  getUserInfo:o=>{assert.equal(o.withCredentials,false);o.success({userInfo:{nickName:'玩家',avatarUrl}});}
 });
 ctx.PotRankProfile=library.$PotRankProfile;
 library.GooseProfileOpen('settings');
 library.PotRankProfileRead('rank',1,'account');
 assert.equal(privacy,1);
 assert.equal(ctx.GooseProfile.target,'settings');
 assert.deepEqual(events.at(-1),{target:'rank',method:'OnPotRankProfile',requestId:1,state:'ready',tapped:false,nickName:'玩家',avatarUrl});
});

test('ranking offers native consent without blocking load and allows retry after denial',()=>{
 let tap, button, created=0;
 const {events,library,ctx}=setup({
  getSetting:o=>o.success({authSetting:{}}),
  getUserProfile:()=>assert.fail('legacy automatic prompt should not run'),
  getWindowInfo:()=>({windowWidth:360,windowHeight:640}),
  createUserInfoButton:o=>{
   assert.equal(o.withCredentials,false);
   created++;
   button={style:o.style,onTap:cb=>tap=cb,destroy(){this.destroyed=true;}};
   return button;
  }
 });
 ctx.PotRankProfile=library.$PotRankProfile;
 library.PotRankProfileRead('rank',1,'account');
 assert.equal(events.at(-1).state,'authorize');
 assert.equal(events.at(-1).tapped,false);
 assert.equal(created,0);
 library.PotRankProfileBounds(1,500,200,200,44,720,1280);
 assert.equal(created,1);
 assert.equal(button.style.left,250);
 assert.equal(button.style.top,100);
 assert.equal(button.style.width,100);
 tap({errMsg:'getUserInfo:fail auth deny'});
 assert.equal(events.at(-1).state,'authorize');
 assert.equal(events.at(-1).tapped,true);
 assert.equal(button.destroyed,undefined);
 const userInfo={nickName:'新玩家',avatarUrl:'https://thirdwx.qlogo.cn/new'};
 tap({errMsg:'getUserInfo:ok',userInfo});
 assert.equal(button.destroyed,true);
 assert.deepEqual(events.at(-1),{target:'rank',method:'OnPotRankProfile',requestId:1,state:'ready',tapped:true,...userInfo});
});

test('ranking discards late reads and taps when hidden or after switching accounts',()=>{
 const settings=[],buttons=[];
 const {events,library,ctx}=setup({
  getSetting:o=>settings.push(o),
  getWindowInfo:()=>({windowWidth:360,windowHeight:640}),
  createUserInfoButton:o=>{
   const button={style:o.style,onTap(cb){this.tap=cb;},destroy(){this.destroyed=true;}};
   buttons.push(button);
   return button;
  }
 });
 ctx.PotRankProfile=library.$PotRankProfile;
 library.PotRankProfileRead('rank',1,'first');
 library.PotRankProfileCancel(1);
 library.PotRankProfileRead('rank',2,'second');
 settings[0].success({authSetting:{}});
 assert.equal(events.length,0);
 settings[1].success({authSetting:{}});
 library.PotRankProfileBounds(2,500,200,200,44,720,1280);
 library.PotRankProfileBounds(2,0,0,0,0,720,1280);
 assert.equal(buttons[0].destroyed,true);
 buttons[0].tap({userInfo:{nickName:'被遮挡的按钮'}});
 assert.equal(events.length,1);
 library.PotRankProfileBounds(2,500,200,200,44,720,1280);
 library.PotRankProfileCancel(2);
 assert.equal(buttons[1].destroyed,true);
 buttons[1].tap({userInfo:{nickName:'来自旧账号'}});
 assert.equal(events.length,1);
});
