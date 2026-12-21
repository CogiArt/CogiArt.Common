// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace CogiArt.Common.Api.Speech.Stt;

/// <summary>
/// Checks the header of the audio the web UI sends for speech input: it must be a RIFF/WAVE file whose <c>fmt </c> chunk says
/// PCM (<see cref="SpeechRules.WavFormatPcm"/>), <see cref="SpeechRules.WavChannels"/> channel and
/// <see cref="SpeechRules.WavBitsPerSample"/> bits. The chunks after the 12-byte header are walked with bounds checks (an odd chunk is
/// padded to an even size), so the <c>fmt </c> chunk may follow other chunks; the extensible format is refused. Only the header is
/// read; the samples are never looked at. <see cref="DurationSeconds"/> reads the length of the recording from the same header (the
/// size of the <c>data</c> chunk and the byte rate of the <c>fmt </c> chunk), for the duration log.
/// </summary>
public static class WavHeaderRule
{
    private const int RiffHeaderBytes = 12;
    private const int ChunkHeaderBytes = 8;
    private const int IdBytes = 4;
    private const int ChunkSizeOffset = 4;
    private const int WaveIdOffset = 8;
    private const int FmtFieldsBytes = 16;
    private const int ChannelsOffset = 2;
    private const int BitsPerSampleOffset = 14;
    private const int ByteRateOffset = 8;
    private const int PadMask = 1;
    private const string RiffId = "RIFF";
    private const string WaveId = "WAVE";
    private const string FmtId = "fmt ";
    private const string DataId = "data";

    private static readonly byte[] Riff = Encoding.ASCII.GetBytes(RiffId);
    private static readonly byte[] Wave = Encoding.ASCII.GetBytes(WaveId);
    private static readonly byte[] Fmt = Encoding.ASCII.GetBytes(FmtId);
    private static readonly byte[] Data = Encoding.ASCII.GetBytes(DataId);

    /// <param name="wav">The bytes of the body</param>
    public static bool IsPcmMono16Bit(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < RiffHeaderBytes
            || !wav[..IdBytes].SequenceEqual(Riff)
            || !wav.Slice(WaveIdOffset, IdBytes).SequenceEqual(Wave))
        {
            return false;
        }

        var offset = (long)RiffHeaderBytes;
        while (offset + ChunkHeaderBytes <= wav.Length)
        {
            var start = (int)offset;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav[(start + ChunkSizeOffset)..]);
            var body = start + ChunkHeaderBytes;
            if (wav.Slice(start, IdBytes).SequenceEqual(Fmt))
            {
                return size >= FmtFieldsBytes && body + FmtFieldsBytes <= wav.Length && FieldsSayPcmMono16Bit(wav.Slice(body, FmtFieldsBytes));
            }

            offset = body + (long)size + (size & PadMask);
        }

        return false;
    }

    /// <param name="wav">The bytes of a checked recording</param>
    /// <returns>The seconds of audio; 0 when the header names no byte rate or no data chunk</returns>
    public static double DurationSeconds(ReadOnlySpan<byte> wav)
    {
        uint byteRate = 0;
        uint dataBytes = 0;
        var offset = (long)RiffHeaderBytes;
        while (offset + ChunkHeaderBytes <= wav.Length)
        {
            var start = (int)offset;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav[(start + ChunkSizeOffset)..]);
            var body = start + ChunkHeaderBytes;
            if (wav.Slice(start, IdBytes).SequenceEqual(Fmt) && size >= FmtFieldsBytes && body + FmtFieldsBytes <= wav.Length)
            {
                byteRate = BinaryPrimitives.ReadUInt32LittleEndian(wav[(body + ByteRateOffset)..]);
            }
            else if (wav.Slice(start, IdBytes).SequenceEqual(Data))
            {
                dataBytes = size;
            }

            offset = body + (long)size + (size & PadMask);
        }

        return byteRate == 0 ? 0 : (double)dataBytes / byteRate;
    }

    private static bool FieldsSayPcmMono16Bit(ReadOnlySpan<byte> fmtFields) =>
        BinaryPrimitives.ReadUInt16LittleEndian(fmtFields) == SpeechRules.WavFormatPcm
        && BinaryPrimitives.ReadUInt16LittleEndian(fmtFields[ChannelsOffset..]) == SpeechRules.WavChannels
        && BinaryPrimitives.ReadUInt16LittleEndian(fmtFields[BitsPerSampleOffset..]) == SpeechRules.WavBitsPerSample;
}
