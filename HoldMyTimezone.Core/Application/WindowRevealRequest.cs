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

/// <summary>Identifies the foreground window and already-created peer windows.</summary>
public sealed record WindowRevealRequest(long MainWindowHandle, IReadOnlyList<long> OpenWindowHandles)
{
    /// <summary>Limits automatic activation to peers that are visible and not minimized.</summary>
    public bool VisiblePeersOnly { get; init; }
}
