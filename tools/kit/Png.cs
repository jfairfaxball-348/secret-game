using System.Buffers.Binary;
using System.IO.Compression;

namespace SecretGame.Kit;

/// <summary>Writes a picture of 8-bit red, green and blue.</summary>
internal static class Png
{
    public static void Write(string path, int width, int height, byte[] rgb)
    {
        using var file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), height);
        head[8] = 8;
        head[9] = 2;
        Chunk(file, "IHDR", head);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
            for (int y = 0; y < height; y++)
            {
                zip.WriteByte(0);
                zip.Write(rgb, y * width * 3, width * 3);
            }
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", []);
    }

    private static void Chunk(Stream to, string name, byte[] body)
    {
        var bytes = new byte[body.Length + 12];
        BinaryPrimitives.WriteInt32BigEndian(bytes, body.Length);
        for (int i = 0; i < 4; i++) bytes[4 + i] = (byte)name[i];
        body.CopyTo(bytes, 8);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(body.Length + 8), Core.Util.Checksum.Crc32(bytes.AsSpan(4, body.Length + 4)));
        to.Write(bytes);
    }
}
