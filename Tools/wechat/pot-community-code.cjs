// Run on a trusted machine with server settings supplied via stdin, never in the game.
const fs = require('node:fs');
const {appid} = require('./release.config.json');

async function post(endpoint, body) {
    const response = await fetch('https://api.weixin.qq.com/' + endpoint, {
        method: 'POST', redirect: 'error', signal: AbortSignal.timeout(20000),
        headers: {'Content-Type': 'application/json'}, body: JSON.stringify(body)
    });
    if (!response.ok) throw new Error('微信接口 HTTP ' + response.status);
    return response;
}

function apiError(stage, data) {
    const code = Number.isInteger(data?.errcode) ? data.errcode : '返回格式异常';
    return new Error(stage + '失败，微信错误码 ' + code);
}

async function generate(config, version, request = post) {
    const {WECHAT_APP_ID: id, WECHAT_APP_SECRET: secret, POT_FRAGMENT_COMMUNITY_CODE: code,
        POT_FRAGMENT_COMMUNITY_QR: qr} = config;
    if (id !== appid || !secret || secret === '***') throw new Error('请核对一锅消不完的微信配置');
    if (!['release', 'trial'].includes(version)) throw new Error('请选择 release 或 trial');
    const path = '?potCommunity=' + code;
    if (typeof code !== 'string' || !/^[a-zA-Z0-9_-]{24,128}$/.test(code) ||
        Buffer.byteLength(path) > 128 || !/^https:\/\/.+/i.test(qr))
        throw new Error('请核对服务端入群礼配置及小游戏码路径长度');
    const token = await (await request('cgi-bin/stable_token', {
        grant_type: 'client_credential', appid, secret, force_refresh: false
    })).json();
    if (!token?.access_token) throw apiError('获取凭据', token);
    const response = await request('wxa/getwxacode?access_token=' + encodeURIComponent(token.access_token),
        {path, env_version: version, width: 1280});
    const image = Buffer.from(await response.arrayBuffer());
    if (image.length < 5 || image.readUIntBE(0, 3) !== 0xffd8ff || image.readUInt16BE(image.length - 2) !== 0xffd9) {
        let error;
        try { error = JSON.parse(image.toString()); } catch {}
        throw apiError('生成领奖码', error);
    }
    return image;
}

if (require.main === module) {
    const [version, output] = process.argv.slice(2);
    (async () => {
        if (!output || fs.existsSync(output)) throw new Error('请指定新的 JPG 输出路径');
        let config;
        try { config = JSON.parse(fs.readFileSync(0, 'utf8')); }
        catch { throw new Error('请通过标准输入传入服务端配置 JSON'); }
        const image = await generate(config, version);
        fs.writeFileSync(output, image, {flag: 'wx', mode: 0o600});
        console.log(version, image.length, 'bytes');
    })().catch(error => { console.error(error.message); process.exitCode = 1; });
}
module.exports = {generate};
