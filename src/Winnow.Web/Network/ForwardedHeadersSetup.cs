using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Winnow.Web.Network;

/// <summary>Settings from <c>Network:*</c> (FR-035).</summary>
public sealed class NetworkOptions
{
    public const string SectionName = "Network";

    public string[] TrustedProxies { get; set; } = [];

    public string[] TrustedNetworks { get; set; } = [];

    public bool HasTrust => TrustedProxies.Length > 0 || TrustedNetworks.Length > 0;

    /// <summary>Messages naming the bad key, for startup validation.</summary>
    public IReadOnlyList<string> Validate()
    {
        List<string> errors = [];
        errors.AddRange(TrustedProxies.Where(p => !IPAddress.TryParse(p, out _)).Select(p => $"Network:TrustedProxies contains '{p}', which is not an IP address."));
        errors.AddRange(TrustedNetworks.Where(n => !System.Net.IPNetwork.TryParse(n, out _)).Select(n => $"Network:TrustedNetworks contains '{n}', which is not a CIDR range."));
        return errors;
    }
}

public static class ForwardedHeadersSetup
{
    /// <summary>
    /// Honours <c>X-Forwarded-*</c> only from the configured proxies and networks. With neither set the headers are ignored,
    /// so a client cannot pretend to be HTTPS or another host.
    /// </summary>
    public static IApplicationBuilder UseWinnowForwardedHeaders(this IApplicationBuilder app, NetworkOptions network)
    {
        if (!network.HasTrust)
        {
            return app;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
            ForwardLimit = null,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var proxy in network.TrustedProxies)
        {
            options.KnownProxies.Add(IPAddress.Parse(proxy));
        }

        foreach (var cidr in network.TrustedNetworks)
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
        }

        return app.UseForwardedHeaders(options);
    }
}
