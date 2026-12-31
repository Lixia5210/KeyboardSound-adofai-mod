# Clatterbox “Classic Office” 音源采样（CC0）

本文件夹保留用于 `builtin:classic` / **经典办公 · 利落** 预设的 16 个未修改单键 WAV。

## 来源与许可

- 包：Clatterbox 内置包 `classic`（“Classic Office”），来自 [Clatterbox 仓库](https://github.com/zordhalo/clatterbox) 的 `src-tauri/resources/packs/classic/`。
- 原始来源：[Keyboard Soundpack 1 — Typing and Single Keystrokes](https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes)，作者 **unicaegames**，以 **CC0 1.0** 发布。
- 原包的音源采样说明称键盘为 **Cherry KC 1000**，用 Shure SM7B 录制，之后用 iZotope Neutron 2 后期处理（仅供参考；不是 KeyboardSound 的声明）。
- Clatterbox 从 32 个 “Single Keys” 音源采样中选出 16 个，以 `down-01..16.wav` 提供；这些文件原样复制到此处。
- Clatterbox 仓库的代码为 Apache-2.0；音频包为 CC0。此处不重新分发任何 Clatterbox 应用代码或文档文本。

## 包含内容

- `down-01.wav` … `down-16.wav` — 48 kHz 立体声、16-bit、每个 250 ms。每个文件包含**两个**瞬态：按下和抬起。导入时将 16 个文件切分为按下与抬起半段；前半段进入 letter 按下池，后半段进入 letter 抬起池。
- 该包中**没有单独的 Space / Enter / Backspace / 修饰键音源采样**，因此 Mod 对这些键回退到 letter 池（预设说明中已写明）。
- 没有单独的宽键按下/抬起音源采样；Space/Enter/Backspace 的抬起由最长的真实抬起半段做小幅变调/低架 EQ 适配（记录于 `docs/release_manifest.json`）。

`tools/import_real_samples.py` 将这些 WAV 解码为 48 kHz 单声道，在测得的波谷处切分按下与抬起（见 `CLASSIC_SPLIT_MS`），为按下半段添加少量 +0.25% 音高变体（16 个中的 8 个），调整到 Mod 的 RMS/峰值窗口，并写入 `Resources/Sounds/classic/`。`tools/import_release_samples.py` 调整 16 个真实抬起半段的电平，并写入 `Resources/Sounds/classic/release/`。完成导入后，最终交付前还会运行 `tools/normalize_sample_loudness.py` 统一响度。

[English](README.en.md)
