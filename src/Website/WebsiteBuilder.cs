// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MartinCostello.Website.Middleware;
using MartinCostello.Website.Models;
using MartinCostello.Website.Options;
using MartinCostello.Website.Slices;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Rewrite;

namespace MartinCostello.Website;

/// <summary>
/// Extension methods for configuring the website application.
/// </summary>
public static class WebsiteBuilder
{
    private static readonly string AspNetCoreVersion =
        typeof(HttpContext).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    private static readonly string RuntimeVersion =
        typeof(object).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    private static readonly long StartedAt = Stopwatch.GetTimestamp();

    private static readonly OperatingSystemModel OperatingSystemInfo = new(
        RuntimeInformation.OSDescription,
        RuntimeInformation.OSArchitecture.ToString(),
        Environment.OSVersion.VersionString,
        Environment.Is64BitOperatingSystem);

    private static readonly DotnetVersionsModel DotnetVersions = new(RuntimeVersion, AspNetCoreVersion);

    private static readonly string ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString();

    private static readonly bool IsPrivilegedProcess = Environment.IsPrivilegedProcess;

    private static readonly string VersionedAssetQuery = $"?v={GitMetadata.Commit}";

    private static readonly Func<object, Task> CacheVersionedAsset = static (state) =>
    {
        var response = ((HttpContext)state).Response;

        if (response.StatusCode is StatusCodes.Status200OK or StatusCodes.Status304NotModified)
        {
            response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }

        return Task.CompletedTask;
    };

    /// <summary>
    /// Adds website services to the specified <see cref="WebApplicationBuilder"/>.
    /// </summary>
    /// <param name="builder">The <see cref="WebApplicationBuilder"/> to configure.</param>
    /// <returns>
    /// The value passed by <paramref name="builder"/> for chaining.
    /// </returns>
    public static WebApplicationBuilder AddWebsite(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions();

        builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection("Site"));
        builder.Services.ConfigureHttpJsonOptions((options) =>
        {
            options.SerializerOptions.PropertyNameCaseInsensitive = false;
            options.SerializerOptions.WriteIndented = true;
            options.SerializerOptions.TypeInfoResolverChain.Add(ApplicationJsonSerializerContext.Default);
        });

        builder.Services.AddAntiforgery((options) =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.Name = "_anti-forgery";
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.FormFieldName = "_anti-forgery";
            options.HeaderName = "x-anti-forgery";
        });

        builder.Services.AddRouting((options) =>
        {
            options.AppendTrailingSlash = true;
            options.LowercaseUrls = true;
        });

        if (!builder.Environment.IsDevelopment())
        {
            builder.Services.AddHsts((options) =>
            {
                options.MaxAge = TimeSpan.FromDays(365);
                options.IncludeSubDomains = false;
                options.Preload = false;
            });
        }

        // Workaround for https://github.com/dotnet/extensions/issues/5962
        if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows())
        {
            builder.Services.AddResourceMonitoring();
        }

        builder.AddTelemetry();

        builder.Services.Configure<GzipCompressionProviderOptions>((p) => p.Level = CompressionLevel.Fastest);
        builder.Services.Configure<BrotliCompressionProviderOptions>((p) => p.Level = CompressionLevel.Fastest);
        builder.Services.Configure<ZstandardCompressionProviderOptions>((p) =>
        {
            p.CompressionOptions.Quality = 1;
            p.CompressionOptions.WindowLog2 = 16;
        });

        builder.Services.AddOutputCache((options) =>
        {
            options.AddPolicy("WebsitePages", (policy) =>
            {
                policy.Expire(TimeSpan.FromMinutes(5));
                policy.SetVaryByHeader("Host");
            });
        });

        builder.Services.AddResponseCompression((options) =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<ZstandardCompressionProvider>();
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });

        builder.WebHost.CaptureStartupErrors(true);
        builder.WebHost.ConfigureKestrel((p) => p.AddServerHeader = false);

        if (builder.Configuration["Sentry:Dsn"] is { Length: > 0 } dsn)
        {
            builder.WebHost.UseSentry((options) =>
            {
                options.DisableSentryHttpMessageHandler = true;
                options.Dsn = dsn;
            });
        }

        return builder;
    }

    /// <summary>
    /// Configures the specified <see cref="WebApplication"/> to use the website.
    /// </summary>
    /// <param name="app">The <see cref="WebApplication"/> to configure.</param>
    /// <returns>
    /// The value passed by <paramref name="app"/> for chaining.
    /// </returns>
    public static WebApplication UseWebsite(this WebApplication app)
    {
        app.UseMiddleware<CustomHttpHeadersMiddleware>();

        bool isDevelopment = app.Environment.IsDevelopment();

        if (!isDevelopment)
        {
            app.UseExceptionHandler("/error");
        }

        app.UseStatusCodePagesWithReExecute("/error", "?id={0}");

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();

            if (!string.Equals(app.Configuration["ForwardedHeaders_Enabled"], bool.TrueString, StringComparison.OrdinalIgnoreCase))
            {
                app.UseHttpsRedirection();
            }
        }

        app.UseResponseCompression();
        app.UseOutputCache();

        app.UseRewriter(new RewriteOptions().AddRedirectToNonWwwPermanent());

        var staticAssets = app.MapStaticAssets("Website.staticwebassets.endpoints.json");

        if (!isDevelopment)
        {
            staticAssets.Add(static (builder) =>
            {
                if (builder.RequestDelegate is { } next)
                {
                    builder.RequestDelegate = (context) =>
                    {
                        if (string.Equals(context.Request.QueryString.Value, VersionedAssetQuery, StringComparison.Ordinal))
                        {
                            context.Response.OnStarting(CacheVersionedAsset, context);
                        }

                        return next(context);
                    };
                }
            });
        }

        staticAssets.ShortCircuit();

        string[] appSiteAssociationPaths = ["/.well-known/apple-app-site-association", "apple-app-site-association"];

        foreach (string path in appSiteAssociationPaths)
        {
            app.MapGet(path, static (IWebHostEnvironment environment) =>
            {
                var file = environment.WebRootFileProvider.GetFileInfo("apple-app-site-association.json");

                if (!file.Exists)
                {
                    return Results.NotFound();
                }

                return Results.File(file.CreateReadStream(), contentType: "application/json");
            });
        }

        app.MapRedirects();

        app.MapGet("/version", static () =>
        {
            var process = new ProcessModel(
                ProcessArchitecture,
                Environment.Is64BitProcess,
                !RuntimeFeature.IsDynamicCodeSupported,
                IsPrivilegedProcess,
                Stopwatch.GetElapsedTime(StartedAt).ToString(@"%d\.hh\:mm\:ss", CultureInfo.InvariantCulture));

            return new VersionModel(
                GitMetadata.Version,
                RuntimeInformation.FrameworkDescription,
                OperatingSystemInfo,
                process,
                DotnetVersions);
        });

        app.UseCookiePolicy(new()
        {
            HttpOnly = HttpOnlyPolicy.Always,
            Secure = app.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always,
        });

        string[] methods = [HttpMethod.Get.Method, HttpMethod.Head.Method];

        app.MapMethods("/", methods, () => Results.RazorSlice<Home>())
           .CacheOutput("WebsitePages");
        app.MapMethods("/home/about", methods, () => Results.RazorSlice<About>())
           .CacheOutput("WebsitePages");
        app.MapMethods("/projects", methods, () => Results.RazorSlice<Projects>())
           .CacheOutput("WebsitePages");
        app.MapMethods("/tools", methods, () => Results.RazorSlice<Tools>())
           .CacheOutput("WebsitePages");

        app.MapMethods("/error", methods, (int? id) =>
        {
            int statusCode = StatusCodes.Status500InternalServerError;

            if (id is { } status &&
                status >= 400 && status < 599)
            {
                statusCode = status;
            }

            return Results.RazorSlice<Error>(statusCode);
        });

        return app;
    }
}
