const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const {generate} = require('./pot-community-code.cjs');
const config = {
    WECHAT_APP_ID: require('./release.config.json').appid, WECHAT_APP_SECRET: 'fixture',
    POT_FRAGMENT_COMMUNITY_CODE: 'fixture-code-fixture-code-10',
    POT_FRAGMENT_COMMUNITY_QR: 'https://example.test/group.jpg'
};
const query = {potCommunity: config.POT_FRAGMENT_COMMUNITY_CODE};

test('WeChat game codes use the same launch query for trial and release', async () => {
    for (const version of ['trial', 'release']) {
        const image = Buffer.from([255,216,255,255,217]);
        const result = await generate(config, version, async (url, body) => {
            if (url === 'cgi-bin/stable_token') {
                assert.equal(body.appid, config.WECHAT_APP_ID);
                assert.equal(body.force_refresh, false);
                return Response.json({access_token:'mock-token'});
            }
            assert.equal(url, 'wxa/getwxacode?access_token=mock-token');
            assert.equal(body.env_version, version);
            assert.deepEqual(Object.fromEntries(new URLSearchParams(body.path)), query);
            return new Response(image);
        });
        assert.deepEqual(result, image);
    }
});

test('wrong game, missing group settings, overlong paths and WeChat failures cannot produce codes', async () => {
    for (const bad of [{WECHAT_APP_ID:'other'}, {POT_FRAGMENT_COMMUNITY_QR:''},
        {POT_FRAGMENT_COMMUNITY_CODE:'short'}, {POT_FRAGMENT_COMMUNITY_CODE:'a'.repeat(115)}]) {
        await assert.rejects(generate({...config,...bad}, 'release', assert.fail), /核对/);
    }
    await assert.rejects(generate(config, 'release', async url => Response.json(
        url.startsWith('cgi-bin/') ? {access_token:'mock'} : {errcode:41030})), /41030/);
});

function bridge(launch) {
    const events = [], library = {};
    let show, login;
    const context = vm.createContext({LibraryManager:{library}, mergeInto:Object.assign, UTF8ToString:x=>x,
        Module:{SendMessage:(target,method,json)=>events.push(JSON.parse(json))},
        wx:{getLaunchOptionsSync:()=>({query:launch}),onShow:f=>show=f,login:opts=>login=opts}});
    vm.runInContext(fs.readFileSync(__dirname+'/../../Assets/Match3D/Plugins/WebGL/PotInvites.jslib','utf8'),context);
    context.GooseInvites = library.$GooseInvites;
    library.GooseInvitesInit('Account');
    return {events, show:q=>show({query:q}), login:()=>{library.GooseInvitesLogin();return login;}};
}

test('a scan is consumed once, including when it arrives during wx.login', () => {
    const b = bridge(query);
    b.login().success({code:'first'});
    assert.equal(b.events.at(-1).communityCode, query.potCommunity);
    b.show({});
    const pending = b.login();
    b.show(query);
    assert.equal(b.events.at(-1).refresh,true);
    assert.equal(b.events.at(-1).communityCode,query.potCommunity);
    pending.success({code:'second'});
    assert.equal(b.events.at(-1).communityCode,query.potCommunity);
    b.show({potCommunity:'bad'});
    b.login().success({code:'third'});
    assert.equal(b.events.at(-1).communityCode,'');
});

test('failed wx.login preserves a warm scan for retry', () => {
    const b = bridge({});
    b.show(query);
    b.login().fail();
    b.login().success({code:'retry'});
    assert.equal(b.events.at(-1).communityCode,query.potCommunity);
});
