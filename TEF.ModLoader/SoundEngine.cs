// SPDX-License-Identifier: MIT

using System.Buffers.Binary;
using System.Numerics;
using static Terraria.ModLoader.Patch;

namespace Terraria.ModLoader;

/// <summary>用于物品和 NPC 的原版或自带音效设置。</summary>
public sealed record SoundStyle(string Name)
{
    internal ModSound? Custom { get; init; }
    public static implicit operator SoundStyle(ModSound sound) =>
        new("自带音效") { Custom = sound ?? throw new ArgumentNullException(nameof(sound)) };
}

public static unsafe class SoundEngine
{
    private static nint legacyPlay;

    public static void PlaySound(int type, Vector2? position = null, int style = 1,
        float volume = 1f, float pitchOffset = 0f)
    {
        if (legacyPlay == 0)
            legacyPlay = FindMethod(FindType("Terraria.Audio", "SoundEngine"), "PlaySound", 6);
        if (legacyPlay == 0)
            throw new MissingMethodException("Terraria.Audio.SoundEngine", "PlaySound");
        InvokeObject(legacyPlay, 0, Scalar.From(type), Scalar.From((int)(position?.X ?? -1)),
            Scalar.From((int)(position?.Y ?? -1)), Scalar.From(style), Scalar.From(volume),
            Scalar.From(pitchOffset));
    }

    internal static Action<nint> Bind(nint ownerType, string fieldName, SoundStyle style)
    {
        nint field = FindField(ownerType, fieldName);
        nint sound = FindField(FindType("Terraria.ID", "SoundID"), style.Custom is null ? style.Name : "Item8");
        if (field == 0 || sound == 0)
            throw new MissingFieldException($"音效字段不存在：{fieldName} / SoundID.{style.Name}");
        return instance =>
        {
            nint value = style.Custom is { } custom ? custom.GetGameStyle(sound) : GetObject(sound);
            if (value == 0 || !ApplySoundReference(field, instance, value))
                throw new InvalidOperationException($"无法设置音效 {style.Name}");
        };
    }

    /// <summary>读取 Resources 内的单声道或立体声 16 位 PCM WAV。</summary>
    public static ModSound LoadSound(Mod mod, string path)
    {
        string root = Path.GetFullPath(mod.Directory);
        string file = Path.GetFullPath(Path.Combine(root, path));
        if (!file.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
            StringComparison.Ordinal))
            throw new ArgumentException("音效路径必须位于 Mod 资源目录内", nameof(path));

        using var stream = File.OpenRead(file);
        if (stream.Length > 16 * 1024 * 1024)
            throw new InvalidDataException("WAV 不能超过 16 MiB");
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt32() != 0x46464952)
            throw new InvalidDataException("需要 RIFF WAV 音效");
        reader.ReadUInt32();
        if (reader.ReadUInt32() != 0x45564157)
            throw new InvalidDataException("需要 RIFF WAV 音效");

        int rate = 0, channels = 0;
        byte[]? pcm = null;
        while (stream.Length - stream.Position >= 8)
        {
            uint id = reader.ReadUInt32();
            uint size = reader.ReadUInt32();
            long end = stream.Position + size + (size & 1);
            if (end > stream.Length)
                throw new InvalidDataException("WAV 数据块不完整");
            if (id == 0x20746d66 && size >= 16)
            {
                var format = reader.ReadBytes(16).AsSpan();
                channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(format[4..]);
                if (BinaryPrimitives.ReadUInt16LittleEndian(format) != 1 ||
                    BinaryPrimitives.ReadUInt16LittleEndian(format[14..]) != 16 ||
                    channels is < 1 or > 2 || rate <= 0)
                    throw new InvalidDataException("仅支持单声道或立体声 16 位 PCM WAV");
            }
            else if (id == 0x61746164)
                pcm = reader.ReadBytes((int)size);
            stream.Position = end;
        }
        if (pcm is not { Length: > 0 } || rate == 0 || pcm.Length % (2 * channels) != 0)
            throw new InvalidDataException("WAV 缺少有效的 PCM 数据");
        return new ModSound(RegisterPcm(pcm, rate, channels));
    }
}

public sealed class ModSound
{
    private readonly nint handle;
    private nint gameStyle;
    internal ModSound(nint handle) => this.handle = handle != 0 ? handle :
        throw new InvalidOperationException("TEFKernel 无法注册音效");

    public int Play(Vector2? position = null, float volume = 1f, float pitch = 1f) =>
        PlayPcm(handle, position, volume, pitch);

    internal nint GetGameStyle(nint templateField)
    {
        if (gameStyle != 0)
            return gameStyle;
        nint template = GetObject(templateField);
        nint clone = FindMethod(FindType("System", "Object"), "MemberwiseClone", 0);
        if (template == 0 || clone == 0)
            throw new InvalidOperationException("无法创建原版音效描述对象");
        using var rooted = KeepAlive(InvokeObject(clone, template));
        if (!BindCustomSound(rooted.Handle, handle))
            throw new InvalidOperationException("无法接入原版音效播放");
        gameStyle = rooted.Handle;
        return gameStyle;
    }
}
