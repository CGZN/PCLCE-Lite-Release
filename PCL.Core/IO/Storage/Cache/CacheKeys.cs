using System;
using System.Security.Cryptography;
using System.Text;

namespace PCL.Core.IO.Storage.Cache;

public class CacheKeys
{
    /// <summary>API 响应缓存键</summary>
    public static string ApiResponse(string source, string url)
        => _Build("http", source, _HashSegment(url));

    public static string ApiResponseMeta(string source, string url)
        => _Build("http", "meta", source, _HashSegment(url));

    private static string _Build(params string[] segments)
        => string.Join(':', segments);

    /// <summary>
    /// 对动态内容（路径、URL、长字符串）做 SHA256 哈希，取前 32 字符。
    /// 静态已知数据（枚举值、类型名）不哈希，保持可读性。
    /// </summary>
    private static string _HashSegment(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..32];
    }
}