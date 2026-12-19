// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

using MartinCostello.Website.Extensions;
using MartinCostello.Website.Options;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace MartinCostello.Website.Middleware;

/// <summary>
/// A class representing middleware for adding custom HTTP response headers. This class cannot be inherited.
/// </summary>
public sealed class CustomHttpHeadersMiddleware
{
    /// <summary>
    /// The delegate for the next part of the pipeline. This field is read-only.
    /// </summary>
    private readonly RequestDelegate _next;

    /// <summary>
    /// The current <c>Content-Security-Policy</c> HTTP response header value. This field is read-only.
    /// </summary>
    private readonly string _contentSecurityPolicy;

    /// <summary>
    /// The name of the current hosting environment. This field is read-only.
    /// </summary>
    private readonly string _environmentName;

    /// <summary>
    /// Whether the current hosting environment is production. This field is read-only.
    /// </summary>
    private readonly bool _isProduction;

    /// <summary>
    /// The cached callback used to set the response headers. This field is read-only.
    /// </summary>
    private readonly Func<object, Task> _onStarting;

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomHttpHeadersMiddleware"/> class.
    /// </summary>
    /// <param name="next">The delegate for the next part of the pipeline.</param>
    /// <param name="environment">The current hosting environment.</param>
    /// <param name="config">The current configuration.</param>
    /// <param name="options">The current site configuration options.</param>
    public CustomHttpHeadersMiddleware(
        RequestDelegate next,
        IWebHostEnvironment environment,
        IConfiguration config,
        IOptions<SiteOptions> options)
    {
        _next = next;

        _isProduction = environment.IsProduction();
        _environmentName = config.AzureEnvironment();

        _contentSecurityPolicy = BuildContentSecurityPolicy(_isProduction, options.Value);
        _onStarting = SetHeaders;
    }

    /// <summary>
    /// Invokes the middleware asynchronously.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>
    /// A <see cref="Task"/> representing the actions performed by the middleware.
    /// </returns>
    public Task Invoke(HttpContext context)
    {
        context.Response.OnStarting(_onStarting, context);
        return _next(context);
    }

    /// <summary>
    /// Builds the Content Security Policy to use for the website.
    /// </summary>
    /// <param name="isProduction">Whether the current environment is production.</param>
    /// <param name="options">The current site configuration options.</param>
    /// <returns>
    /// A <see cref="string"/> containing the Content Security Policy to use.
    /// </returns>
    private static string BuildContentSecurityPolicy(bool isProduction, SiteOptions options)
    {
        var cdn = GetCdnOriginForContentSecurityPolicy(options);

        var policies = new Dictionary<string, IList<string>>()
        {
            ["default-src"] = [Csp.Self, Csp.Data],
            ["script-src"] = [Csp.Self, Csp.Inline],
            ["style-src"] = [Csp.Self, Csp.Inline],
            ["img-src"] = [Csp.Self, Csp.Data, cdn],
            ["font-src"] = [Csp.Self],
            ["connect-src"] = [Csp.Self, GetApiOriginForContentSecurityPolicy(options)],
            ["media-src"] = [Csp.None],
            ["object-src"] = [],
            ["child-src"] = [Csp.Self],
            ["frame-ancestors"] = [Csp.None],
            ["form-action"] = [Csp.Self],
            ["block-all-mixed-content"] = [],
            ["base-uri"] = [Csp.Self],
            ["manifest-src"] = [Csp.Self],
            ["worker-src"] = [Csp.Self],
        };

        var builder = new StringBuilder();

        foreach (var pair in policies)
        {
            builder.Append(pair.Key);

            IList<string> origins = pair.Value;

            if (options.ContentSecurityPolicyOrigins != null &&
                options.ContentSecurityPolicyOrigins.TryGetValue(pair.Key, out IList<string>? configOrigins))
            {
                origins = [.. origins.Concat(configOrigins)];
            }

            origins = [.. origins.Where((p) => !string.IsNullOrWhiteSpace(p)).Distinct()];

            if (origins.Count > 0)
            {
                builder.Append(' ');
                builder.Append(string.Join(" ", origins));
            }

            builder.Append(';');
        }

        if (isProduction)
        {
            builder.Append("upgrade-insecure-requests;");
        }

        if (options.ExternalLinks?.Reports?.ContentSecurityPolicy is { } reportUri)
        {
            builder.Append(CultureInfo.InvariantCulture, $"report-uri {reportUri};");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Gets the API origin to use for the Content Security Policy.
    /// </summary>
    /// <param name="options">The current site options.</param>
    /// <returns>
    /// The origin to use for the API, if any.
    /// </returns>
    private static string GetApiOriginForContentSecurityPolicy(SiteOptions options)
    {
        return options?.ExternalLinks?.Api?.IsAbsoluteUri is true
            ? GetOriginForContentSecurityPolicy(options?.ExternalLinks?.Api)
            : string.Empty;
    }

    /// <summary>
    /// Gets the CDN origin to use for the Content Security Policy.
    /// </summary>
    /// <param name="options">The current site options.</param>
    /// <returns>
    /// The origin to use for the CDN, if any.
    /// </returns>
    private static string GetCdnOriginForContentSecurityPolicy(SiteOptions options)
    {
        return GetOriginForContentSecurityPolicy(options?.ExternalLinks?.Cdn);
    }

    /// <summary>
    /// Gets the origin to use for the Content Security Policy from the specified URI.
    /// </summary>
    /// <param name="baseUri">The base URI to get the origin for.</param>
    /// <returns>
    /// The origin to use for the URI, if any.
    /// </returns>
    private static string GetOriginForContentSecurityPolicy(Uri? baseUri)
    {
        if (baseUri == null)
        {
            return string.Empty;
        }

        return baseUri.IsDefaultPort ? baseUri.Host : $"{baseUri.Host}:{baseUri.Port}";
    }

    /// <summary>
    /// Sets the custom HTTP response headers for the specified HTTP context.
    /// </summary>
    /// <param name="state">The current <see cref="HttpContext"/>.</param>
    /// <returns>
    /// A <see cref="Task"/> representing the actions performed.
    /// </returns>
    private Task SetHeaders(object state)
    {
        var context = (HttpContext)state;

        context.Response.Headers.Remove(HeaderNames.Server);
        context.Response.Headers.Remove(HeaderNames.XPoweredBy);

        context.Response.Headers.ContentSecurityPolicy = _contentSecurityPolicy;

        context.Response.Headers["Cross-Origin-Embedder-Policy"] = "unsafe-none";
        context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
        context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";

        context.Response.Headers["Permissions-Policy"] = "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";
        context.Response.Headers["Referrer-Policy"] = "no-referrer-when-downgrade";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["X-Download-Options"] = "noopen";
        context.Response.Headers.XFrameOptions = "DENY";

#if DEBUG
        context.Response.Headers["X-Debug"] = "true";
#endif

        if (_environmentName is { Length: > 0 })
        {
            context.Response.Headers["X-Environment"] = _environmentName;
        }

        context.Response.Headers["X-Instance"] = ApplicationMetadata.MachineName;
        context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
        context.Response.Headers["X-Revision"] = GitMetadata.Commit;

        if (context.Request.Path.Equals("/") ||
            context.Request.Path.Equals("/home/about") ||
            context.Request.Path.Equals("/projects") ||
            context.Request.Path.Equals("/tools"))
        {
            context.Response.Headers.CacheControl = "public, max-age=300";
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// A class containing Content Security Policy constants.
    /// </summary>
    private static class Csp
    {
        /// <summary>
        /// The origin for a data URI.
        /// </summary>
        internal const string Data = "data:";

        /// <summary>
        /// The directive to allow inline content.
        /// </summary>
        internal const string Inline = "'unsafe-inline'";

        /// <summary>
        /// The directive to allow no origins.
        /// </summary>
        internal const string None = "'none'";

        /// <summary>
        /// The origin for the site itself.
        /// </summary>
        internal const string Self = "'self'";
    }
}
