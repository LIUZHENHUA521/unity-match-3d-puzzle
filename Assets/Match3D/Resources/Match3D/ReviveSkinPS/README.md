# 满槽复活弹窗

`Match3D/UI/ReviveClear` 使用 720×1280 布局。复活切图来自 Photoshop「普通框-复活移出物体.psd」。通过 Unity 菜单 Goose Match3D → UI → Build Clear Revival 重建预制体。

满槽时每局可复活一次，槽内物品全部移至暂存区，继续原关卡和游戏记录。当前获取配置决定使用免费、分享或广告。取消或获取失败可以重试。关闭弹窗或复活次数用尽后进入失败结算。时间耗尽直接进入失败结算，独立加时道具仍可在关卡进行中使用。

激励广告读取 `Assets/Match3D/Resources/Match3D/RewardedVideoConfig.json` 的 `clearAdUnitId`。

运行 `python3 Tools/validation/PotTrayRevival/run.py` 验证满槽复活、超时结算和独立加时道具。截图保存在验证工程的 `work/revive-ui/`。
