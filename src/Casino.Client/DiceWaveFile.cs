using System;
using System.IO;
using System.Text;

namespace Casino.Client;

internal sealed record DiceWaveFile(float[] Samples, int Channels, int SampleRate)
{
    internal static DiceWaveFile Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII);
        string Tag() => Encoding.ASCII.GetString(reader.ReadBytes(4));
        if (stream.Length < 12 || Tag() != "RIFF") throw new InvalidDataException("Expected a RIFF WAV recording.");
        _ = reader.ReadUInt32();
        if (Tag() != "WAVE") throw new InvalidDataException("Expected WAVE audio.");
        int channels = 0, rate = 0, block = 0;
        byte[] data = null;
        while (stream.Position + 8 <= stream.Length)
        {
            string chunk = Tag();
            uint size = reader.ReadUInt32();
            long end = stream.Position + size;
            if (end > stream.Length || size > int.MaxValue) throw new InvalidDataException("Truncated WAV chunk.");
            if (chunk == "fmt ")
            {
                if (size < 16) throw new InvalidDataException("Incomplete WAV format.");
                int encoding = reader.ReadUInt16(); channels = reader.ReadUInt16(); rate = reader.ReadInt32();
                _ = reader.ReadUInt32(); block = reader.ReadUInt16(); int bits = reader.ReadUInt16();
                if (encoding != 1 || bits != 16 || channels is < 1 or > 2 || rate is < 8000 or > 192000 || block != channels * 2)
                    throw new InvalidDataException("Use a 16-bit PCM WAV recording, mono or stereo.");
            }
            else if (chunk == "data") data = reader.ReadBytes((int)size);
            stream.Position = Math.Min(stream.Length, end + (size & 1));
        }
        if (channels == 0 || data == null || data.Length == 0 || data.Length % block != 0)
            throw new InvalidDataException("Missing or incomplete PCM samples.");
        var samples = new float[data.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)(data[i * 2] | (data[i * 2 + 1] << 8)) / 32768f;
        return new DiceWaveFile(samples, channels, rate);
    }
}
