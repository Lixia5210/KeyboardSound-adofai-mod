# Keyslam `mx-brown` 完整包（CC0 音源采样）

未修改的源文件，用于构建 **樱桃茶轴 · 温润**（`builtin:blue`、`Resources/Sounds/mechanical`）音源库：

- `mx-brown.flac` — 48 kHz 单声道 FLAC，来自同一块 Cherry MX Brown 键盘的 42 个音源采样片段。
- `mx-brown.json` — Keyslam 的元数据：来源/署名、采样率、是否抬起以及片段范围。

下载自 <https://keyslam.com/sounds/mx-brown.flac> 与 <https://keyslam.com/sounds/mx-brown.json>。元数据标明的原始音源采样：

| 字段 | 内容 |
|---|---|
| 音源作者 | majod |
| 音源采样 | Mechanical Keyboard Cherry MX Brown |
| 来源 | <https://freesound.org/s/400167/> |
| 许可 | CC0 1.0（公有领域贡献） |
| 切片 / 力度分组 | Keyslam（`mx-brown` 包，`rate` 48000） |

元数据分组：`alpha`（24 个按下音源采样）、`space`（14 个按下音源采样）、`enter`/`backspace` 是同一批宽键音源采样的元数据别名、`modifier`（24 个）、以及 4 个通用 `up` 音源采样（26.8–121.5 ms）。JSON 中的按下音源采样按 `soft`/`medium`/`hard`/`slam` 分组；KeyboardSound 使用全部 24 个 `alpha` 音源采样和全部 14 个 `space`（宽键）音源采样，不再按力度拆分。

KeyboardSound 的使用方式：

- 24 个 alpha 按下音源采样 → letter 池（其中 12 个另有一个 +0.25% 变体）；
- 14 个宽键按下音源采样 → 共享宽键池（Space 使用；没有独立音源采样时 Enter/Backspace 也使用；其中 7 个另有一个 +0.25% 变体）；
- 4 个通用 up 音源采样 → letter 抬起池；其中最长的一个通用抬起音源采样被分别做一次变调/低架适配，用于 Space/Enter/Backspace 抬起池。

各音源采样的实际片段范围由 `tools/import_real_samples.py` 和 `tools/import_release_samples.py` 截取。按下与抬起文件按 `Resources/Sounds/LICENSE.txt` 描述重新母带，最终交付前还会运行 `tools/normalize_sample_loudness.py`。此处不重新分发 Keyslam 的应用代码，仅保留 CC0 音频和 JSON 元数据。音源作者与 Keyslam 不为本 Mod 背书。

[English](README.en.md)
