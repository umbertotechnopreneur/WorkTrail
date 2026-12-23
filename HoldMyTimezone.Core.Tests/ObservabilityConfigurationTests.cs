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


using System;
using HoldMyTimezone.Services;
using Xunit;

namespace HoldMyTimezone.Core.Tests;

/// <summary>Exercises the explicit runtime opt-out for crash reporting.</summary>
[Collection(ProcessEnvironmentCollection.Name)]
public sealed class ObservabilityConfigurationTests
{
    [Fact]
    public void ReportingOptOut_DisablesTheReporter()
    {
        const string name = "VIBEWARE_ERROR_REPORTING";
        var previous = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);
        try
        {
            Environment.SetEnvironmentVariable(name, "off", EnvironmentVariableTarget.Process);
            using var reporting = ApplicationErrorService.EnableRemoteReporting();
            Assert.Equal("disabled", ApplicationErrorService.RemoteReportingStatus);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, previous, EnvironmentVariableTarget.Process);
        }
    }
}
