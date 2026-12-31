namespace KeyboardSound
{
    /// <summary>Metadata for one WAV shipped inside the mod's Resources/Sounds folder.</summary>
    internal sealed class BuiltInPreset
    {
        public readonly string Id;
        public readonly string FolderName;
        public readonly string DisplayName;
        public readonly string Description;

        public BuiltInPreset(string id, string folderName, string displayName, string description)
        {
            Id = id;
            FolderName = folderName;
            DisplayName = displayName;
            Description = description;
        }
    }

    internal static class BuiltInPresets
    {
        public const string DefaultId = "builtin:blue";

        public static readonly BuiltInPreset[] All =
        {
            new BuiltInPreset(
                "builtin:blue",
                "mechanical",
                "樱桃茶轴 · 温润",
                "Cherry MX Brown 音源采样与少量变体：柔和的段落手感、温润的 clack；宽键音源采样统一用于空格/回车/退格。"),
            new BuiltInPreset(
                "builtin:red",
                "deep",
                "K10 机械键盘 · 深润",
                "Keychron K10 音源采样与轻微变体：深润的 thock；空格、回车、退格、修饰键加重低频。"),
            new BuiltInPreset(
                "builtin:laptop",
                "laptop",
                "苹果笔记本 · 轻敲",
                "MacBook Pro 2018 音源采样与轻微变体：轻而清晰；空格、回车、退格加重低频。"),
            new BuiltInPreset(
                "builtin:typewriter",
                "typewriter",
                "复古打字机 · 敲击",
                "Nox Sound 复古打字机音源采样与轻微变体：金属敲击感；空格、回车、退格更厚重。"),
            new BuiltInPreset(
                "builtin:classic",
                "classic",
                "经典办公 · 利落",
                "Cherry KC 1000 办公键盘音源采样与少量变体：轻快、干脆；只提供单键音源采样，空格、回车、退格与修饰键回退到字母池。"),
            new BuiltInPreset(
                "builtin:tactile",
                "tactile",
                "触感键盘 · 厚实",
                "触感机械键盘音源采样与少量变体：单键、回车、退格为真实采样；空格与修饰键回退到字母池。"),
        };
    }
}
