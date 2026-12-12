// Run the release template with the project's iOS DPR substitution and SDK touch math.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const template = path.resolve(__dirname, '../../Packages/com.qq.weixin.minigame/Runtime/wechat-default');
const source = fs.readFileSync(path.join(template, 'check-version.js'), 'utf8')
    .replaceAll('$IOS_DEVICE_PIXEL_RATIO', '2')
    .replace(/\$[A-Z_]+/g, 'false')
    .replaceAll('export default', 'const checkVersion =')
    .replaceAll('export ', '');
const touch = fs.readFileSync(path.join(template, 'unity-sdk/utils.js'), 'utf8')
    .match(/function formatTouchEvent\([^]*?\n\}/)[0];

function check(platform, width, height, native, expected) {
    const window = {innerWidth:width, innerHeight:height, devicePixelRatio:native};
    const context = {window, GameGlobal:{}, formatIdentifier:id=>id, wx:{
        getAppBaseInfo:()=>({version:'8.0.60', SDKVersion:'3.8.0'}),
        getDeviceInfo:()=>({platform, system:'iOS 18'}),
        getAccountInfoSync:()=>({miniProgram:{envVersion:'release'}}),
    }};
    vm.runInNewContext(source + '\n' + touch, context);
    const dpr = window.devicePixelRatio;
    assert.equal(dpr, expected);
    const point = context.formatTouchEvent({clientX:width/2, clientY:height/4}, 'touchstart', true);
    assert.ok(Math.abs(point.clientX - width*dpr/2)<.01 && Math.abs(point.clientY-height*dpr*.75)<.01);
    console.log(platform, width, height, '=>', Math.round(width*dpr), Math.round(height*dpr));
}
check('ios',820,1180,2,1080/820);
check('ios',768,1024,2,1080/768);
check('ios',1366,1024,2,1080/1024);
check('ios',393,852,3,2);
check('ios',430,932,3,2);
check('android',820,1180,2,2);
check('windows',820,1180,1,2);
check('ios',375,667,2,2);

// Load the same module that the exporter adds to game.js for autoAdaptScreen.
const adapter = fs.readFileSync(path.join(template,'plugins/screen-adapter.js'),'utf8')
    .replace("import { isPc } from '../check-version';", '');
const release = fs.readFileSync(path.resolve(__dirname,'../../Assets/Match3D/Editor/WechatReleaseBuild.cs'),'utf8');
assert.match(release,/config\.CompileOptions\.autoAdaptScreen\s*=\s*true/);
for (const platform of ['windows','mac']) {
    let resize, orient;
    const window = {innerWidth:1920, innerHeight:1080, devicePixelRatio:1};
    const wx = {
        getAppBaseInfo:()=>({version:'3.9.0',SDKVersion:'3.8.0'}),
        getDeviceInfo:()=>({platform,system:platform}),
        getAccountInfoSync:()=>({miniProgram:{envVersion:'release'}}),
        getWindowInfo:()=>({screenWidth:1920,screenHeight:1080,windowWidth:355,windowHeight:630}),
        onWindowResize:fn=>resize=fn, onDeviceOrientationChange:fn=>orient=fn,
    };
    const ctx = {window,wx,GameGlobal:{},formatIdentifier:id=>id};
    vm.runInNewContext([source,touch,adapter].join('\n'),ctx);
    const size = () => [window.innerWidth * window.devicePixelRatio,window.innerHeight * window.devicePixelRatio];
    assert.deepEqual(size(),[710,1260]);
    resize({windowWidth:0,windowHeight:0});
    assert.deepEqual(size(),[710,1260]);
    resize({windowWidth:512,windowHeight:384});
    assert.deepEqual(size(),[1024,768]);
    const p = ctx.formatTouchEvent({clientX:256,clientY:192},'touchstart',true);
    assert.deepEqual([p.clientX,p.clientY],[512,384]);
    orient();
    assert.deepEqual(size(),[710,1260]);
    console.log(platform,'window size, minimize, resize, touch and restore passed');
}
