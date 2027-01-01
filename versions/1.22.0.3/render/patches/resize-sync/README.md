# 原生 SteamVR 纹理尺寸切换修复（预览）

旧桥在 Native68 检出第一眼纹理尺寸改变时丢弃该帧的左右眼，却返回成功。新桥立即提交原始左右眼，尺寸稳定 120 对且冷却 3 秒后才重新补帧。第二眼才遇到变化时不提交不完整的立体帧，下一次 WaitGetPoses 恢复。

原始 dxgi.dll SHA-256 `BFAFA6CC25B3A9465BCAD7D6DCCAD7957C9B83E0696167012E4801E4AD5A9835`。候选 `CE0ED5DD9DC8563D5C933C2A653D7C40DBB692DABF6EBA96A2EF9B2D250702A5`。旧版模拟测试失败、新版通过，独立 DXGI 工厂加载测试及 Release 编译通过；尚无长时间待机头显验收。

`route.patch` 是本次针对 VRPerfKit 派生 SteamVR 路由的源代码差分。`route_test.cpp` 为模拟 OpenVR 提交的独立测试，需要 Windows SDK、OpenVR 头文件与原项目 route.hpp，定义 ROUTE_FILE 为待检头文件名称。

公开包包含新 DXGI、原眼追跟踪器、配置及原许可证；不打包 Native68.dll，也不会把原生 OpenVR 误标为 OFXR。已使用自有 Native68 的用户可在 VaM 完全退出后备份旧 dxgi.dll，确认 SHA-256 匹配上述原始值，再用新 ZIP 内 dxgi.dll 替换；不修改 Native68、校准参数或其他 DLL。套件用户可用安装器先恢复上一版事务，再重新安装。
