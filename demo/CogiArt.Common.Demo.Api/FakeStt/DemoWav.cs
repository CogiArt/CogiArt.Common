// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The sound of the demo's stand-in voice: a quiet 440 Hz sine of <see cref="DurationSeconds"/> seconds as a WAV file in the shape
/// the real voice answers (16000 Hz, mono, 16-bit PCM), long enough to press stop or start a recording while it plays. Built once.
/// </summary>
public static class DemoWav
{
    public const double DurationSeconds = 1.8;

    private const int SampleRate = 16000;
    private const short Channels = 1;
    private const short BitsPerSample = 16;
    private const short BytesPerSample = BitsPerSample / 8;
    private const short PcmFormat = 1;
    private const int HeaderBytes = 44;
    private const int FormatChunkBytes = 16;
    private const int RiffSizeOffset = 8;
    private const double ToneHz = 440;
    private const double Amplitude = 0.1;

    private static readonly byte[] Wav = Build();

    /// <summary>A copy of the demo sound.</summary>
    public static byte[] Create() => (byte[])Wav.Clone();

    private static byte[] Build()
    {
        var samples = (int)(SampleRate * DurationSeconds);
        var dataBytes = samples * BytesPerSample;
        var wav = new byte[HeaderBytes + dataBytes];
        var span = wav.AsSpan();
        var offset = 0;
        offset += Ascii(span[offset..], "RIFF");
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], HeaderBytes - RiffSizeOffset + dataBytes);
        offset += sizeof(int);
        offset += Ascii(span[offset..], "WAVE");
        offset += Ascii(span[offset..], "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], FormatChunkBytes);
        offset += sizeof(int);
        BinaryPrimitives.WriteInt16LittleEndian(span[offset..], PcmFormat);
        offset += sizeof(short);
        BinaryPrimitives.WriteInt16LittleEndian(span[offset..], Channels);
        offset += sizeof(short);
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], SampleRate);
        offset += sizeof(int);
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], SampleRate * Channels * BytesPerSample);
        offset += sizeof(int);
        BinaryPrimitives.WriteInt16LittleEndian(span[offset..], (short)(Channels * BytesPerSample));
        offset += sizeof(short);
        BinaryPrimitives.WriteInt16LittleEndian(span[offset..], BitsPerSample);
        offset += sizeof(short);
        offset += Ascii(span[offset..], "data");
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], dataBytes);
        offset += sizeof(int);
        for (var index = 0; index < samples; index++)
        {
            var value = Amplitude * short.MaxValue * Math.Sin(2 * Math.PI * ToneHz * index / SampleRate);
            BinaryPrimitives.WriteInt16LittleEndian(span[(offset + index * BytesPerSample)..], (short)Math.Round(value));
        }

        return wav;
    }

    private static int Ascii(Span<byte> target, string text) => Encoding.ASCII.GetBytes(text, target);
}
