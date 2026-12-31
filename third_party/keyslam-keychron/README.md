# Keyslam `keychron` 完整包（CC0 音源采样）

未修改的源文件，**仅用作抬起声近似**，用于 **K10 机械键盘 · 深润**（`builtin:red`、`Resources/Sounds/deep`）音源库。K10 的按下音源采样来自 Cap 的 Keychron K10 片段，其中没有抬起片段。

- `keychron.flac` — 48 kHz 单声道 FLAC，45 个音源采样片段。
- `keychron.json` — Keyslam 的元数据：来源/署名、采样率、是否抬起以及片段范围。

下载自 <https://keyslam.com/sounds/keychron.flac> 与 <https://keyslam.com/sounds/keychron.json>。元数据标明的原始音源采样：

| 字段 | 内容 |
|---|---|
| 音源作者 | uncouthtangents |
| 音源采样 | Keyboard Typing 80 WPM |
| 来源 | <https://freesound.org/s/721247/> |
| 许可 | CC0 1.0（公有领域贡献） |
| 切片 / 力度分组 | Keyslam（`keychron` 包，`rate` 48000） |

这**不是** Cap 的 K10 样本集（Sadiquecat，Freesound 789628/789630）所用的同一块物理键盘，也不是同一次音源采样。它是另一块 Keychron 键盘的真实抬起音源采样，被透明地用作 K10 抬起声的近似。KeyboardSound 使用其中 6 个通用 up 音源采样作为 letter 抬起池，并对其中最长的通用抬起音源采样各做一次小幅变调/低架适配，用于 Space/Enter/Backspace 抬起池。此处只保留 CC0 音频与 JSON 元数据，不重新分发 Keyslam 应用代码。音源作者与 Keyslam 不为本 Mod 背书。

[English](README.en.md)
