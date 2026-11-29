using System;
using System.Buffers.Binary;
using System.IO;
using ReLogic.Content.Sources;

namespace helluvia01.Content.Particles;

// tML 1.4.4 packages PNG as straight RGBA in rawimg v1. Its RawImgReader
// uploads these bytes verbatim; the ordinary Terraria sprite batch uses One/InverseSourceAlpha.
internal sealed class PremultipliedContentSource : ContentSource
{
    private readonly IContentSource source;

    internal PremultipliedContentSource(IContentSource source)
    {
        this.source = source;
        SetAssetNames(source.EnumerateAssets());
        ContentValidator = source.ContentValidator;
    }

    public override Stream OpenStream(string path)
    {
        if (!path.EndsWith(".rawimg", StringComparison.OrdinalIgnoreCase))
            return source.OpenStream(path);

        using var input = source.OpenStream(path);
        var result = input.CanSeek ? new MemoryStream(checked((int)input.Length)) : new MemoryStream();
        input.CopyTo(result);
        result.Position = 0;
        Span<byte> bytes = result.GetBuffer().AsSpan(0, (int)result.Length);
        if (bytes.Length < 12 || BinaryPrimitives.ReadInt32LittleEndian(bytes) != 1)
            return result; // Let the loader handle unknown headers.

        for (int i = 12; i + 3 < bytes.Length; i += 4)
        {
            int alpha = bytes[i + 3];
            if (alpha == 255) continue;
            for (int channel = i; channel < i + 3; channel++)
                bytes[channel] = (byte)((bytes[channel] * alpha + 127) / 255);
        }
        return result;
    }
}
