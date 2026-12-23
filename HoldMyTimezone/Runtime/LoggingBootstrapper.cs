// SPDX-License-Identifier: MIT
/* VBWR B
 *
 * Project: HoldMyTimezone
 * Repository: https://github.com/umbertotechnopreneur/HoldMyTimezone
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Modified with AI: OpenAI Codex; added this header on 2026-10-10.
 * Human guidance: Umberto Giacobbi; requested VibeWare branding.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * License: MIT - see LICENSE
 *
 * VBWR E */


using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Tools.Widgets;
using HoldMyTimezone.Application;
using HoldMyTimezone.Services;

namespace HoldMyTimezone.Runtime;

/// <summary>Creates the process-wide logging pipeline used by both packaged and unpackaged launches.</summary>
internal static class LoggingBootstrapper
{
    #region Fields

    internal const string SupportAppId = "HoldMyTimezone";

    private const int RetainedFileCount = 7;
    private static readonly TimeSpan RetainedFileTime = TimeSpan.FromDays(7);
    private static int _shutdownStarted;

    #endregion

    /// <summary>Copies event metadata only, leaving task content and arbitrary messages in local logs.</summary>
    private sealed class SupportEventSink(Logger logger) : ILogEventSink, IDisposable
    {
        /// <summary>Records category, event number and failure type without event payloads.</summary>
        public void Emit(LogEvent entry)
        {
            var category = "HoldMyTimezone";
            if (entry.Properties.TryGetValue("SourceContext", out var context)
                && context is ScalarValue { Value: string name }
                && name.StartsWith("HoldMyTimezone.", StringComparison.Ordinal)
                && name.Length <= 180
                && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '+'))
            {
                category = name;
            }

            entry.Properties.TryGetValue("EventId", out var eventId);
            var eventNumber = (eventId as StructureValue)?.Properties
                .FirstOrDefault(property => property.Name == "Id")?.Value as ScalarValue;
            var number = eventNumber?.Value is int id ? id : 0;
            if (entry.Exception is { } error)
            {
                logger.Write(entry.Level, "{Category:l} event {EventId} failed with {ErrorType:l} (0x{ErrorCode:X8})",
                    category, number, error.GetType().Name, error.HResult);
            }
            else
            {
                logger.Write(entry.Level, "{Category:l} event {EventId}", category, number);
            }
        }

        /// <summary>Flushes the separate support feed when the application logger closes.</summary>
        public void Dispose() => logger.Dispose();
    }

    #region Implementation

    /// <summary>Builds the application service provider and configures console/file sinks.</summary>
    internal static ServiceProvider CreateServiceProvider()
    {
        var resolved = new ObservabilityConfigurationService().Load();
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.Console();
        var fileLoggingEnabled = false;

        try
        {
            if (resolved.LogDirectory is not null)
            {
                configuration.WriteTo.File(
                    Path.Combine(resolved.LogDirectory, "holdmytimezone-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: RetainedFileCount,
                    retainedFileTimeLimit: RetainedFileTime,
                    shared: true,
                    flushToDiskInterval: TimeSpan.FromSeconds(1));
                var supportLogger = VibeWareDiagnostics.CreateLogger(SupportAppId);
                configuration.WriteTo.Sink(new SupportEventSink(supportLogger));
                fileLoggingEnabled = true;
            }
        }
        catch (Exception exception)
        {
            // A read-only or unavailable profile must not turn diagnostics into a startup failure.
            System.Diagnostics.Debug.WriteLine($"HoldMyTimezone file logging unavailable: {exception.GetType().Name}");
        }

        Log.Logger = configuration.CreateLogger();

        // The process-wide crash reporter owns Sentry. Logging stays local so handled errors
        // and automatically generated breadcrumbs cannot create a second remote channel.
        var serviceProvider = BuildServiceProvider(fileLoggingEnabled, ApplicationErrorService.RemoteReportingStatus);

        AppDomain.CurrentDomain.ProcessExit += (_, _) => Shutdown(serviceProvider);
        return serviceProvider;
    }

    /// <summary>Releases all local logging providers.</summary>
    internal static Task ShutdownAsync(ServiceProvider serviceProvider)
    {
        if (Interlocked.Exchange(ref _shutdownStarted, 1) != 0)
        {
            return Task.CompletedTask;
        }

        try
        {
            serviceProvider.Dispose();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"HoldMyTimezone logging provider disposal unavailable: {exception.GetType().Name}");
        }
        finally
        {
            CloseLocalSinks();
        }
        return Task.CompletedTask;
    }

    /// <summary>Builds logging providers and resolves them immediately to detect initialization failures.</summary>
    private static ServiceProvider BuildServiceProvider(bool fileLoggingEnabled, string sentryStatus)
    {
        var serviceProvider = new ServiceCollection()
            .AddSingleton(new ObservabilityHealth(
                ConsoleLoggingEnabled: true,
                FileLoggingEnabled: fileLoggingEnabled,
                SentryStatus: sentryStatus,
                SendsDefaultPii: false))
            .AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddSerilog(Log.Logger, dispose: false);
            })
            .BuildServiceProvider();

        try
        {
            // Resolve logging providers before returning the application service provider.
            _ = serviceProvider.GetRequiredService<ILoggerFactory>();
            return serviceProvider;
        }
        catch
        {
            serviceProvider.Dispose();
            throw;
        }
    }

    /// <summary>Flushes logging synchronously during process exit with a local fallback on failure.</summary>
    private static void Shutdown(ServiceProvider serviceProvider)
    {
        try
        {
            ShutdownAsync(serviceProvider).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            // ProcessExit cannot surface failures; always attempt to close the local Serilog sinks.
            System.Diagnostics.Debug.WriteLine($"HoldMyTimezone logging shutdown unavailable: {exception.GetType().Name}");
            CloseLocalSinks();
        }
    }

    /// <summary>Closes local log sinks after provider shutdown.</summary>
    private static void CloseLocalSinks()
    {
        try
        {
            Log.CloseAndFlush();
        }
        catch (Exception exception)
        {
            // There is no remaining logger at this point; Debug is the last non-throwing fallback.
            System.Diagnostics.Debug.WriteLine($"HoldMyTimezone local logging flush unavailable: {exception.GetType().Name}");
        }
    }

    #endregion
}
