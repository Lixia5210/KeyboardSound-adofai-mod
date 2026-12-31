# 内置音源署名（1.0.0）

所有内置 WAV 均为 CC0 1.0 音源采样的衍生文件。完整许可说明见 [LICENSE.txt](LICENSE.txt)。未使用合成器或振荡器素材。

| 音源库 / 预设 | 按下音源采样 | 抬起音源采样 | 许可 |
|---|---|---|---|
| `mechanical/release/` 与 `mechanical/` → `builtin:blue`“樱桃茶轴 · 温润” | majod — Mechanical Keyboard Cherry MX Brown，24 个字符按键（alpha）音源采样 + 14 个宽键音源采样，经 Keyslam `mx-brown` 包（[Freesound 400167](https://freesound.org/s/400167/)） | 同一 Keyslam `mx-brown` 包中的 4 个真实通用抬起音源采样（字母键）；Space/Enter/Backspace 的抬起由最长通用抬起音源采样适配 | CC0 1.0 |
| `deep/` → `builtin:red`“K10 机械键盘 · 深润” | Sadiquecat — Keychron k10 A to + individual keys 与 Keychron k10 space_bar（[789628](https://freesound.org/people/Sadiquecat/sounds/789628/)、[789630](https://freesound.org/people/Sadiquecat/sounds/789630/)），经 Cap 整理 | **Keyslam `keychron` 包中的 6 个真实通用抬起音源采样**（uncouthtangents — Keyboard Typing 80 WPM，[Freesound 721247](https://freesound.org/s/721247/)）；来自不同的 Keychron 键盘/音源采样环境，已明确标注为近似；宽键抬起由最长通用抬起音源采样适配 | CC0 1.0 |
| `laptop/` → `builtin:laptop`“苹果笔记本 · 轻敲” | khenshom — Computer keyboard typing and keystrokes - Apple MacBook Pro 2018（[565645](https://freesound.org/people/khenshom/sounds/565645/)），经 Cap 整理 | 同一音源采样中 Cap 的真实抬起切片：5 个 letter、2 个 space、2 个 enter、2 个 backspace、1 个 modifier | CC0 1.0 |
| `typewriter/` → `builtin:typewriter`“复古打字机 · 敲击” | Nox_Sound — Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav（[550340](https://freesound.org/people/Nox_Sound/sounds/550340/)），经 Cap 整理 | 同一音源采样中 Cap 的真实抬起切片：4 个 letter、1 个 space、1 个 enter、1 个 backspace | CC0 1.0 |
| `classic/` → `builtin:classic`“经典办公 · 利落” | unicaegames — Keyboard Soundpack 1，16 个单键音源采样，经 Clatterbox `classic` 包（[OpenGameArt](https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes)）；取每个 250 ms 文件的前半段按下 | 同一批 16 个文件的抬起半段：16 个真实 letter 抬起音源采样；宽键抬起由最长真实抬起半段适配 | CC0 1.0 |
| `tactile/` → `builtin:tactile`“触感键盘 · 厚实” | StavSounds 12 个单键音源采样；alpinemesh 的 Enter；yottasounds 的 Backspace，经 Clatterbox `tactile` 包 | Foxfire- — 按键抬起（[Freesound 570755](https://freesound.org/people/Foxfire-/sounds/570755/)），Clatterbox `up-01.mp3`：1 个真实通用抬起音源采样；宽键抬起由它适配 | CC0 1.0 |

触感（tactile）按下音源采样来源页面：StavSounds [766628](https://freesound.org/people/StavSounds/sounds/766628/)–766635 与 766637–766640；alpinemesh [627647](https://freesound.org/people/alpinemesh/sounds/627647/)；yottasounds [380141](https://freesound.org/people/yottasounds/sounds/380141/)。

## 源音源包与处理

- **mechanical**：使用完整的 [Keyslam `mx-brown` 包](https://keyslam.com/sounds/mx-brown/)（一个 48 kHz FLAC 及其 JSON）：24 个字符按键（alpha）按下音源采样、14 个宽键按下音源采样、4 个通用抬起音源采样。14 个宽键按下音源采样全部进入一个共享宽键池；KeyboardSound 不再按 soft/medium/hard/slam 分组。Enter/Backspace 没有独立音源采样，因此回退到该 Space 池；修饰键回退到字母池。4 个真实抬起音源采样进入 letter 抬起池。不重新分发 Keyslam 的应用代码。
- **deep**：K10 按下音源采样来自 Cap 的 `deep.opus`，共 15 个音源采样。Cap 的 K10 片段没有抬起音源采样，因此 K10 的抬起池使用 Keyslam `keychron` 包中的真实 Keychron 抬起音源采样；这是不同音源采样，并已标注为近似。K10 的 Space/Enter/Backspace 抬起由该包最长的通用抬起音源采样适配。仅保留 Cap 的 CC0 音频和我们维护的偏移表（`samples.json`、`releases.json`）；Cap 代码为 AGPL-3.0，不在此重新分发。
- **laptop/typewriter**：使用 Cap 的 `laptop.opus` 和 `typewriter.opus`，其中 `samples.json` 提供真实按下片段，`releases.json` 提供各键型的真实抬起片段。不重新分发 Cap 源代码。
- **classic**：16 个 Clatterbox `classic` WAV，最初来自 unicaegames 的 OpenGameArt 包。每个 250 ms 文件包含一次按下和一次抬起瞬态；导入时在测得的波谷处切分（`CLASSIC_SPLIT_MS`）。只有字母键音源采样，因此所有按下/抬起的宽键与修饰键都回退到字母池；没有真实 Space 按下样本。3 个宽键抬起由最长的真实抬起半段适配。不重新分发 Clatterbox 代码或文档文本。
- **tactile**：12 个单键 MP3、1 个 Enter 和 1 个 Backspace，来自 Clatterbox `tactile` 包，另加其 `up-01.mp3` 抬起音源采样。音源采样来自不同键盘/麦克风；没有真实的 Space 或修饰键按下/抬起音源采样，因此这些键回退到字母池。3 个宽键抬起由唯一真实抬起音源采样适配。不重新分发 Clatterbox 代码或文档文本。

`tools/import_real_samples.py` 为每个按下基础音源采样写入一份原始音高副本，并为部分基础音源采样各添加**一个** +0.25% 变速变体。它会裁掉起音前的静音（保留约 1 ms pre-roll）、在有真实样本的早期宽键池应用低架 EQ/RMS 强调、做一次峰值/RMS 母带、去直流并给边缘淡入淡出；不使用振荡器/噪声合成，也不做波形塑形失真。`tools/import_release_samples.py` 选取真实抬起音源采样、切分 classic 文件、生成宽键抬起适配（Space −1.0%/+2.5 dB @190 Hz；Enter −0.6%/+1.5 dB @200 Hz；Backspace −1.5%/+3.0 dB @180 Hz），并把它们做得比按下更轻（标称峰值 0.90 ±0.4 dB，上限 0.98；RMS 约 −19.5…−15.5 dBFS，宽键允许 +1.5 dB）。每个抬起文件是否适配、使用的原始音源采样都记录在 `docs/release_manifest.json`。

**1.0.0 最终交付响度：** 上述导入阶段处理完成后，全部 210 个交付 WAV 再经 `tools/normalize_sample_loudness.py` 处理一次：去直流、BS.1770 K 加权（非门控整段均方）归一化到 **−12.0 LUFS**、峰值 ≤0.98，仅在需要提升时使用预读峰值限幅器，并加 0.5 ms 边缘淡入淡出。导入阶段的 RMS/峰值窗口和宽键 RMS 奖励属于历史处理细节；交付文件在 K 加权响度上相等，但不代表峰值或普通 RMS 相等。不要对已经母带过的文件重复运行最终工具（边缘淡入淡出会累积）。

## 宽键抬起说明

下列抬起音源采样**不是** Space/Enter/Backspace 各自独立的音源采样：

- mechanical 的 Space/Enter/Backspace：分别由最长的真实通用 MX Brown 抬起音源采样适配；
- deep 的 Space/Enter/Backspace：分别由最长的真实通用 Keychron 抬起音源采样适配（该音源采样本身来自与 K10 按下不同的键盘）；
- classic 的 Space/Enter/Backspace：分别由最长的真实 classic 字母抬起音源采样适配；
- tactile 的 Space/Enter/Backspace：分别由其唯一的通用抬起音源采样适配。

laptop 与 typewriter 的宽键抬起是 Cap 提供的真实按键类别片段。其余抬起音源采样（回退到字母池的键）使用所在音源库/包中的真实通用抬起音源采样。

## 样本数量（1.0.0）

按下 WAV（`Resources/Sounds/<pack>/*.wav`）：

| 池 | mechanical（MX Brown） | deep（K10） | laptop（MacBook） | typewriter | classic（Office） | tactile |
|---|---:|---:|---:|---:|---:|---:|
| letter | 36 | 10 | 7 | 6 | 24 | 18 |
| space | 21 | 3 | 3 | 1 | 0 | 0 |
| enter | 0 | 3 | 3 | 2 | 0 | 2 |
| backspace | 0 | 3 | 3 | 1 | 0 | 1 |
| modifier | 0 | 3 | 2 | 0 | 0 | 0 |
| **合计** | **57** | **22** | **18** | **10** | **24** | **21** |

按下合计 **152** = 102 个真实基础音源采样 + 50 个变体（mechanical 19、deep 7、laptop 6、typewriter 3、classic 8、tactile 7）。

抬起 WAV（`Resources/Sounds/<pack>/release/*.wav`）：

| 池 | mechanical | deep | laptop | typewriter | classic | tactile |
|---|---:|---:|---:|---:|---:|---:|
| letter | 4 | 6 | 5 | 4 | 16 | 1 |
| space | 1 | 1 | 2 | 1 | 1 | 1 |
| enter | 1 | 1 | 2 | 1 | 1 | 1 |
| backspace | 1 | 1 | 2 | 1 | 1 | 1 |
| modifier | 0 | 0 | 1 | 0 | 0 | 0 |
| **合计** | **7** | **9** | **12** | **7** | **19** | **4** |

抬起合计 **58** = 46 个真实抬起音源采样 + 12 个宽键抬起近似。总计 **210** 个 WAV。

mechanical、typewriter、classic、tactile 的修饰键按下回退到字母池；mechanical 的 Enter/Backspace 按下回退到共享 Space 池，classic 的 Enter/Backspace 按下回退到字母池；classic 与 tactile 的 Space/Enter/Backspace 按下回退到字母池（tactile 拥有真实的 Enter/Backspace）。mechanical、deep、typewriter、classic、tactile 的修饰键抬起回退到字母池。

已不再使用的旧 mechanical 音源（Keyslam `mx-blue`/Cherry MX Blue、EricsSoundschmiede Freesound 382057；更早的 Lumea/grcekh 与 Cap/AdrianoAnjos 音源）及其文件和条目已移除。

---

英文版本（源码仓库）：docs/en/audio-credits.md
