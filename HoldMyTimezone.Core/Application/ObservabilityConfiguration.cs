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

namespace HoldMyTimezone.Application;

/// <summary>Contains the available process-local logging directory.</summary>
public sealed record ObservabilityConfiguration(string? LogDirectory);

/// <summary>Resolves environment and writable-directory concerns for the Windows logging composition root.</summary>
public sealed class ObservabilityConfigurationService
{

    #region Methods and properties
    /// <summary>Loads the local logging configuration without allowing failures to block startup.</summary>
    public ObservabilityConfiguration Load()
    {
        return new ObservabilityConfiguration(PrepareLogDirectory());
    }

    #endregion

    #region Implementation

    /// <summary>Creates the configured log directory, returning null when it is unavailable.</summary>
    private static string? PrepareLogDirectory()
    {
        try
        {
            var overrideDirectory = ReadEnvironmentVariable("HOLDMYTIMEZONE_LOG_DIRECTORY");
            var directory = string.IsNullOrWhiteSpace(overrideDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HoldMyTimezone", "logs")
                : Path.GetFullPath(overrideDirectory);
            Directory.CreateDirectory(directory);
            return directory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Reads an optional environment setting without allowing denied access to block startup.</summary>
    private static string? ReadEnvironmentVariable(string name)
    {
        try
        {
            return Environment.GetEnvironmentVariable(name);
        }
        catch (System.Security.SecurityException)
        {
            return null;
        }
    }

    #endregion

}
