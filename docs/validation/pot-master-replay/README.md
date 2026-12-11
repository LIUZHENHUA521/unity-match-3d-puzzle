# 通关回放验证

## 首页通关回放（2026-12-11）

- 首页可分别浏览本科局、清北局当天已公开的最快通关回放，各显示前 10 名。首页可展示不足 6 条的榜单，失败结算页保留原门槛。
- 玩家可在「我的回放」公开或撤回符合条件的录像。看完他人回放后由碎片钱包结算，观看者每日最多获得 10 个。
- 本页后续 2026-11-16 的截图和部署记录对应当时的失败结算入口。

## 本科局失败结算回放（2026-11-16）

## 行为

- 本科局第二关失败结算弹窗的「重新挑战」正上方显示入口；首页、清北局、第一关和通关结果不显示；服务端按当前日期、关卡版本、资源版本，筛选已公开、已就绪、第二关完整通关、gzip 可下载录像。总数至少 6 条时显示，最多展示耗时升序的十条，耗时相同按录像 ID 排序。
- 使用 Photoshop「一锅消-弹窗-录像.psd」导出的面板、关闭、行底板和按钮。保留原 PSD；列表支持滚动与屏幕适配。
- 一次完整激励广告只解锁所选录像的一次播放；下载失败可在当前列表重试同一条，切换录像、退出列表、换账号、跨天或关卡版本更新清除资格。
- 广告结束后重新查询当前本科局，避免播放已替换关卡的录像。播放成功后消耗资格，退出回到列表。原个人回放保持免费。
- 广告使用现有 toolAdUnitId，placement 为 `pot_master_replay`，公共统计使用兼容的 `bonus` 分组；回放广告使用独立浏览请求 ID，不伪造实际对局。
- 用户已授权同步的昵称、头像通过 `/pot-replays/profile` 保存为公开回放显示资料；没有资料时显示「微信玩家」和默认头像。列表不返回账号 ID、openid、token。昵称不解析富文本，头像只接受 HTTPS qlogo.cn 域名。

## 验证

- 服务端完整测试：169 项通过（筛选/总数/前十排序、资料边界与独立广告归因包含在内）。
- Unity 编辑器编译、资源导入和状态单元验证通过；`Match3DDefaultFontValidation.CompileWebGL` 编译通过。
- `integration.txt` 记录真实本地 HTTP + Unity Play Mode 验证，覆盖入口、十条列表、取消/重复广告、失败重试、账号切换、关闭页面的迟到回调、实际录像播放、退出返回、重看再次广告、广告期间关卡版本变化及错误重试。
- 原个人回放完整回归通过，包含开始挑战原样、个人上传状态、下载提示、取消下载、实际播放与退出；见 `personal-replay-regression.txt`。
- 原生 JS 广告回调、持久化队列和 HTTP 路由测试通过；测试使用隔离存储与公共统计转发替身，不调用生产广告统计。
- `home.png`（无入口）、`failure.png`、`failure-short.png`、`list-short.png` 和 `list-tablet.png` 为 Unity 渲染结果。列表行高 112、行间距 12，排列步长 124；首屏完整显示七行，后续通过滚动查看。已修正原先步长 100 导致的相邻底板重叠，并重新通过完整集成验证。

## 运行

`python3 Tools/validation/PotMasterReplay/run.py --replay /absolute/path/to/compatible-fixture.json.gz`

脚本复制当前 Assets、Packages 和 ProjectSettings 到 work/pot-master-replay/project，只使用本地 HTTP fixture。首次运行可使用本项目 Library 的 APFS 克隆加快导入。纯状态验证入口为 `PotMasterReplayValidation.Run`。

服务端源码位于 crazyCombo/server/services/goose-server。新增 `kind=pot-masters` 使用 `pot_replays` 的相同筛选条件进行 count 与 duration/id 排序查询，保持旧接口、标识及发布权限兼容。未自动公开任何历史录像。

已部署服务端 059（normal、100% 流量），补齐并回读确认最快通关排序索引；微信开发版本 0.1.92 上传成功。发布包含目标项目全部当前有效变更，发布输入哈希及上传快照核对通过。真实微信激励视频及真机表现尚未实测。详见 backend-deployment.md、release-0.1.92.json 和 upload-0.1.92.json。

## 入口位置纠正

用户明确入口应位于失败后的重新挑战按钮上方。入口与重新挑战之间保留间距，入口显示时进度轨道及最高进度标记整体上移 90，入口隐藏时还原。打开列表后未播放直接关闭，恢复同一个失败弹窗，保留原重新挑战回调。

失败页入口直接 Instantiate 复制重新挑战 Button，保留 RectTransform、Image、Button 设置；只替换文字底图、位置及点击回调，不再叠加运行时 Outline。完整回归验证复制后的尺寸、缩放、锚点、过渡、颜色和导航设置一致，打开回放后关闭仍恢复原失败页面。
