// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace MartinCostello.Website.Integration;

/// <summary>
/// A class containing tests for loading resources in the website.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ResourceTests"/> class.
/// </remarks>
/// <param name="fixture">The fixture to use.</param>
/// <param name="outputHelper">The test output helper to use.</param>
[Collection<TestServerCollection>]
public class ResourceTests(TestServerFixture fixture, ITestOutputHelper outputHelper) : IntegrationTest(fixture, outputHelper)
{
    [Theory]
    [InlineData("/", "text/html")]
    [InlineData("/apple-app-site-association", "application/json")]
    [InlineData("/assets/css/main.css", "text/css")]
    [InlineData("/assets/css/main.css.map", "text/plain")]
    [InlineData("/assets/js/main.js", "text/javascript")]
    [InlineData("/assets/js/main.js.map", "text/plain")]
    [InlineData("/.well-known/apple-app-site-association", "application/json")]
    [InlineData("/.well-known/assetlinks.json", "application/json")]
    [InlineData("/.well-known/security.txt", "text/plain")]
    [InlineData("BingSiteAuth.xml", "text/xml")]
    [InlineData("browserconfig.xml", "text/xml")]
    [InlineData("/bad-request.html", "text/html")]
    [InlineData("/error.html", "text/html")]
    [InlineData("/favicon.ico", "image/x-icon")]
    [InlineData("/googled1107923138d0b79.html", "text/html")]
    [InlineData("/home/about", "text/html")]
    [InlineData("/home/about/", "text/html")]
    [InlineData("/HOME/ABOUT", "text/html")]
    [InlineData("/humans.txt", "text/plain")]
    [InlineData("/keybase.txt", "text/plain")]
    [InlineData("/manifest.webmanifest", "application/manifest+json")]
    [InlineData("/not-found.html", "text/html")]
    [InlineData("/projects", "text/html")]
    [InlineData("/robots.txt", "text/plain")]
    [InlineData("/robots933456.txt", "text/plain")]
    [InlineData("/service-worker.js", "text/javascript")]
    [InlineData("/sitemap.xml", "text/xml")]
    [InlineData("/tools", "text/html")]
    [InlineData("/version", "application/json")]
    public async Task Can_Load_Resource_As_Get(string requestUri, string contentType)
    {
        // Arrange
        using var client = Fixture.CreateClient();

        // Act
        using var response = await client.GetAsync(requestUri, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.ShouldNotBeNull();
        response.Content.Headers.ContentType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldBe(contentType);
    }

    [Theory]
    [InlineData("/", "text/html")]
    public async Task Can_Load_Resource_As_Head(string requestUri, string contentType)
    {
        // Arrange
        using var client = Fixture.CreateClient();
        using var message = new HttpRequestMessage(HttpMethod.Head, requestUri);

        // Act
        using var response = await client.SendAsync(message, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.ShouldNotBeNull();
        response.Content.Headers.ContentType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldNotBeNull();
        response.Content.Headers.ContentType.MediaType.ShouldBe(contentType);
    }

    [Theory]
    [InlineData("/Content/browserstack.svg", "https://cdn.martincostello.com/browserstack.svg")]
    [InlineData("/security.txt", "/.well-known/security.txt")]
    public async Task Resource_Is_Redirect(string requestUri, string location)
    {
        // Arrange
        using var client = Fixture.CreateClient();

        // Act
        using var response = await client.GetAsync(requestUri, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location.OriginalString.ShouldNotBeNull();
        response.Headers.Location.OriginalString.ShouldStartWith(location);
    }

    [Fact]
    public async Task Version_Returns_Expected_Json()
    {
        // Arrange
        using var client = Fixture.CreateClient();

        // Act
        using var document = await client.GetFromJsonAsync<JsonDocument>("/version", CancellationToken);

        // Assert
        document.ShouldNotBeNull();

        var root = document.RootElement;
        root.ValueKind.ShouldBe(JsonValueKind.Object);

        root.EnumerateObject().Select((p) => p.Name).ShouldBe(
            ["applicationVersion", "frameworkDescription", "operatingSystem", "process", "dotnetVersions"]);

        root.GetProperty("applicationVersion").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("frameworkDescription").GetString().ShouldNotBeNullOrWhiteSpace();

        var operatingSystem = root.GetProperty("operatingSystem");
        operatingSystem.EnumerateObject().Select((p) => p.Name).ShouldBe(["description", "architecture", "version", "is64Bit"]);
        operatingSystem.GetProperty("description").GetString().ShouldNotBeNullOrWhiteSpace();
        operatingSystem.GetProperty("architecture").GetString().ShouldNotBeNullOrWhiteSpace();
        operatingSystem.GetProperty("version").GetString().ShouldNotBeNullOrWhiteSpace();
        operatingSystem.GetProperty("is64Bit").ValueKind.ShouldBeOneOf(JsonValueKind.True, JsonValueKind.False);

        var process = root.GetProperty("process");
        process.EnumerateObject().Select((p) => p.Name).ShouldBe(["architecture", "is64BitProcess", "isNativeAoT", "isPrivilegedProcess", "uptime"]);
        process.GetProperty("architecture").GetString().ShouldNotBeNullOrWhiteSpace();
        process.GetProperty("is64BitProcess").ValueKind.ShouldBeOneOf(JsonValueKind.True, JsonValueKind.False);
        process.GetProperty("isNativeAoT").ValueKind.ShouldBeOneOf(JsonValueKind.True, JsonValueKind.False);
        process.GetProperty("isPrivilegedProcess").ValueKind.ShouldBeOneOf(JsonValueKind.True, JsonValueKind.False);
        process.GetProperty("uptime").GetString().ShouldNotBeNull().ShouldMatch(@"^\d+\.\d{2}:\d{2}:\d{2}$");

        var dotnetVersions = root.GetProperty("dotnetVersions");
        dotnetVersions.EnumerateObject().Select((p) => p.Name).ShouldBe(["runtime", "aspNetCore"]);
        dotnetVersions.GetProperty("runtime").GetString().ShouldNotBeNullOrWhiteSpace();
        dotnetVersions.GetProperty("aspNetCore").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Response_Headers_Contains_Expected_Headers()
    {
        // Arrange
        string[] expectedHeaders =
        [
            "content-security-policy",
            "Cross-Origin-Embedder-Policy",
            "Cross-Origin-Opener-Policy",
            "Cross-Origin-Resource-Policy",
            "Permissions-Policy",
            "Referrer-Policy",
            "X-Content-Type-Options",
            "X-Download-Options",
            "X-Frame-Options",
            "X-Instance",
            "X-Request-Id",
            "X-Revision",
        ];

        using var client = Fixture.CreateClient();

        // Act
        using var response = await client.GetAsync("/", CancellationToken);

        // Assert
        foreach (string expected in expectedHeaders)
        {
            response.Headers.Contains(expected).ShouldBeTrue($"The '{expected}' response header was not found.");
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/home/about")]
    [InlineData("/projects")]
    [InlineData("/tools")]
    [InlineData("/home/about/")]
    [InlineData("/projects/")]
    [InlineData("/tools/")]
    [InlineData("/HOME/ABOUT")]
    public async Task Page_Has_Cache_Control_Header(string requestUri)
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync(requestUri, CancellationToken);

        response.Headers.CacheControl.ShouldNotBeNull();
        response.Headers.CacheControl.ToString().ShouldContain("public");
        response.Headers.CacheControl.ToString().ShouldContain("max-age=300");
    }

    [Theory]
    [InlineData("/error")]
    [InlineData("/not-found")]
    [InlineData("/version")]
    [InlineData("/gh")]
    public async Task Other_Resources_Do_Not_Have_Page_Cache_Control_Header(string requestUri)
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync(requestUri, CancellationToken);

        response.Headers.CacheControl?.ToString().ShouldNotContain("max-age=300");
    }

    [Theory]
    [InlineData("/assets/css/main.css")]
    [InlineData("/assets/js/main.js")]
    public async Task Versioned_Asset_Is_Immutable(string path)
    {
        // Arrange
        using var factory = Fixture.WithWebHostBuilder((builder) => builder.UseEnvironment(Environments.Production));
        using var client = factory.CreateClient(Fixture.ClientOptions);

        string html = await client.GetStringAsync("/", CancellationToken);

        int index = html.IndexOf(path + "?v=", StringComparison.Ordinal);
        index.ShouldBeGreaterThan(-1, $"The page does not reference {path}.");

        string requestUri = html[index..html.IndexOf('"', index, StringComparison.Ordinal)];

        // Act
        using var versioned = await client.GetAsync(requestUri, CancellationToken);
        using var unversioned = await client.GetAsync(path, CancellationToken);
        using var mismatched = await client.GetAsync(path + "?v=not-the-commit", CancellationToken);

        // Assert
        versioned.StatusCode.ShouldBe(HttpStatusCode.OK);
        versioned.Headers.CacheControl.ShouldNotBeNull();
        versioned.Headers.CacheControl.ToString().ShouldBe("public, max-age=31536000, immutable");

        unversioned.StatusCode.ShouldBe(HttpStatusCode.OK);
        unversioned.Headers.CacheControl?.ToString().ShouldNotContain("immutable");

        mismatched.StatusCode.ShouldBe(HttpStatusCode.OK);
        mismatched.Headers.CacheControl?.ToString().ShouldNotContain("immutable");
    }

    [Fact]
    public async Task Versioned_Asset_Is_Not_Immutable_In_Development()
    {
        // Arrange
        using var client = Fixture.CreateClient();

        string html = await client.GetStringAsync("/", CancellationToken);

        int index = html.IndexOf("/assets/js/main.js?v=", StringComparison.Ordinal);
        index.ShouldBeGreaterThan(-1);

        // Act
        using var response = await client.GetAsync(html[index..html.IndexOf('"', index, StringComparison.Ordinal)], CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().ShouldNotContain("immutable");
    }

    [Fact]
    public async Task Www_Host_Is_Permanently_Redirected()
    {
        // Arrange
        using var client = Fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.martincostello.com/projects");

        // Act
        using var response = await client.SendAsync(request, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location.Host.ShouldBe("martincostello.com");
    }

    [Fact]
    public async Task Response_Headers_Do_Not_Contain_Obsolete_Headers()
    {
        // Arrange
        string[] obsoleteHeaders =
        [
            "content-security-policy-report-only",
            "Expect-CT",
            "X-XSS-Protection",
        ];

        using var client = Fixture.CreateClient();

        // Act
        using var response = await client.GetAsync("/", CancellationToken);

        // Assert
        foreach (string obsolete in obsoleteHeaders)
        {
            response.Headers.Contains(obsolete).ShouldBeFalse($"The '{obsolete}' response header was found.");
        }
    }

    [Fact]
    public async Task Disallowed_Host_Is_Rejected()
    {
        // Arrange
        using var client = Fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");

        request.Headers.Host = "disallowed-host.martinc0stello.com";

        // Act
        using var response = await client.SendAsync(request, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/foo", HttpStatusCode.NotFound)]
    [InlineData("/error", HttpStatusCode.InternalServerError)]
    [InlineData("/error?id=399", HttpStatusCode.InternalServerError)]
    [InlineData("/error?id=400", HttpStatusCode.BadRequest)]
    [InlineData("/error?id=600", HttpStatusCode.InternalServerError)]
    public async Task Can_Load_Resource(string requestUri, HttpStatusCode expected)
    {
        // Arrange
        using var client = Fixture.CreateClient(new WebApplicationFactoryClientOptions() { AllowAutoRedirect = false });

        // Act
        using var response = await client.GetAsync(requestUri, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected, $"Incorrect status code for {requestUri}");
    }

    [Theory]
    [InlineData("/blog", "blog.martincostello.com")]
    [InlineData("/blog/foo", "blog.martincostello.com")]
    [InlineData("/bsky", "bsky.app")]
    [InlineData("/bluesky", "bsky.app")]
    [InlineData("/cv", "www.linkedin.com")]
    [InlineData("/gh", "github.com")]
    [InlineData("/github", "github.com")]
    [InlineData("/home/blog", "blog.martincostello.com")]
    [InlineData("/in", "www.linkedin.com")]
    [InlineData("/linkedin", "www.linkedin.com")]
    [InlineData("/linked-in", "www.linkedin.com")]
    [InlineData("/mvp", "mvp.microsoft.com")]
    [InlineData("/presentations", "github.com")]
    [InlineData("/sponsor", "github.com")]
    [InlineData("/talks", "github.com")]
    [InlineData("/tweet", "twitter.com")]
    [InlineData("/tweets", "twitter.com")]
    [InlineData("/twitter", "twitter.com")]
    [InlineData("/sessionize", "sessionize.com")]
    [InlineData("/skeet", "bsky.app")]
    [InlineData("/slides", "github.com")]
    [InlineData("/so", "stackoverflow.com")]
    [InlineData("/stack", "stackoverflow.com")]
    [InlineData("/stackoverflow", "stackoverflow.com")]
    [InlineData("/stack-overflow", "stackoverflow.com")]
    [InlineData("/x", "twitter.com")]
    [InlineData("/youtube", "www.youtube.com")]
    public async Task Short_Link_Is_Redirected(string requestUri, string expectedHost)
    {
        // Arrange
        using var client = Fixture.CreateClient();

        // Act
        using var response = await client.GetAsync(requestUri, CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location.Host.ShouldBe(expectedHost);
    }

    [Theory]
    [InlineData("/.env")]
    [InlineData("/.git")]
    [InlineData("/.git/head")]
    [InlineData("/admin.php")]
    [InlineData("/admin")]
    [InlineData("/admin/")]
    [InlineData("/admin/index.php")]
    [InlineData("/administration")]
    [InlineData("/administration/")]
    [InlineData("/administration/index.php")]
    [InlineData("/administrator")]
    [InlineData("/administrator/")]
    [InlineData("/administrator/index.php")]
    [InlineData("/appsettings.json")]
    [InlineData("/bin/site.dll")]
    [InlineData("/foo.asp")]
    [InlineData("/foo.ASP")]
    [InlineData("/foo.aspx")]
    [InlineData("/foo.ASPX")]
    [InlineData("/foo.jsp")]
    [InlineData("/foo.JSP")]
    [InlineData("/foo.php")]
    [InlineData("/foo.PHP")]
    [InlineData("/obj/site.dll")]
    [InlineData("/package.json")]
    [InlineData("/package-lock.json")]
    [InlineData("/parameters.xml")]
    [InlineData("/perl.alfa")]
    [InlineData("/web.config")]
    [InlineData("/wp-admin/blah")]
    [InlineData("/xmlrpc.php")]
    public async Task Crawler_Spam_Is_Redirected_To_YouTube(string requestUri)
    {
        // Arrange
        var methods = new[] { HttpMethod.Get, HttpMethod.Head, HttpMethod.Post };

        using var client = Fixture.CreateClient();

        foreach (var method in methods)
        {
            // Arrange
            using var message = new HttpRequestMessage(method, requestUri);

            if (method.Equals(HttpMethod.Post))
            {
                message.Content = new StringContent(string.Empty);
            }

            // Act
            using var response = await client.SendAsync(message, CancellationToken);

            // Assert
            response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
            response.Headers.Location.ShouldNotBeNull();
            response.Headers.Location.Host.ShouldBe("www.youtube.com");
        }
    }
}
