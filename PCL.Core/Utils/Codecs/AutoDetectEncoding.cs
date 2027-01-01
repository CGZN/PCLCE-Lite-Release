using System;
using System.Text;

namespace PCL.Core.Utils.Codecs;

/// <summary>
/// 自适应文本编码：默认按 UTF-8 解码，遇到非法 UTF-8 字节时切换为 GB18030 并按 GB18030 继续解码。
/// 用于解码子进程的标准输出与标准错误：Java 9 及以上由启动参数强制输出 UTF-8，
/// Java 8 及以下按系统默认代码页（中文 Windows 为 GBK）输出，两者都能正确还原。
/// </summary>
public sealed class AutoDetectEncoding : Encoding
{
    /// <summary>共享实例。</summary>
    public static readonly AutoDetectEncoding Instance = new();

    private AutoDetectEncoding() { }

    public override int CodePage => Encoding.UTF8.CodePage;

    public override string EncodingName => "UTF-8 (auto fallback GB18030)";

    public override byte[] GetPreamble() => [];

    public override int GetMaxCharCount(int byteCount) => Encoding.UTF8.GetMaxCharCount(byteCount);

    public override int GetByteCount(char[] chars, int index, int count)
        => Encoding.UTF8.GetByteCount(chars, index, count);

    public override int GetMaxByteCount(int charCount)
        => Encoding.UTF8.GetMaxByteCount(charCount);

    public override int GetBytes(char[] chars, int index, int count, byte[] bytes, int byteIndex)
        => Encoding.UTF8.GetBytes(chars, index, count, bytes, byteIndex);

    public override Decoder GetDecoder() => new AutoDetectDecoder();

    public override Encoder GetEncoder() => Encoding.UTF8.GetEncoder();

    public override string GetString(byte[] bytes) => GetString(bytes, 0, bytes.Length);

    public override string GetString(byte[] bytes, int index, int count)
    {
        var decoder = GetDecoder();
        var chars = new char[Encoding.UTF8.GetMaxCharCount(count)];
        var written = decoder.GetChars(bytes, index, count, chars, 0, true);
        return new string(chars, 0, written);
    }

    public override int GetCharCount(byte[] bytes, int index, int count)
        => GetString(bytes, index, count).Length;

    public override int GetChars(byte[] bytes, int index, int count, char[] chars, int charIndex)
    {
        var text = GetString(bytes, index, count);
        var written = Math.Min(text.Length, chars.Length - charIndex);
        if (written > 0)
            text.CopyTo(0, chars, charIndex, written);
        return written;
    }

    /// <summary>
    /// 按「UTF-8 优先、非法字节回退 GB18030」解码字节流。
    /// 字节按完整字符切分后解码，跨块的多字节字符不会被截断。
    /// </summary>
    private sealed class AutoDetectDecoder : Decoder
    {
        private byte[] _buffer = new byte[4096];
        private int _start;
        private int _end;
        private bool _useGb18030;
        private bool _bomChecked;
        private string _pendingText = "";
        private int _pendingPos;

        public override void Reset()
        {
            _start = 0;
            _end = 0;
            _useGb18030 = false;
            _bomChecked = false;
            _pendingText = "";
            _pendingPos = 0;
        }

        public override int GetCharCount(byte[] bytes, int byteIndex, int byteCount, bool flush)
        {
            var buffer = new char[Encoding.UTF8.GetMaxCharCount(byteCount) + _pendingText.Length];
            return GetChars(bytes, byteIndex, byteCount, buffer, 0, flush);
        }

        public override int GetCharCount(byte[] bytes, int byteIndex, int byteCount)
            => GetCharCount(bytes, byteIndex, byteCount, false);

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
            => GetChars(bytes, byteIndex, byteCount, chars, charIndex, false);

        public override int GetChars(
            byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex, bool flush)
        {
            Append(bytes, byteIndex, byteCount);
            var written = 0;
            while (true)
            {
                written += Drain(chars, charIndex + written);
                if (HasPendingChars)
                    break;

                var text = DecodeChunk(flush, out var consumed);
                if (consumed <= 0)
                    break;

                _start += consumed;
                _pendingText = text;
                _pendingPos = 0;
                written += Drain(chars, charIndex + written);
                if (HasPendingChars)
                    break;
            }

            return written;
        }

        private bool HasPendingChars => _pendingPos < _pendingText.Length;

        private int Drain(char[] chars, int charIndex)
        {
            var available = _pendingText.Length - _pendingPos;
            if (available <= 0)
            {
                _pendingText = "";
                _pendingPos = 0;
                return 0;
            }

            var count = Math.Min(available, chars.Length - charIndex);
            if (count <= 0)
                return 0;

            _pendingText.CopyTo(_pendingPos, chars, charIndex, count);
            _pendingPos += count;
            if (_pendingPos >= _pendingText.Length)
            {
                _pendingText = "";
                _pendingPos = 0;
            }

            return count;
        }

        private string DecodeChunk(bool flush, out int consumed)
        {
            consumed = 0;
            if (_start >= _end)
                return "";

            if (!_bomChecked && _end - _start >= 3
                             && _buffer[_start] == 0xEF
                             && _buffer[_start + 1] == 0xBB
                             && _buffer[_start + 2] == 0xBF)
            {
                consumed = 3;
                _bomChecked = true;
                return "";
            }

            _bomChecked = true;

            if (_useGb18030)
                return _DecodeGb18030(flush, out consumed);

            var start = _start;
            var validEnd = ScanUtf8(start, _end, out var invalidIndex);
            if (invalidIndex >= 0)
            {
                // 出现非法 UTF-8 字节：此前的合法前缀按 UTF-8 解码，其余按 GB18030 解码。
                _useGb18030 = true;
                var prefix = validEnd > start
                    ? Encoding.UTF8.GetString(_buffer, start, validEnd - start)
                    : "";
                var gbEnd = FindGb18030Boundary(validEnd, _end, flush);
                var suffix = gbEnd > validEnd
                    ? Encodings.GB18030.GetString(_buffer, validEnd, gbEnd - validEnd)
                    : "";
                consumed = gbEnd - start;
                return prefix + suffix;
            }

            if (validEnd < _end && flush)
                validEnd = _end;
            consumed = validEnd - start;
            return consumed <= 0 ? "" : Encoding.UTF8.GetString(_buffer, start, consumed);
        }

        private string _DecodeGb18030(bool flush, out int consumed)
        {
            var end = FindGb18030Boundary(_start, _end, flush);
            consumed = end - _start;
            return consumed <= 0 ? "" : Encodings.GB18030.GetString(_buffer, _start, consumed);
        }

        private void Append(byte[] bytes, int byteIndex, int byteCount)
        {
            if (byteCount <= 0)
                return;

            EnsureCapacity(byteCount);
            Array.Copy(bytes, byteIndex, _buffer, _end, byteCount);
            _end += byteCount;
        }

        private void EnsureCapacity(int extra)
        {
            if (_end + extra <= _buffer.Length)
                return;

            var used = _end - _start;
            var size = Math.Max(_buffer.Length * 2, used + extra);
            var buffer = new byte[size];
            Array.Copy(_buffer, _start, buffer, 0, used);
            _buffer = buffer;
            _start = 0;
            _end = used;
        }

        /// <summary>
        /// 扫描 UTF-8 合法前缀，返回前缀结束位置；出现非法字节时通过 invalidIndex 报告其位置。
        /// 末尾被截断的多字节字符不视为非法，留待后续字节补齐。
        /// </summary>
        private int ScanUtf8(int start, int end, out int invalidIndex)
        {
            invalidIndex = -1;
            var index = start;
            while (index < end)
            {
                var lead = _buffer[index];
                if (lead <= 0x7F)
                {
                    index++;
                    continue;
                }

                int length;
                byte low = 0x80, high = 0xBF;
                if (lead is >= 0xC2 and <= 0xDF)
                {
                    length = 2;
                }
                else if (lead is >= 0xE0 and <= 0xEF)
                {
                    length = 3;
                    if (lead == 0xE0) low = 0xA0;
                    else if (lead == 0xED) high = 0x9F;
                }
                else if (lead is >= 0xF0 and <= 0xF4)
                {
                    length = 4;
                    if (lead == 0xF0) low = 0x90;
                    else if (lead == 0xF4) high = 0x8F;
                }
                else
                {
                    invalidIndex = index;
                    return index;
                }

                if (index + length > end)
                    return index;
                if (_buffer[index + 1] < low || _buffer[index + 1] > high)
                {
                    invalidIndex = index;
                    return index;
                }

                for (var offset = 2; offset < length; offset++)
                {
                    if (_buffer[index + offset] is < 0x80 or > 0xBF)
                    {
                        invalidIndex = index;
                        return index;
                    }
                }

                index += length;
            }

            return index;
        }

        /// <summary>
        /// 查找 GB18030 字符边界，返回可安全解码的字节结束位置。
        /// </summary>
        private int FindGb18030Boundary(int start, int end, bool flush)
        {
            var index = start;
            while (index < end)
            {
                var lead = _buffer[index];
                if (lead <= 0x7F)
                {
                    index++;
                    continue;
                }

                if (lead is < 0x81 or > 0xFE)
                {
                    index++;
                    continue;
                }

                if (index + 1 >= end)
                {
                    if (!flush)
                        return index;
                    return end;
                }

                var second = _buffer[index + 1];
                if (second is >= 0x30 and <= 0x39)
                {
                    if (index + 3 >= end)
                    {
                        if (!flush)
                            return index;
                        return end;
                    }

                    if (_buffer[index + 2] is >= 0x81 and <= 0xFE
                        && _buffer[index + 3] is >= 0x30 and <= 0x39)
                    {
                        index += 4;
                        continue;
                    }
                }

                if (second is >= 0x40 and <= 0xFE && second != 0x7F)
                {
                    index += 2;
                    continue;
                }

                index++;
            }

            return index;
        }
    }
}
