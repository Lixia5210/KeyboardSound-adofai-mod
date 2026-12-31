# Cap input-sounds 音源采样

本文件夹保留未修改的 **CC0 1.0 音源采样**，用于生成 KeyboardSound 六套内置样本库中的三套（deep、laptop、typewriter）：

- `deep.opus`、`laptop.opus`、`typewriter.opus` — 来自 [Cap](https://github.com/capsoftware/cap) 仓库 `crates/editor/assets/input-sounds/` 的 48 kHz 单声道 Ogg Opus 文件，commit `1b89588d682b88610aa8cc0055f41ca6ce0f2f41`。
- `samples.json` — 项目维护的小型偏移表，记录这些音源采样中每次按下片段对应的帧范围。它由 Cap 公开的 input-sounds 样本映射整理而来；不包含 Cap 源代码。
- `releases.json` — 项目维护的小型偏移表，记录 laptop 与 typewriter 音源采样中抬起片段对应的帧范围（deep 在 Cap 包中没有可用的抬起片段，其抬起来自明确标注的 Keychron 近似）。

其他音源库使用不同的 CC0 来源：`mechanical/`（`builtin:blue`）使用 Keyslam `mx-brown` 完整包中的真实 **Cherry MX Brown** 按下与抬起音源采样，音源作者为 **majod**（[Freesound 400167](https://freesound.org/s/400167/)）；`deep/`（`builtin:red`）使用上表中的 K10 按下音源采样，加上 Keyslam `keychron` 包中由 **uncouthtangents** 录制的**真实通用 Keychron 抬起音源采样**（[Freesound 721247](https://freesound.org/s/721247/)），作为已明确标注的同品牌近似；`classic/`（`builtin:classic`）使用 unicaegames 的 OpenGameArt “Keyboard Soundpack 1”，经 Clatterbox `classic` 包整理；`tactile/`（`builtin:tactile`）使用 StavSounds、alpinemesh、yottasounds、Foxfire- 的音源采样，经 Clatterbox `tactile` 包整理。参见 `third_party/keyslam-mx-brown/README.md`、`keyslam-keychron/README.md` 以及 `clatterbox-classic` / `clatterbox-tactile` 的 README。已不再使用 Cap 的旧机械键盘音源采样（AdrianoAnjos，Freesound 404298）和短期的 Lumea/grcekh HHKB 音源；它们的文件与偏移条目已移除。

Cap 的音源采样在其 input-sounds 资源说明中按 CC0 1.0（公有领域贡献）发布。Cap 自身代码为 AGPL-3.0；此处不重新分发任何 Cap 代码或文档文本。本 Mod 使用的原始音源采样署名：

| 音源库 | 原始音源采样 | 音源作者 | Freesound |
|---|---|---|---|
| deep | Keychron k10 A to + individual keys；Keychron k10 space_bar | Sadiquecat | [789628](https://freesound.org/people/Sadiquecat/sounds/789628/)、[789630](https://freesound.org/people/Sadiquecat/sounds/789630/) |
| laptop | Computer keyboard typing and keystrokes - Apple MacBook Pro 2018 | khenshom | [565645](https://freesound.org/people/khenshom/sounds/565645/) |
| typewriter | Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav | Nox_Sound | [550340](https://freesound.org/people/Nox_Sound/sounds/550340/) |

源 Opus/WAV 文件和偏移表**不包含**在已安装的 Mod/压缩包中；它们保留在源码工程中用于来源记录和复现。`tools/import_real_samples.py` 解码 Opus 文件、截取 `samples.json` 中的按下片段、为这些音源采样制作接近的音高变体、为宽键池加低架 EQ/RMS 强调，并写出 `Resources/Sounds/<音源库>/` 下的按下 WAV。`tools/import_release_samples.py` 截取 `releases.json` 中 laptop/typewriter 的抬起片段。两个脚本之后还会运行 `tools/normalize_sample_loudness.py` 做最终 −12 LUFS 母带。整个流程不使用振荡器或噪声合成。

[English](README.en.md)
