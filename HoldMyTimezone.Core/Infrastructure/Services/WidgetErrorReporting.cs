// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Tools.Widgets;

internal sealed class WidgetErrorReporting : IDisposable
{
    private static readonly Regex DsnPattern = new(
        @"\Ahttps://(?<key>[a-f0-9]{32})@(?<host>o[0-9]+\.ingest(?:\.[a-z]+)?\.sentry\.io)/(?<project>[0-9]+)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(3)
    };
    private readonly object gate = new();
    private readonly HashSet<string> reported = new(StringComparer.Ordinal);
    private readonly List<Task> pending = [];
    private readonly string product;
    private readonly string release;
    private readonly Uri? endpoint;
    private readonly string auth;
    private bool disposed;
    private int reportedFatal;

    /// <summary>Whether the reporter has a usable destination and has not been disposed.</summary>
    internal bool IsEnabled => endpoint is not null && !Volatile.Read(ref disposed);

    /// <summary>Configures the product destination and registers automatic crash reporting.</summary>
    internal WidgetErrorReporting(string product)
    {
        this.product = product;
        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "unknown";
        release = $"{product}@{version}";
        bool disabled = string.Equals(Environment.GetEnvironmentVariable("VIBEWARE_ERROR_REPORTING"),
            "off", StringComparison.OrdinalIgnoreCase);
        var dsn = disabled ? null : SentryBuildConfiguration.DefaultDsn;
        var match = DsnPattern.Match(dsn ?? "");
        if (match.Success)
            endpoint = new Uri($"https://{match.Groups["host"].Value}/api/{match.Groups["project"].Value}/envelope/");
        auth = "Sentry sentry_version=7, sentry_key=" + match.Groups["key"].Value;
        if (endpoint is not null) AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        if (args.IsTerminating && args.ExceptionObject is Exception error)
            CaptureFatal("process.unhandled", error);
    }

    /// <summary>Sends one fatal report within the transport timeout before the process exits.</summary>
    internal void CaptureFatal(string operation, Exception error)
    {
        if (endpoint is null || Interlocked.Exchange(ref reportedFatal, 1) != 0) return;
        try
        {
            SendAsync(CreateEnvelope(operation, error, fatal: true)).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            // Preserve the original crash when diagnostics are unavailable.
        }
    }

    /// <summary>Queues a sanitized error report for the configured project.</summary>
    internal void Capture(string operation, Exception error)
    {
        if (endpoint is null) return;
        var type = error.GetType().Name;
        lock (gate)
        {
            if (disposed || reported.Count >= 16 || !reported.Add(operation + ":" + type)) return;
            pending.Add(Task.Run(() => SendAsync(CreateEnvelope(operation, error, fatal: false))));
        }
    }

    private string CreateEnvelope(string operation, Exception error, bool fatal)
    {
        var type = error.GetType().Name;
        var frames = (new StackTrace(error, false).GetFrames() ?? [])
            .Take(40).Reverse()
            .Select(frame => frame.GetMethod())
            .Where(method => method is not null)
            .Select(method => new { function = method!.Name, module = method.DeclaringType?.FullName })
            .ToArray();
        var eventId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.Serialize(new
        {
            event_id = eventId,
            timestamp = DateTimeOffset.UtcNow,
            level = fatal ? "fatal" : "error",
            platform = "csharp",
            environment = OperatingSystem.IsWindows() ? "windows" : "linux",
            release,
            fingerprint = new[] { product, operation, type },
            tags = new { operation, architecture = RuntimeInformation.ProcessArchitecture.ToString() },
            exception = new
            {
                values = new[] { new
            {
                type, value = operation, stacktrace = new { frames },
                mechanism = new { type = "vibeware", handled = !fatal }
            } }
            }
        });
        return JsonSerializer.Serialize(new { event_id = eventId }) + "\n{\"type\":\"event\"}\n" + payload;
    }

    /// <summary>Sends a single envelope without following redirects.</summary>
    private async Task SendAsync(string envelope)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.TryAddWithoutValidation("X-Sentry-Auth", auth);
            request.Content = new StringContent(envelope, Encoding.UTF8);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-sentry-envelope");
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) Debug.WriteLine($"Sentry returned HTTP {(int)response.StatusCode}.");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            Debug.WriteLine($"Sentry transport failed: {error.GetType().Name}");
        }
    }

    /// <summary>Gives queued reports a bounded period to finish at shutdown.</summary>
    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        Task[] outstanding;
        lock (gate)
        {
            disposed = true;
            outstanding = pending.ToArray();
        }
        try { Task.WaitAll(outstanding, TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { /* Diagnostics must not interrupt shutdown. */ }
    }

}
