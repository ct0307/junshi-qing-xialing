# 归津志 G14 Android 独立交付

- N5：Unity 6000.3.28f1，退出 0。G13 已验收隔离基线的副本；Assets 1201、Packages 2、ProjectSettings 21 文件输入哈希逐一一致，再应用 G14 构建接线。
- APK：UnityGame/Builds/StoryV1/20261217-224452/full/Android/YanyiSandpan.apk，202448678 字节，SHA256 D5655D84B2994DC3C3AF16E0BB8367174B3ECD157771F1BD683C1E2D1A7B730F。源包与交付包哈希一致；apksigner 36.0.0 verify --verbose --print-certs 退出 0。
- 本包是 G14 签名测试包，包含 G13 首卷，不包含其后 G15–G17 的收藏扩展。未在设备安装，不替换旧版，不是发布包。
- 构建、指纹和签名：.planning/story-v1/evidence/fusion-20261217/ 下 G14-N5.log、AndroidG14-fingerprints.txt、G14-apksigner.txt。真机离线冷启动、滚动、静音、系统返回、后台、重启、旧档与演武续守均待验。
