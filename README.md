# KeyboardSound

为 **A Dance of Fire and Ice（ADOFAI）** 提供真实键盘敲击声的 Unity Mod Manager（UMM）Mod。

KeyboardSound 是**只处理音频**的 Mod：它用 6 套真实采样音源预设提供按下/抬起声、固定键位的空间采样映射、基于 KPS 的按下力度模拟和独立抬起音量；不改变判定、输入处理、游戏设置或存档。

[English](README.en.md) · [更新日志](CHANGELOG.md) · [Releases](../../releases)

> **发布状态**：**KeyboardSound `1.0.0` 已正式发布**，可从 [Releases](../../releases/tag/v1.0.0) 下载 `KeyboardSound-1.0.0.zip` 与校验文件。安装 1.0.0 后，未来发布的更高版本会由 Mod 在启动时自动从 Releases 获取。

> **使用提醒（请先阅读）**：KeyboardSound 是独立第三方社区 Mod，与 7th Beat Games 及其关联公司没有隶属、合作或背书关系；7th Beat Games 不对本 Mod 提供保证，也不对使用第三方 Mod 产生的问题负责。**Mod 和 Unity Mod Manager 可能影响游戏稳定性或导致崩溃；游戏更新后如出现兼容性问题，请先移除 UMM 与本 Mod，等待兼容版本。** 本 Mod 仅面向 PC，只添加音频反馈，不提供游戏优势、不绕过账号/授权/DLC 检查、不包含游戏文件；启用后 UMM、游戏或 Mod 日志会记录已加载 Mod 的信息。详见 [使用提醒](DISCLAIMER.md)。

## 下载与安装

**当前版本：`1.0.0`**。发布文件为 `KeyboardSound-1.0.0.zip`，见 [Releases](../../releases/tag/v1.0.0) 或 [全部 Releases](../../releases)。

要求：

- Windows（开发与测试环境为 Windows）
- A Dance of Fire and Ice **3.4.2**（Unity 6000.3.25f1）
- Unity Mod Manager **0.33.3.0** 或更新版本

仅在 3.4.2 上测试过；其他游戏或 UMM 版本不保证兼容。

安装：

1. 关闭游戏。
2. 安装 Unity Mod Manager（若尚未安装）。
3. 从 Releases 下载 `KeyboardSound-1.0.0.zip`（同时提供 `SHA256SUMS.txt`）。
4. 解压后确保 `Info.json`、`KeyboardSound.dll`（稳定引导器）、`KeyboardSound.Core.dll`（Mod 核心）、`DISCLAIMER.md`、`Resources/`、`CustomSounds/` 直接位于：

   ```text
   ...\A Dance of Fire and Ice\Mods\KeyboardSound\
   ```

5. 启动游戏，在 UMM 中打开 KeyboardSound 设置。

更新已有安装时：

- 先关闭游戏。
- 保留 `Settings.xml` 和 `CustomSounds/` 中你自己的文件。
- 用新版本替换 `Info.json`、`KeyboardSound.dll`、`KeyboardSound.Core.dll`、`Resources/`；如 UMM 生成了旧 `KeyboardSound.dll.*.cache`，一并删除。日常更新只需启动游戏，不需要手动替换。
- 如果手动降级或重装，请同时删除仅用于存放自动更新缓存的 `Versions/` 与 `UpdateCache/`，再放入目标版本文件。

发布包不包含 `Settings.xml`。全新安装的默认值：

| 设置 | 默认值 |
|---|---|
| 总开关 | 开启 |
| 总音量 | 100% |
| 抬起音量 | 60% |
| 仅在关卡游玩时生效 | 开启 |
| 单一采样模式 | 关闭 |
| 根据 KPS 模拟按键力度 | 开启 |
| 界面语言 | 简体中文（`zh-CN`） |
| 预设 | `builtin:blue` — 樱桃茶轴 · 温润 |
### 自动更新

从本版本开始，每次启动游戏且 Mod 启用时，稳定引导器 `KeyboardSound.dll` 会在后台自动向本仓库的 GitHub **公开发布版（latest release，不含草稿和预发布）** 检查版本。整个过程不需要 Token、账号或手动下载：

1. 只有远程版本高于当前已安装的最高版本时才开始下载；相同、较旧版本或仓库尚无发布版时保持现状。
2. 发布包必须是 `KeyboardSound-<版本>.zip`（例如 `KeyboardSound-1.0.1.zip`），发布中还必须提供 `SHA256SUMS.txt`。下载链接必须属于 `Lixia5210/KeyboardSound-adofai-mod` 的 GitHub Releases。
3. 引导器校验压缩包的 SHA-256、发布资产大小以及 GitHub API 提供的 `sha256` 摘要（若有），并拒绝校验和缺失/冲突、版本不符、路径穿越、文件过大、缺少 210 个内置 WAV、缺少资源文档或核心组件的包。
4. 校验通过后，完整包会先解压到临时目录，再移到 `Mods\KeyboardSound\Versions\<版本>\`；当前基线文件不被覆盖。在新核心激活成功前，安装不会被当作完成。
5. 新核心 `KeyboardSound.Core.dll` 从版本目录以字节方式加载，**本次启动立即使用新版本，无需退出或重启游戏**。`Settings.xml`、自定义 `CustomSounds` 和按键过滤始终保留在原来的 `Mods\KeyboardSound` 根目录，升级不会改动它们。
6. 断网、GitHub 不可达、无发布版、校验失败、解压/安装失败或新核心加载失败时，继续使用原有可用版本，并在 UMM 设置页底部与 `Log.txt` 的 `[Update]` 行显示状态；不会因更新失败而让游戏卡死。

`KeyboardSound.dll` 是尽量保持稳定的引导器，正常功能迭代放在 `KeyboardSound.Core.dll`。若未来发布包也包含新版引导器，它会被放到基线位置供**下一次启动**采用；当前进程仍用已加载的旧引导器，但会直接加载本次的新核心。已加载失败的新版本会写入 `.load-failed` 标记而回退到旧版，避免每次启动重复下载同一个损坏版本；删除该标记可手动重试。

发布新版本时，维护者需要同步提升所有版本号（`Info.json`、`KeyboardSound.Core.csproj`、`KeyboardSound.csproj`、`Plugin.Version`、`tools/build.ps1`），创建 tag `v<版本>` 的非草稿、非预发布 GitHub Release，并同时上传 `KeyboardSound-<版本>.zip` 与只含该 ZIP 行的 `SHA256SUMS.txt`。当前已发布 `v1.0.0`；由于 1.0.0 已经是最新版本，自动下载只会在以后发布更高版本（例如 `v1.0.1`）时触发。

## 功能

### 六套内置预设

| 预设 | 文件夹 | 按下 WAV | 抬起 WAV | 合计 |
|---|---|---:|---:|---:|
| 樱桃茶轴 · 温润（`builtin:blue`） | `mechanical` | 57 | 7 | 64 |
| K10 机械键盘 · 深润（`builtin:red`） | `deep` | 22 | 9 | 31 |
| 苹果笔记本 · 轻敲（`builtin:laptop`） | `laptop` | 18 | 12 | 30 |
| 复古打字机 · 敲击（`builtin:typewriter`） | `typewriter` | 10 | 7 | 17 |
| 经典办公 · 利落（`builtin:classic`） | `classic` | 24 | 19 | 43 |
| 触感键盘 · 厚实（`builtin:tactile`） | `tactile` | 21 | 4 | 25 |
| **合计** | | **152** | **58** | **210** |

210 个内置 WAV 均为单声道、48 kHz、16-bit PCM，素材来自 CC0 1.0 真实采样，并统一到 K 加权目标响度 **−12.0 LUFS**、峰值上限 0.98。等响度不代表等峰值或等普通 RMS。

### 选样与空间映射

- 每个物理键固定一个主样本；同一键重复按下始终使用同一样本，不做随机换样或随机声像。
- 正常模式下，按键在标准 104 键 ANSI 布局上的物理位置决定样本索引；再叠加约 ±0.4% 的固定音高偏移和最多约 −0.4 dB 的边缘音量衰减。
- 因此相邻键使用相同或相邻样本，远键差别更大。
- Space 使用其解析池中最长的 clip。
- 机械轴预设（`builtin:blue`）的 W 从异常长的 `letter-07.wav` 单独改为 `letter-04.wav`，同时不与紧邻键 Q、E、2、3、S 共用样本。
- 没有对应音源采样的键型会按回退顺序取声：Enter/Backspace 可先用 Space 池，再回退 general、letter，最后尝试任意可用池。

### KPS 模拟按键力度

开启“根据 KPS 模拟按键力度”后，所有已启用键共用一个力度档。力度档本身只改变按下声增益，不改变音色或采样；另有两键交替、同键连续两条规则会对符合条件的按下与抬起声附加随机偏移（见下）。

| 全局 KPS | 按下增益 |
|---|---:|
| 低于 3.5 | −12 dB |
| 3.5 至低于 5.0 | −6 dB |
| 5.0 至低于 6.5 | −3 dB |
| 6.5 及以上 | 0 dB |

- 30 ms 内的多个按下算同一组，只有组间间隔更新 KPS。
- 瞬时 KPS = `1 / Δt`，限制在 0.1–15。
- 首个可测组直接使用瞬时值；之后每组按 50% 向新值平滑。
- 连续约 2 秒无按键后历史重置。
- 没有可用历史时，用游戏实时有效 BPM ÷ 60 作初始估算。
- 启用异步输入且条件满足时使用原生事件时间戳；否则使用帧时间（受帧率量化影响）。
- KPS 是全局、近似的手感模拟，不是左右手独立力度或真实压力，也不是游戏输入的一部分。

### 两键交替随机音量

当“根据 KPS 模拟按键力度”开启且采集上下文有效时：

- 当前平滑后的全局 KPS 在 **6–12（含边界）**；
- 最近 6 次实际发声的单键按下严格在两个不同按键之间交替（ABABAB 或 BABABA）；
- 出现第三个键、同一批多键、相邻按下间隔小于 30 ms 的和弦/近同时按键，或超过 2 秒的空闲会中断交替。

满足时，从第 6 次按下开始，之后仍在交替且 KPS 达标的每次按下，以及这两个键的每次抬起，都各自获得独立的均匀随机 **±1.0 dB** 音量偏移；前 5 次不随机。按下与抬起不共用同一个随机值；抬起随机还要求释放时交替状态与 KPS 范围仍成立，且释放键是这两个键之一。随机系数乘在现有 KPS 力度、空间增益或抬起增益之上，不改变音源、音高、时序或延迟。

Unity 的 `AudioSource.volume` 上限为 1.0；在最大 KPS 档且基础音量接近上限时，+1 dB 的正向偏移可能被部分截断，−侧始终完全生效。随机增益可能增加削波风险。

### 同键连续随机音量

当“根据 KPS 模拟按键力度”开启且采集上下文有效时，**无论 KPS 多少**：

- 最近 3 次实际发声的单键按下都是同一个键；
- 相邻按下间隔不超过 0.5 秒（等于 0.5 秒仍有效）。

满足时，从第 3 次按下开始，该键的每次按下和每次抬起都各自获得独立的均匀随机 **±1.0 dB** 音量偏移；前 2 次不随机。按下与抬起不共用同一个随机值；抬起随机还要求释放时仍是该键的连续段，且最近一次按下距释放不超过 0.5 秒。换成另一个键会从该键重新计数；和弦（同一批多键或相邻按下小于 30 ms）会打断；超过 0.5 秒的空闲会重置。该规则不检查 KPS 范围，但受 KPS 模拟总开关控制；随机系数同样乘在现有增益上，不改变音源、音高、时序或延迟。Unity 音量上限与削波说明同上。

### 其他控制

- **抬起音量**：独立 0–100% 系数，与总音量相乘，默认 60%。内置样本已等响，因此 100% 表示使用抬起样本库的完整响度，不再保证比按下声轻。
- **单一采样模式**：所有键使用当前预设的首个按下样本（抬起也固定首个抬起样本）。
- **仅在关卡游玩时生效**：默认开启，只在正式关卡输入窗口发声；关闭后，游戏窗口聚焦时任何前台状态下的物理键盘键都会发声。
- **单独按键开关**：104 键图中点击切换是否发声；只过滤声音，不改变游戏识别。
- **界面语言**：简体中文 / English / 한국어，在设置窗口顶部切换并保存到 `Settings.xml`。
- **自定义音色**：把 WAV 放入 `CustomSounds/`，或使用子文件夹建立多样本预设。详见 [自定义音色说明](CustomSounds/README.txt)。

### 仅音频

KeyboardSound 不使用 Harmony、私有反射、输入注入、判定/得分/关卡调用；只读公开输入状态，用自有 `AudioSource` 播放声音，不修改 `AudioListener.volume` 或任何游戏音量设置。

## 工作原理

### 声部与音量

- 16 个逻辑声部，每声部由 2 个同相 `AudioSource` 叠加（共 32 个源）；声部占满时复用最老的声部。
- 单声部预算按当前 `AudioListener.volume` 补偿，使峰值为 0.98 的样本在游戏最大全局音量下经过监听后约为 0.95。
- **1–2 个活动逻辑声部不衰减**；从 3 个起每声部乘 `2 / 活动声部数`（3 个约 −3.5 dB，4 个约 −6 dB）。
- 代价是前两个声部的峰值同向叠加时可能超过满刻度，游戏音乐和其他音效也占用输出余量；Mod 目前没有限幅器或软削波。

### 设置兼容性

设置当前为 `SchemaVersion` 6。旧文件在加载/保存时迁移：

- 没有 `ReleaseVolume` 的旧文件补 0.6。
- Schema 5 以前的文件 `ForceFromKps` 补开启。
- Schema 6 以前的文件 `Language` 补 `zh-CN`。
- 其余有效值（主音量、按键过滤、预设等）保留。

`Settings.xml` 由 UMM 保存在 Mod 目录中；`DisabledKeys` 只保留合法的键盘键。

### 自定义样本

- `CustomSounds/` 顶层单个 `.wav` → 一个单样本预设。
- 子文件夹中有多个 `.wav` → 一个多样本预设。
- 文件名前缀决定池：`letter-`、`space-`、`enter-`、`backspace-`、`modifier-`；无前缀进入 `general`。
- 可选 `release/` 子文件夹放抬起 WAV，前缀规则相同。
- 支持 PCM 8/16/24/32-bit 或 IEEE float 32-bit、`WAVE_FORMAT_EXTENSIBLE`、1–8 声道、8–192 kHz、最长 5 秒、单文件最大 16 MiB；内存中统一解码为单声道。
- 最多 64 个自定义预设。每个自定义预设按下每池 32、总 64；抬起每池 16、总 64。
- 自定义文件只做整库峰值归一，**不会**自动套用内置样本的 −12 LUFS 响度母带流程；如需听感一致，请自行准备。
- 修改文件后点“重新扫描并重载 WAV”，不需要重启。

## 从源码构建

需要：

- .NET SDK 8 或更新（测试项目目标 `net8.0`）
- Windows PowerShell
- 已安装的 A Dance of Fire and Ice，包含 `A Dance of Fire and Ice_Data\Managed` 下的游戏程序集、UMM 和 `SkyHook.Unity.dll`

构建脚本必须显式传入游戏目录：

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -GameDir "C:\path\to\A Dance of Fire and Ice"
```

加上 `-Install` 会把构建结果安装到 `Mods\KeyboardSound`。游戏运行中脚本会拒绝执行。输出：

```text
..\dist\KeyboardSound\
..\release\KeyboardSound-1.0.0.zip
```

离线测试：

```powershell
dotnet run --project tests\KeyboardSound.Tests\KeyboardSound.Tests.csproj -c Release
```

构建脚本会依次编译 `KeyboardSound.Core.csproj`（可热更新核心）和 `KeyboardSound.csproj`（稳定引导器/更新器），再运行测试。1.0.0 共有 16 项离线测试：210 个 WAV 契约与响度目标、声部池与并发、选样与 W 覆盖、KPS 模型与两键交替/同键连续随机资格、WAV 解码边界、zh-CN/en/ko 文本表，以及更新版本/清单/校验和解析、下载校验与原子安装、异常包拒绝和旧版回退。

### 重新生成音频资产（可选）

仅在修改源采样音源时需要。要求 Python 3.10+、NumPy、ffmpeg：

```powershell
python tools\import_real_samples.py --ffmpeg "<path-to-ffmpeg.exe>"
python tools\import_release_samples.py --ffmpeg "<path-to-ffmpeg.exe>"
python tools\normalize_sample_loudness.py
```

两个导入脚本会以导入阶段电平覆盖内置 WAV 和 manifest；必须在之后运行最终母带脚本，把 210 个文件统一到交付的 −12.0 LUFS。**不要对已经母带过的文件重复运行最终脚本**，边缘淡入淡出会累积。导入阶段的 RMS 窗口和宽键 RMS 奖励属于中间处理，不代表交付文件的相对电平。

## 目录

```text
src/            C# 运行时、设置、音频引擎、UI、本地化；src/Bootstrap 为稳定引导器与自动更新器
src/Bootstrap/  版本检查、发布清单解析、SHA-256 校验、ZIP 安全解压、原子安装与按字节加载核心
Resources/      210 个内置 WAV、许可证、详细署名
CustomSounds/   用户自定义目录（仓库内仅含说明）
third_party/    CC0 采样源音源和切割表及来源说明
tools/          导入、最终母带、构建脚本
tests/          离线测试工程
docs/           音频与发布 manifest
```

## 署名与许可

- **原创材料（代码、二进制、构建与测试脚本、文档、翻译、界面文字、音频处理材料、标志与宣传图文等）**：Copyright © 2026 lixia KeyboardSound，**All Rights Reserved（ARR，保留所有权利／专有许可）**。未经事先书面许可，不得修改、复制、再发布、转售或用于商业用途；有限授权与完整条款见 [LICENSE](LICENSE)。本项目不是开源项目。
- **内置音频**：210 个 WAV 是 CC0 1.0 音源采样的编辑衍生文件，仍按 CC0 1.0 提供，不受 ARR 限制；见 [Resources/Sounds/LICENSE.txt](Resources/Sounds/LICENSE.txt) 和 [Resources/Sounds/CREDITS.md](Resources/Sounds/CREDITS.md)。原始音源采样与项目维护的切割表位于 [third_party/](third_party/)。
- **音源采样署名**：majod（Cherry MX Brown，经 Keyslam `mx-brown`）；Sadiquecat（Keychron K10 按下，经 Cap）与 uncouthtangents（Keychron 抬起，经 Keyslam `keychron`）；khenshom（MacBook Pro 2018）与 Nox_Sound（打字机），经 Cap；unicaegames（经典办公，经 Clatterbox）；StavSounds、alpinemesh、yottasounds、Foxfire-（触感，经 Clatterbox）。
- **近似说明**：部分预设的 Space/Enter/Backspace 抬起由通用抬起样本做小幅变调/低架适配；K10 抬起来自另一块 Keychron 键盘/音源。详见 manifest 与署名文件。
- 本 Mod 与游戏作者、UMM 作者及音源作者无隶属关系，也未获其背书；不包含游戏或 UMM 文件。

## 已知限制

- 只在 ADOFAI 3.4.2 / UMM 0.33.3.0 上测试，其他版本不保证兼容。
- KPS 力度档本身是全局响度模拟，不是真实压力或左右手力度，只影响按下声增益；两键交替和同键连续的随机 ±1 dB 是独立规则，也会作用于符合条件的抬起声。
- 1–2 个声部不衰减，和弦或密集段落叠加时可能超过满刻度；没有内置限幅器。
- 部分宽键和修饰键使用近似或回退音源，并非每个物理键都有独立音源。
- 自动化测试只覆盖纯逻辑；实际游戏内的 UI 排版与听感仍需在目标环境确认。
- 自动更新依赖 GitHub 公开发布版 API（未登录请求每小时限额，受网络/代理影响）；离线或失败时使用已安装版本。更新器只做完整性校验，不提供发布者数字签名，安全性依赖 GitHub HTTPS 与仓库账号安全。
- 新核心热加载失败时会回退旧版并记录 `.load-failed`；正在播放的长音不会跨进程迁移，更新只在下一次游戏启动时检查与切换。引导器自身的新二进制若随包发布，在下一次启动生效。
- 自定义样本不会自动匹配内置音源的响度。

## 链接

- [English README](README.en.md)
- [更新日志](CHANGELOG.md)
- [音频与发布 manifest](docs/)
- [第三方源音源](third_party/)
- [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)
