using System.Buffers.Binary;

namespace NewSpace.Api;

public static class MediaValidation
{
    public static string? Detect(byte[] bytes, string extension)
    {
        var span = bytes.AsSpan();
        if (extension is ".jpg" or ".jpeg" && span.Length >= 4 && span[..3].SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }) && span[^2..].SequenceEqual(new byte[] { 0xff, 0xd9 })) return "image/jpeg";
        if (extension == ".png" && span.Length >= 33 && span[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && span.Slice(12, 4).SequenceEqual("IHDR"u8) && span.Slice(span.Length - 8, 4).SequenceEqual("IEND"u8)) return "image/png";
        if (extension == ".webp" && span.Length >= 20 && span[..4].SequenceEqual("RIFF"u8) && span.Slice(8, 4).SequenceEqual("WEBP"u8) && BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4)) == span.Length - 8 && (span.Slice(12, 4).SequenceEqual("VP8 "u8) || span.Slice(12, 4).SequenceEqual("VP8L"u8) || span.Slice(12, 4).SequenceEqual("VP8X"u8))) return "image/webp";
        if (extension == ".pdf" && span.Length >= 12 && span[..5].SequenceEqual("%PDF-"u8) && span[5] is >= (byte)'1' and <= (byte)'2' && span[6] == (byte)'.' && span[7] is >= (byte)'0' and <= (byte)'9' && span[Math.Max(0, span.Length - 1024)..].IndexOf("%%EOF"u8) >= 0) return "application/pdf";
        return null;
    }
}
