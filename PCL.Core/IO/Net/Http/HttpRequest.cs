using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace PCL.Core.IO.Net.Http;

public static class HttpRequest
{
    public static HttpRequestMessage Create(string url)
    {
        return new HttpRequestMessage(HttpMethod.Get, new Uri(url));
    }
    public static HttpRequestMessage CreateHead(string url)
    {
        return new HttpRequestMessage(HttpMethod.Head, new Uri(url));
    }
    public static HttpRequestMessage CreatePost(string url)
    {
        return new HttpRequestMessage(HttpMethod.Post, new Uri(url));
    }
    public static HttpRequestMessage CreatePut(string url)
    {
        return new HttpRequestMessage(HttpMethod.Put, new Uri(url));
    }
    public static HttpRequestMessage CreateDelete(string url)
    {
        return new HttpRequestMessage(HttpMethod.Delete, new Uri(url));
    }
}
