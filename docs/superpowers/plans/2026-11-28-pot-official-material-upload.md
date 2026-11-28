# 官方素材上传实施计划

对应设计为 ../specs/2026-11-28-pot-official-material-upload-design.md。使用现有 React、Express、MongoDB 和运营代理。

- [x] 服务端修改 pot-creator-service/src/materials.mjs，运营申请上传时支持 purpose=material 和 game。POST /ops/materials 接收 game、title、fileIds、requestId，写入 source=official，返回发布记录。广场、列表、文件读取限定游戏。
- [x] 在 pot-creator-service/test/core.test.mjs 用两个游戏会话验证发布、权限、重试及历史素材兼容，运行 npm test。
- [x] admin-platform 的 PotCreator/Reviews 增加上传弹窗，复用 ops 上传、确认、发布。冻结待确认提交，保留已上传文件。pot-creator-h5 的 Material 类型与卡片增加官方署名。分别运行 npm run build。
- [x] 对照部署输入、其他工作区和当前线上版本，提交推送。部署创作者服务及配套 H5、共享后台，验证就绪探针、静态资源和入口。

发布记录：tasks 提交 88ad08a，服务版本 pot-creator-api-015 承接全部流量。17 项服务端测试通过，线上 241 个静态文件与本地构建逐一一致。
