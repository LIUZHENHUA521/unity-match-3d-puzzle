# 设置弹窗美术

源文件：弹窗-设置-已命名.psd（720 × 1564）。在临时文档中导出，未修改原 PSD。

编辑预制体：Assets/Match3D/Resources/Match3D/UI/PauseSettings.prefab，设计尺寸 720 × 1560。
Content - edit UI here 下可调整面板、三行开关、关闭及客服按钮。三个 Checkmark 子节点由实际设置状态控制，点击整行切换并保存。

首页和游戏内均隐藏旧 Continue/Home 按钮。首页底部显示联系客服。对局中使用 image_btn_blue02.png 和动态文字“放弃对局”，点击后用 CommonDialog 提示本局进度不会保存。选择“继续游戏”或关闭弹窗会恢复对局，只有“确认放弃”才返回首页。

回放仍使用 exit-game.png，从「弹窗-设置-已命名(1).psd」的退出游戏文字与蓝色按钮合成导出，透明裁边后 282 × 123 像素，按游戏 720 × 1280 设计宽度使用，不导出整张 PSD。
