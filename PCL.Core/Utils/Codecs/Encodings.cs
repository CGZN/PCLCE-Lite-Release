using System.Text;

namespace PCL.Core.Utils.Codecs;

public static class Encodings {
    public static readonly Encoding GB18030 = Encoding.GetEncoding("GB18030");

    /// <summary>自适应编码：UTF-8 优先，遇到非法字节回退 GB18030。</summary>
    public static readonly Encoding AutoDetect = AutoDetectEncoding.Instance;
}
