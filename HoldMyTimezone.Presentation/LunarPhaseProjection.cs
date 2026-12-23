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


namespace HoldMyTimezone.Presentation;

/// <summary>Describes the localized phase name and illuminated lunar-disc percentage.</summary>
public sealed record LunarPhasePresentation(
    string LocalizationKey,
    double IlluminatedPercentage,
    string Glyph);

/// <summary>Projects the astronomy phase angle into stable presentation data.</summary>
public static class LunarPhaseProjection
{
    #region Implementation

    /// <summary>Creates an eight-phase presentation and a rounded illuminated percentage.</summary>
    public static LunarPhasePresentation Create(double phaseAngleDegrees)
    {
        if (!double.IsFinite(phaseAngleDegrees))
        {
            throw new ArgumentOutOfRangeException(nameof(phaseAngleDegrees));
        }

        // Shift by half a sector so each named phase is centered on its 45-degree interval.
        var normalizedAngleDegrees = (phaseAngleDegrees % 360d + 360d) % 360d;
        var phaseIndex = (int)Math.Floor((normalizedAngleDegrees + 22.5d) / 45d) % 8;
        var (localizationKey, glyph) = phaseIndex switch
        {
            0 => ("WorldClock.MoonPhase.New", "🌑"),
            1 => ("WorldClock.MoonPhase.WaxingCrescent", "🌒"),
            2 => ("WorldClock.MoonPhase.FirstQuarter", "🌓"),
            3 => ("WorldClock.MoonPhase.WaxingGibbous", "🌔"),
            4 => ("WorldClock.MoonPhase.Full", "🌕"),
            5 => ("WorldClock.MoonPhase.WaningGibbous", "🌖"),
            6 => ("WorldClock.MoonPhase.LastQuarter", "🌗"),
            7 => ("WorldClock.MoonPhase.WaningCrescent", "🌘"),
            _ => throw new InvalidDataException("The lunar phase index is outside the supported range.")
        };
        // Illumination varies continuously even though the displayed phase name has eight steps.
        var phaseAngleRadians = normalizedAngleDegrees * Math.PI / 180d;
        var unroundedIlluminatedPercentage = (1d - Math.Cos(phaseAngleRadians)) * 50d;
        var illuminatedPercentage = Math.Round(
            unroundedIlluminatedPercentage,
            MidpointRounding.AwayFromZero);

        return new LunarPhasePresentation(localizationKey, illuminatedPercentage, glyph);
    }

    #endregion
}
