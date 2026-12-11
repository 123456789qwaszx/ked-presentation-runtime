using System;

/// <summary>
/// WAV 파일의 바이트를 소리의 표본으로 푼다 — 프로젝트의 소리(ProjectSounds)를 기다리지 않고 바로 읽으려고(docs/PLAN_player.md §7.7 · P5).
/// 유니티는 디스크의 ogg · mp3를 실행 중에 바로 읽는 길이 없다(기다리는 읽기뿐) — WAV는 여기서 풀어 AudioClip을 바로 짓는다.
///
///   받는 것   RIFF/WAVE · PCM 8 · 16 · 24 · 32비트 · 부동소수 32비트(WAVE_FORMAT_EXTENSIBLE도 그 안의 형식으로) · 채널 1 이상.
///   내는 것   표본(채널이 번갈아 드는 float, -1 ~ 1) · 채널 수 · 표본 빠르기.
///   못 읽는 것은 까닭을 돌려준다 — 던지지 않는다.
/// 유니티를 모른다 — 시험이 바이트만으로 본다.
/// </summary>
public static class WavReader
{
    /// <summary>푼 소리 — 표본은 채널이 번갈아 든다(왼 · 오 · 왼 · 오 …).</summary>
    public sealed class Wav
    {
        public int Channels;
        public int SampleRate;
        public float[] Samples;

        /// <summary>채널마다의 표본 수(= 길이 × 표본 빠르기).</summary>
        public int Frames => Channels > 0 ? Samples.Length / Channels : 0;
    }

    private const ushort FormatPcm = 1;
    private const ushort FormatFloat = 3;
    private const ushort FormatExtensible = 0xFFFE;

    /// <summary>바이트를 푼다. 못 풀면 false와 까닭.</summary>
    public static bool TryRead(byte[] bytes, out Wav wav, out string problem)
    {
        wav = null;
        problem = null;

        if (bytes == null || bytes.Length < 12 || !Is(bytes, 0, "RIFF") || !Is(bytes, 8, "WAVE"))
        {
            problem = "WAV(RIFF/WAVE)가 아니다";
            return false;
        }

        bool haveFormat = false;
        ushort format = 0, channels = 0, blockAlign = 0, bits = 0;
        int sampleRate = 0;
        int dataStart = -1, dataLength = 0;

        // 덩어리(chunk)들 — 이름 4바이트 · 길이 4바이트 · 내용(길이가 홀수면 한 바이트를 채운다).
        int at = 12;

        while (at + 8 <= bytes.Length)
        {
            uint size = BitConverter.ToUInt32(bytes, at + 4);
            int body = at + 8;
            long available = bytes.Length - body;

            if (Is(bytes, at, "fmt "))
            {
                if (size < 16 || available < 16)
                {
                    problem = "형식 덩어리(fmt)가 짧다";
                    return false;
                }

                format = BitConverter.ToUInt16(bytes, body);
                channels = BitConverter.ToUInt16(bytes, body + 2);
                sampleRate = BitConverter.ToInt32(bytes, body + 4);
                blockAlign = BitConverter.ToUInt16(bytes, body + 12);
                bits = BitConverter.ToUInt16(bytes, body + 14);

                // 넓힌 형식 — 진짜 형식은 하위 형식(GUID)의 앞 두 바이트다.
                if (format == FormatExtensible)
                {
                    if (size < 40 || available < 40)
                    {
                        problem = "넓힌 형식(WAVE_FORMAT_EXTENSIBLE)의 덩어리가 짧다";
                        return false;
                    }

                    format = BitConverter.ToUInt16(bytes, body + 24);
                }

                haveFormat = true;
            }
            else if (Is(bytes, at, "data"))
            {
                dataStart = body;

                // 길이를 적지 않고 쓰는 도구가 있다(0xFFFFFFFF) — 파일 끝까지로 본다.
                dataLength = (int)Math.Min(size, available);
                break;
            }

            long next = (long)body + size + (size & 1);

            if (next > bytes.Length)
                break;

            at = (int)next;
        }

        if (!haveFormat)
        {
            problem = "형식 덩어리(fmt)가 없다";
            return false;
        }

        if (dataStart < 0)
        {
            problem = "소리 덩어리(data)가 없다";
            return false;
        }

        if (channels == 0 || sampleRate <= 0)
        {
            problem = $"채널 {channels} · 표본 빠르기 {sampleRate} — 읽을 수 없다";
            return false;
        }

        int bytesPerSample = bits / 8;

        bool supported = format == FormatPcm && (bits == 8 || bits == 16 || bits == 24 || bits == 32)
            || format == FormatFloat && bits == 32;

        if (!supported || bits % 8 != 0)
        {
            problem = $"받지 않는 형식이다(형식 {format} · {bits}비트) — PCM 8 · 16 · 24 · 32비트나 부동소수 32비트만 읽는다";
            return false;
        }

        // 한 표본 묶음(모든 채널)의 크기 — 적힌 값이 맞지 않으면 비트에서 센다.
        int frameBytes = blockAlign >= bytesPerSample * channels ? blockAlign : bytesPerSample * channels;
        int frames = dataLength / frameBytes;

        if (frames <= 0)
        {
            problem = "소리가 비었다(표본이 없다)";
            return false;
        }

        float[] samples = new float[frames * channels];
        int s = 0;

        for (int f = 0; f < frames; f++)
        {
            int frame = dataStart + f * frameBytes;

            for (int c = 0; c < channels; c++)
                samples[s++] = ReadSample(bytes, frame + c * bytesPerSample, format, bits);
        }

        wav = new Wav { Channels = channels, SampleRate = sampleRate, Samples = samples };
        return true;
    }

    private static float ReadSample(byte[] bytes, int at, ushort format, ushort bits)
    {
        if (format == FormatFloat)
            return BitConverter.ToSingle(bytes, at);

        switch (bits)
        {
            case 8:
                return (bytes[at] - 128) / 128f;   // 8비트는 부호 없이 128이 가운데다

            case 16:
                return BitConverter.ToInt16(bytes, at) / 32768f;

            case 24:
                int value = bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16);

                if ((value & 0x800000) != 0)
                    value |= unchecked((int)0xFF000000);   // 부호를 넓힌다

                return value / 8388608f;

            default:
                return BitConverter.ToInt32(bytes, at) / 2147483648f;
        }
    }

    private static bool Is(byte[] bytes, int at, string id)
        => at + 4 <= bytes.Length
           && bytes[at] == id[0] && bytes[at + 1] == id[1] && bytes[at + 2] == id[2] && bytes[at + 3] == id[3];
}
