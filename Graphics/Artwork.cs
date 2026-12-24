// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using System.IO.Compression;
using System.Runtime.InteropServices;

namespace SmashTV;

internal sealed class Artwork
{
    public static string PathFor(string name) => Path.Combine(AppContext.BaseDirectory, "Resources", "Art", name);

    private readonly Dictionary<string, Sprite> m_frames = new();
    private readonly Dictionary<Sprite, Sprite> m_alternates = new();
    private readonly Sprite[] m_pickups = new Sprite[Enum.GetValues<Bonus>().Length];
    public Sprite this[string key] => m_frames[key];
    public Sprite this[Bonus type] => m_pickups[(int)type];
    public Sprite Uniform(Sprite sprite, bool alternate) => alternate ? m_alternates[sprite] : sprite;

    public Artwork()
    {
        foreach (var name in new[] { "Arena", "Player", "Grunts", "Heavies", "Tanks", "Boss", "Pickups" })
            Load(name + ".sprite");

        foreach (var type in Enum.GetValues<Bonus>())
            if (type != Bonus.None) m_pickups[(int)type] = m_frames[type.ToString().ToUpperInvariant()];
    }

    // SVS1 packs contain a Brotli stream of named frames. Each frame stores its
    // dimensions, signed pivot and one or two tightly packed BGRA pixel planes.
    private void Load(string name)
    {
#if BROWSER
        using var data = typeof(Artwork).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
#else
        using var file = File.OpenRead(PathFor(name));
        Span<byte> signature = stackalloc byte[4];
        file.ReadExactly(signature);
        if (!signature.SequenceEqual("SVS1"u8))
            throw new InvalidDataException($"Unknown sprite format in {name}.");

        using var data = new BrotliStream(file, CompressionMode.Decompress);
#endif
        using var reader = new BinaryReader(data);
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            int width = reader.ReadUInt16(), height = reader.ReadUInt16();
            int x = reader.ReadInt16(), y = reader.ReadInt16();
            bool alternate = reader.ReadBoolean();
            if (width is 0 or > Screen.Width || height is 0 or > Screen.Height)
                throw new InvalidDataException($"Invalid dimensions for {key} in {name}.");

            var sprite = ReadSprite();
            m_frames.Add(key, sprite);
            if (alternate) m_alternates.Add(sprite, ReadSprite());

            Sprite ReadSprite()
            {
                var pixels = new int[width * height];
                data.ReadExactly(MemoryMarshal.AsBytes(pixels.AsSpan()));
                if (!BitConverter.IsLittleEndian)
                    System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(pixels, pixels);
                return new Sprite(width, height, x, y, pixels);
            }
        }
    }
}
