using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Utils.Codecs;

namespace PCL.Core.Test;

[TestClass]
public class AutoDetectEncodingTest
{
    private const string LogLine =
        "<log4j:Message><![CDATA[服务端启动 protocol=4 op=4 session=0]]></log4j:Message>";

    [TestMethod]
    public void TestUtf8LogDecodedCorrectly()
    {
        var utf8 = Encoding.UTF8.GetBytes(LogLine);

        // 按系统代码页（中文 Windows 为 GBK）解码即用户报告的乱码。
        var mojibake = Encodings.GB18030.GetString(utf8);
        Assert.AreNotEqual(LogLine, mojibake);
        StringAssert.Contains(mojibake, "鏈嶅姟绔");

        // 自适应编码必须还原原文。
        Assert.AreEqual(LogLine, Encodings.AutoDetect.GetString(utf8));
    }

    [TestMethod]
    public void TestGb18030LogDecodedCorrectly()
    {
        const string text = "你好世界 protocol=4 op=4";
        var gb = Encodings.GB18030.GetBytes(text);
        Assert.AreEqual(text, Encodings.AutoDetect.GetString(gb));
    }

    [TestMethod]
    public void TestChunkedDecodingMatchesWholeBuffer()
    {
        var samples = new[]
        {
            Encoding.UTF8.GetBytes(LogLine + Environment.NewLine),
            Encodings.GB18030.GetBytes("你好世界 protocol=4 op=4" + Environment.NewLine)
        };

        foreach (var sample in samples)
        {
            var expected = Encodings.AutoDetect.GetString(sample);
            for (var chunk = 1; chunk <= 7; chunk++)
                Assert.AreEqual(expected, _Decode(sample, chunk), "分块大小 " + chunk);
        }
    }

    [TestMethod]
    public void TestStreamReaderReadsLinesCorrectly()
    {
        var bytes = Encoding.UTF8.GetBytes("第一行" + Environment.NewLine + "第二行" + Environment.NewLine + "第三行");
        using var reader = new StreamReader(new MemoryStream(bytes), Encodings.AutoDetect);
        Assert.AreEqual("第一行", reader.ReadLine());
        Assert.AreEqual("第二行", reader.ReadLine());
        Assert.AreEqual("第三行", reader.ReadLine());
        Assert.IsNull(reader.ReadLine());
    }

    [TestMethod]
    public void TestLargeOutputNotTruncated()
    {
        var text = string.Concat(Enumerable.Repeat("中文日志 abcdefghij ", 4000));
        var bytes = Encoding.UTF8.GetBytes(text);
        Assert.AreEqual(text, Encodings.AutoDetect.GetString(bytes));
    }

    [TestMethod]
    public void TestInvalidByteKeepsSurroundingText()
    {
        var bytes = new List<byte>();
        bytes.AddRange(Encoding.UTF8.GetBytes("before "));
        bytes.Add(0xFF);
        bytes.AddRange(Encoding.UTF8.GetBytes(" after"));

        var text = Encodings.AutoDetect.GetString(bytes.ToArray());
        StringAssert.Contains(text, "before ");
        StringAssert.Contains(text, " after");
    }

    [TestMethod]
    public void TestProcessOutputDecodedWithAutoDetect()
    {
        var path = Path.Combine(Path.GetTempPath(), "pclce-encoding-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes(LogLine));
        try
        {
            var startInfo = new ProcessStartInfo("cmd.exe", "/c type \"" + path + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encodings.AutoDetect
            };

            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(LogLine, output.Trim());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string _Decode(byte[] data, int chunkSize)
    {
        var decoder = Encodings.AutoDetect.GetDecoder();
        var builder = new StringBuilder();
        var chars = new char[128];
        var offset = 0;
        while (offset < data.Length)
        {
            var count = Math.Min(chunkSize, data.Length - offset);
            var written = decoder.GetChars(data, offset, count, chars, 0, false);
            builder.Append(chars, 0, written);
            offset += count;
        }

        while (true)
        {
            var written = decoder.GetChars([], 0, 0, chars, 0, true);
            builder.Append(chars, 0, written);
            if (written == 0)
                break;
        }

        return builder.ToString();
    }
}
