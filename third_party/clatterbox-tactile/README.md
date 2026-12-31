# Clatterbox “Tactile” 音源采样（CC0）

本文件夹保留用于 `builtin:tactile` / **触感键盘 · 厚实** 预设的真实按下音源采样和通用抬起音源采样。

## 来源与许可

- 包：Clatterbox 内置包 `tactile`，来自 [Clatterbox 仓库](https://github.com/zordhalo/clatterbox) 的 `src-tauri/resources/packs/tactile/`。
- 每个音频文件均为 **CC0 1.0**；Clatterbox 逐一检查了各个 Freesound 页面。
- 这是不同键盘/麦克风的混合集合（原包也如此说明）：12 个单键音源采样来自 **StavSounds**，Enter 来自 **alpinemesh**，Backspace 来自 **yottasounds**。
- Clatterbox 仓库的代码为 Apache-2.0；音频包为 CC0。此处不重新分发任何 Clatterbox 应用代码或文档文本。

| 本地文件 | Freesound 编号 | 作者 | 来源 |
|---|---|---|---|
| `down-01.mp3` | 766628 | StavSounds | https://freesound.org/people/StavSounds/sounds/766628/ |
| `down-02.mp3` | 766629 | StavSounds | https://freesound.org/people/StavSounds/sounds/766629/ |
| `down-03.mp3` | 766630 | StavSounds | https://freesound.org/people/StavSounds/sounds/766630/ |
| `down-04.mp3` | 766631 | StavSounds | https://freesound.org/people/StavSounds/sounds/766631/ |
| `down-05.mp3` | 766632 | StavSounds | https://freesound.org/people/StavSounds/sounds/766632/ |
| `down-06.mp3` | 766633 | StavSounds | https://freesound.org/people/StavSounds/sounds/766633/ |
| `down-07.mp3` | 766634 | StavSounds | https://freesound.org/people/StavSounds/sounds/766634/ |
| `down-08.mp3` | 766635 | StavSounds | https://freesound.org/people/StavSounds/sounds/766635/ |
| `down-09.mp3` | 766637 | StavSounds | https://freesound.org/people/StavSounds/sounds/766637/ |
| `down-10.mp3` | 766638 | StavSounds | https://freesound.org/people/StavSounds/sounds/766638/ |
| `down-11.mp3` | 766639 | StavSounds | https://freesound.org/people/StavSounds/sounds/766639/ |
| `down-12.mp3` | 766640 | StavSounds | https://freesound.org/people/StavSounds/sounds/766640/ |
| `enter-down-01.mp3` | 627647 | alpinemesh | https://freesound.org/people/alpinemesh/sounds/627647/ |
| `backspace-down-01.mp3` | 380141 | yottasounds | https://freesound.org/people/yottasounds/sounds/380141/ |

原包还有 `up-01.mp3`（Foxfire- 的按键抬起音源采样，Freesound 570755）；它被复制到此处，作为 tactile 的 **letter 抬起**音源采样。Space/Enter/Backspace 的抬起近似由这唯一的通用音源采样做小幅变调/低架 EQ 适配（记录于 `docs/release_manifest.json`）。

## 包含内容

- `down-01..12.mp3` — 12 个真实单键按下片段（时长 142–256 ms；导入时解码为 48 kHz 单声道）。
- `enter-down-01.mp3` — 1 个真实 Enter 按下片段。
- `backspace-down-01.mp3` — 1 个真实 Backspace 按下片段。
- 该包**没有真实的 Space 或修饰键按下音源采样**，因此这些键的按下回退到 letter 池。抬起时：letters 使用真实的 `up-01.mp3`，Space/Enter/Backspace 使用适配近似；修饰键抬起回退到 letter 抬起池。

`tools/import_real_samples.py` 通过 ffmpeg 将 MP3 解码为 48 kHz 单声道，添加少量 +0.25% 音高变体（12 个单键中的 6 个、1 个 Enter 变体），匹配 Mod 的响度窗口，并写入 `Resources/Sounds/tactile/`。`tools/import_release_samples.py` 解码 `up-01.mp3`、调整电平，并写入 `Resources/Sounds/tactile/release/` 的 letter 抬起音源采样。完成导入后，最终交付前还会运行 `tools/normalize_sample_loudness.py` 统一响度。

[English](README.en.md)
