using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Logging;
using PCL.Core.Platform;
using PCL.Core.Utils.Exts;

namespace PCL.Core.IO.Net.Http;

public class HttpProxyManager : IWebProxy, IDisposable
{
    public enum ProxyMode
    {
        NoProxy,
        SystemProxy,
        CustomProxy
    }

    public static readonly HttpProxyManager Instance = new();

    private readonly WebProxy _customWebProxy = new()
    {
        BypassProxyOnLocal = true
    };

    private readonly Lock _lock = new();

    private readonly WebProxy _systemWebProxy = new()
    {
        BypassProxyOnLocal = true
    };

    private ProxyMode _mode = ProxyMode.SystemProxy;

    private ISystemProxyProvider? _subscribedProxyProvider;

    private HttpProxyManager()
    {
        _EnsurePlatformProxySubscription();
        _ = Task.Run(RefreshSystemProxy);
    }

    public void Dispose()
    {
        if (_subscribedProxyProvider is not null)
            _subscribedProxyProvider.Changed -= _OnSystemProxyChanged;
        _subscribedProxyProvider = null;
        GC.SuppressFinalize(this);
    }

    public Uri? GetProxy(Uri destination)
    {
        lock (_lock)
        {
            return _mode switch
            {
                ProxyMode.NoProxy => null, // 返回 null 表明没有代理
                ProxyMode.SystemProxy => _systemWebProxy.GetProxy(destination),
                ProxyMode.CustomProxy => _customWebProxy.GetProxy(destination),
                _ => null
            };
        }
    }

    public bool IsBypassed(Uri host)
    {
        lock (_lock)
        {
            return _mode switch
            {
                ProxyMode.NoProxy => true,
                ProxyMode.SystemProxy => _systemWebProxy.IsBypassed(host),
                ProxyMode.CustomProxy => _customWebProxy.IsBypassed(host),
                _ => true
            };
        }
    }

    public ICredentials? Credentials
    {
        get
        {
            lock (_lock)
            {
                // 仅 CustomProxy 模式返回凭据
                return _mode == ProxyMode.CustomProxy
                    ? _customWebProxy.Credentials
                    : null;
            }
        }
        set
        {
            lock (_lock)
            {
                _customWebProxy.Credentials = value;
            }
        }
    }

    private void _EnsurePlatformProxySubscription()
    {
        var provider = ApplicationRuntime.GetService<ISystemProxyProvider>();
        if (ReferenceEquals(_subscribedProxyProvider, provider)) return;

        if (_subscribedProxyProvider is not null)
            _subscribedProxyProvider.Changed -= _OnSystemProxyChanged;

        _subscribedProxyProvider = provider;
        if (provider is not null)
            provider.Changed += _OnSystemProxyChanged;
    }

    private void _OnSystemProxyChanged(object? sender, EventArgs e)
    {
        _ = Task.Run(RefreshSystemProxy);
    }

    /// <summary>解析单个代理地址：支持带 scheme 的地址（如 http://127.0.0.1:10808）与纯 host:port 地址（如 127.0.0.1:1145）</summary>
    private static ProxyItem? _ParseAddress(string address, ProxyProtocol? protocol = null)
    {
        if (address.IsNullOrWhiteSpace()) return null;

        // 能解析出主机名的地址，规范化为 host:port
        if (Uri.TryCreate(address, new UriCreationOptions(), out var uri)
            && !uri.Host.IsNullOrEmpty())
        {
            var hostPort = uri.Port > 0 ? $"{uri.Host}:{uri.Port}" : uri.Host;
            return new ProxyItem(protocol ?? _ParseProtocol(uri.Scheme), hostPort);
        }

        // 纯 host:port 地址（无法作为 URI 解析），按指定协议（默认 Http）原样使用
        return new ProxyItem(protocol ?? ProxyProtocol.Http, address);
    }

    private static ProxyProtocol _ParseProtocol(string scheme)
    {
        return scheme.ToLowerInvariant() switch
        {
            "socks" or "socks4" or "socks5" => ProxyProtocol.Socks,
            _ => ProxyProtocol.Http
        };
    }

    /// <summary>刷新系统代理设置</summary>
    public void RefreshSystemProxy()
    {
        _EnsurePlatformProxySubscription();
        lock (_lock)
        {
            try
            {
                var platformProxies = ApplicationRuntime
                        .GetService<ISystemProxyProvider>()
                        ?.GetSystemProxies()
                    ?? [];
                ProxyItem? platformProxy = null;
                foreach (var entry in platformProxies)
                {
                    var parsed = _ParseAddress(entry.Address, _ParseProtocol(entry.Protocol));
                    if (parsed is not { Protocol: ProxyProtocol.Http }) continue;
                    platformProxy = parsed;
                    break;
                }

                _systemWebProxy.Address = platformProxy is null
                    || platformProxy.Address.IsNullOrEmpty()
                        ? null
                        : new Uri($"http://{platformProxy.Address}");
                LogWrapper.Info(
                    "Proxy",
                    $"已从操作系统更新代理设置，系统代理来源：{string.Join(";", platformProxies.Select(static x => $"{x.Protocol}={x.Address}"))}");
            }
            catch (Exception ex)
            {
                LogWrapper.Error(ex, "Proxy", "获取系统代理时出现异常");
            }
        }
    }

    private enum ProxyProtocol
    {
        Http,
        Socks
    }

    private sealed record ProxyItem(ProxyProtocol Protocol, string Address);
}