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


using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace HoldMyTimezone;

/// <summary>Reveals descendant scrollbars while the pointer is inside their scroll container.</summary>
public static class ScrollBarRevealBehavior
{
    #region Fields

    private static readonly TimeSpan FadeInDuration = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(220);

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(ScrollBarRevealBehavior),
        new PropertyMetadata(false, IsEnabledChanged));

    #endregion

    #region Implementation

    /// <summary>
    /// Gets whether scrollbar reveal is enabled for a <see cref="ScrollViewer"/>.
    /// </summary>
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    /// <summary>
    /// Enables or disables scrollbar reveal for a <see cref="ScrollViewer"/>.
    /// </summary>
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Attaches or removes the presentation behavior when its enabled property changes.</summary>
    private static void IsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not ScrollViewer scrollViewer)
        {
            throw new InvalidOperationException("Scrollbar reveal can only be attached to a ScrollViewer.");
        }

        if ((bool)args.NewValue)
        {
            scrollViewer.Loaded += ScrollViewer_Loaded;
            scrollViewer.PointerEntered += ScrollViewer_PointerEntered;
            scrollViewer.PointerExited += ScrollViewer_PointerExited;
            return;
        }

        scrollViewer.Loaded -= ScrollViewer_Loaded;
        scrollViewer.PointerEntered -= ScrollViewer_PointerEntered;
        scrollViewer.PointerExited -= ScrollViewer_PointerExited;
    }

    /// <summary>Initializes scrollbar visibility when its host enters the visual tree.</summary>
    private static void ScrollViewer_Loaded(object sender, RoutedEventArgs args) =>
        SetScrollBarOpacity((ScrollViewer)sender, 0d, TimeSpan.Zero);

    /// <summary>Reveals the host's scrollbars on pointer entry.</summary>
    private static void ScrollViewer_PointerEntered(object sender, PointerRoutedEventArgs args) =>
        SetScrollBarOpacity((ScrollViewer)sender, 1d, FadeInDuration);

    /// <summary>Fades the host's scrollbars after pointer exit.</summary>
    private static void ScrollViewer_PointerExited(object sender, PointerRoutedEventArgs args) =>
        SetScrollBarOpacity((ScrollViewer)sender, 0d, FadeOutDuration);

    /// <summary>Animates descendant scrollbars to the requested opacity.</summary>
    private static void SetScrollBarOpacity(ScrollViewer scrollViewer, double opacity, TimeSpan duration)
    {
        foreach (var scrollBar in DescendantScrollBars(scrollViewer))
        {
            var animation = new DoubleAnimation
            {
                To = opacity,
                Duration = new Duration(duration)
            };
            Storyboard.SetTarget(animation, scrollBar);
            Storyboard.SetTargetProperty(animation, "Opacity");
            var storyboard = new Storyboard();
            storyboard.Children.Add(animation);
            storyboard.Begin();
        }
    }

    /// <summary>Enumerates scrollbar controls within the host's visual subtree.</summary>
    private static IEnumerable<ScrollBar> DescendantScrollBars(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is ScrollBar scrollBar)
            {
                yield return scrollBar;
            }

            foreach (var descendant in DescendantScrollBars(child))
            {
                yield return descendant;
            }
        }
    }

    #endregion
}
