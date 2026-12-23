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

using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using HoldMyTimezone.Application;

namespace HoldMyTimezone.Services;

/// <summary>Provides localized labels for window visibility and application exit in the notification-area menu.</summary>
public sealed record TrayIconMenuLabels(string ShowMainWindow, string HideMainWindow, string CloseApplication);

/// <summary>Identifies application commands forwarded from the native notification-area menu.</summary>
public enum TrayIconMenuCommand : uint
{
    /// <summary>Shows application settings.</summary>
    Settings = 10,
    /// <summary>Shows About.</summary>
    About = 11,
    /// <summary>Reveals all existing HoldMyTimezone windows.</summary>
    ShowAllWindows = 12
}

/// <summary>Contains current localized action labels and availability for one tray menu opening.</summary>
public sealed record TrayIconMenuState(
    string ShowAllWindows,
    IReadOnlyDictionary<string, string> ViewLabels,
    string Settings,
    string About,
    bool WorkspaceReady);

/// <summary>Owns the notification-area icon that can hide and restore one top-level HoldMyTimezone window.</summary>
public sealed class TrayIconService : IDisposable
{

    #region Fields
    private const uint NotificationIconAdd = 0x00000000;
    private const uint NotificationIconModify = 0x00000001;
    private const uint NotificationIconDelete = 0x00000002;
    private const uint NotificationIconSetVersion = 0x00000004;
    private const uint NotificationIconMessage = 0x00000001;
    private const uint NotificationIconIcon = 0x00000002;
    private const uint NotificationIconTip = 0x00000004;
    private const uint NotificationIconShowTip = 0x00000080;
    private const uint NotificationIconVersion4 = 4;
    private const uint TrayCallbackMessage = 0x8000 + 0x350;
    private const uint IconSelectMessage = 0x0400;
    private const uint IconKeySelectMessage = 0x0401;
    private const uint ContextMenuMessage = 0x007B;
    private const uint ImageIcon = 1;
    private const uint LoadImageFromFile = 0x0010;
    private const uint MenuString = 0x0000;
    private const uint MenuDisabled = 0x0003;
    private const uint MenuSeparator = 0x0800;
    private const uint TrackPopupMenuReturnCommand = 0x0100;
    private const uint TrackPopupMenuNoNotify = 0x0080;
    private const uint TrackPopupMenuRightButton = 0x0002;
    private const uint TrackPopupMenuWorkArea = 0x10000;
    private const uint MenuCommandToggleWindow = 1;
    private const uint MenuCommandCloseApplication = 2;
    private const uint MenuCommandFirstView = 100;
    private const uint NullWindowMessage = 0;
    private const int ShowWindowHide = 0;
    private const int ShowWindowNormal = 1;
    private const int ShowWindowRestore = 9;
    private static readonly UIntPtr SubclassId = new(1);
    private static readonly SubclassProcDelegate SubclassProcedure = WindowSubclassProcedure;
    private readonly ILogger _logger;
    private readonly NotifyIconDelegate _notifyIcon;
    private GCHandle _selfHandle;
    private IntPtr _windowHandle;
    private IntPtr _iconHandle;
    private TrayIconMenuLabels? _menuLabels;
    private string _toolTip = string.Empty;
    private uint _taskbarCreatedMessage;
    private bool _iconRegistered;
    private bool _disposed;

    #endregion

    #region Initialization

    /// <summary>Creates the native notification-area owner with process-local diagnostics.</summary>
    public TrayIconService(ILogger logger)
        : this(logger, ShellNotifyIcon)
    {
    }

    /// <summary>Connects notification-area ownership to logging and the shell operation delegate.</summary>
    internal TrayIconService(ILogger logger, NotifyIconDelegate notifyIcon)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notifyIcon = notifyIcon ?? throw new ArgumentNullException(nameof(notifyIcon));
    }

    #endregion

    #region Fields

    /// <summary>Occurs after the user explicitly selects Close app in the notification-area context menu.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Occurs when an application action is selected; handlers must defer work until the native callback returns.</summary>
    public event Action<TrayIconMenuCommand>? CommandRequested;

    /// <summary>Occurs when a canonical desktop view is selected; handlers must defer work until the native callback returns.</summary>
    public event Action<string>? ViewRequested;

    #endregion

    #region Methods and properties

    /// <summary>Gets or sets the UI-owned snapshot provider invoked immediately before the native menu opens.</summary>
    public Func<TrayIconMenuState>? MenuStateProvider { get; set; }

    /// <summary>Registers the notification-area icon without changing the main window's visibility.</summary>
    public void ShowInNotificationArea(IntPtr windowHandle, string iconPath, string toolTip, TrayIconMenuLabels menuLabels)
    {
        ThrowIfDisposed();
        EnsureAttached(windowHandle, iconPath, toolTip, menuLabels);
    }

    /// <summary>Registers the notification-area icon if necessary, then hides the main window from the taskbar.</summary>
    public void HideToNotificationArea(IntPtr windowHandle, string iconPath, string toolTip, TrayIconMenuLabels menuLabels)
    {
        ShowInNotificationArea(windowHandle, iconPath, toolTip, menuLabels);

        // Hiding the real top-level window removes its taskbar button while leaving its message queue available for the tray callback.
        _ = ShowWindow(_windowHandle, ShowWindowHide);
    }

    /// <summary>Restores and foregrounds the attached main window when it was hidden or minimized.</summary>
    public void ShowMainWindow()
    {
        ThrowIfDisposed();
        if (_windowHandle == IntPtr.Zero)
        {
            return;
        }

        RestoreMainWindowIfHidden();
        // A minimized window is still visible to USER32 and needs an explicit restore before foregrounding.
        if (IsIconic(_windowHandle))
        {
            _ = ShowWindow(_windowHandle, ShowWindowRestore);
        }

        _ = SetForegroundWindow(_windowHandle);
    }

    /// <summary>Removes the icon and releases the native subclass before the owning window is destroyed.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        MenuStateProvider = null;
        ReleaseNativeResources();
    }

    #endregion

    #region Implementation

    /// <summary>Validates tray input and attaches native resources to the owning window once.</summary>
    private void EnsureAttached(IntPtr windowHandle, string iconPath, string toolTip, TrayIconMenuLabels menuLabels)
    {
        if (windowHandle == IntPtr.Zero)
        {
            throw new ArgumentException("A valid top-level window handle is required for the notification-area icon.", nameof(windowHandle));
        }

        if (string.IsNullOrWhiteSpace(iconPath))
        {
            throw new ArgumentException("The notification-area icon path is required.", nameof(iconPath));
        }

        if (string.IsNullOrWhiteSpace(toolTip))
        {
            throw new ArgumentException("The notification-area tooltip is required.", nameof(toolTip));
        }

        ArgumentNullException.ThrowIfNull(menuLabels);
        if (string.IsNullOrWhiteSpace(menuLabels.ShowMainWindow)
            || string.IsNullOrWhiteSpace(menuLabels.HideMainWindow)
            || string.IsNullOrWhiteSpace(menuLabels.CloseApplication))
        {
            throw new ArgumentException("Every notification-area context-menu label is required.", nameof(menuLabels));
        }

        if (_windowHandle != IntPtr.Zero)
        {
            if (_windowHandle != windowHandle)
            {
                throw new InvalidOperationException("The notification-area icon is already attached to a different window.");
            }

            _menuLabels = menuLabels;
            _toolTip = toolTip;
            try
            {
                // Explorer may have lost the icon even when no TaskbarCreated callback has reached this window yet.
                EnsureIconRegistered();
            }
            catch (Exception exception)
            {
                RestoreMainWindowIfHidden();
                _logger.LogError(exception, "Notification-area icon verification failed; the main window remains available.");
                throw;
            }

            return;
        }

        if (!File.Exists(iconPath))
        {
            throw new FileNotFoundException("The notification-area icon file is unavailable.", iconPath);
        }

        _windowHandle = windowHandle;
        _menuLabels = menuLabels;
        _toolTip = toolTip;
        _selfHandle = GCHandle.Alloc(this);
        try
        {
            _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
            if (_taskbarCreatedMessage == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not register for taskbar recreation messages.");
            }

            if (!SetWindowSubclass(_windowHandle, SubclassProcedure, SubclassId, GCHandle.ToIntPtr(_selfHandle)))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not receive notification-area icon activation messages.");
            }

            _iconHandle = LoadImage(IntPtr.Zero, iconPath, ImageIcon, 0, 0, LoadImageFromFile);
            if (_iconHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not load its notification-area icon.");
            }

            EnsureIconRegistered();
        }
        catch (Exception exception)
        {
            // A failed registration leaves the player visible and removes every partially registered native resource.
            ReleaseNativeResources();
            _logger.LogError(exception, "Notification-area icon initialization failed.");
            throw;
        }
    }

    /// <summary>Releases the tray icon, native subclass, icon handle, and managed callback ownership.</summary>
    private void ReleaseNativeResources()
    {
        RemoveNotificationIcon();

        if (_windowHandle != IntPtr.Zero)
        {
            _ = RemoveWindowSubclass(_windowHandle, SubclassProcedure, SubclassId);
        }

        if (_iconHandle != IntPtr.Zero)
        {
            _ = DestroyIcon(_iconHandle);
            _iconHandle = IntPtr.Zero;
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }

        _windowHandle = IntPtr.Zero;
        _menuLabels = null;
        _toolTip = string.Empty;
    }

    /// <summary>Verifies or recreates the shell icon before the main window can be hidden.</summary>
    private void EnsureIconRegistered()
    {
        var notification = CreateNotificationData();
        if (_iconRegistered)
        {
            if (_notifyIcon(NotificationIconModify, ref notification))
            {
                return;
            }

            // A successful earlier NIM_ADD describes the old shell; only a current shell response permits hiding.
            _iconRegistered = false;
            _logger.LogWarning("The notification-area icon is no longer available; registering it again. Win32Error={Win32Error}", Marshal.GetLastWin32Error());
        }

        if (!_notifyIcon(NotificationIconAdd, ref notification))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not add its notification-area icon.");
        }

        _iconRegistered = true;
        if (!_notifyIcon(NotificationIconSetVersion, ref notification))
        {
            var error = Marshal.GetLastWin32Error();
            // A partially configured icon must not strand the player with unusable activation messages.
            RemoveNotificationIcon();
            throw new Win32Exception(error, "HoldMyTimezone could not configure notification-area icon activation.");
        }

        _logger.LogInformation("Notification-area icon attached to the HoldMyTimezone main window.");
    }

    /// <summary>Removes the shell icon while permitting cleanup during shell shutdown.</summary>
    private void RemoveNotificationIcon()
    {
        if (!_iconRegistered)
        {
            return;
        }

        var notification = CreateNotificationData();
        if (!_notifyIcon(NotificationIconDelete, ref notification))
        {
            // Cleanup cannot retain ownership indefinitely when the shell is shutting down or unavailable.
            _logger.LogWarning("The notification-area icon could not be removed. Win32Error={Win32Error}", Marshal.GetLastWin32Error());
        }

        _iconRegistered = false;
    }

    /// <summary>Restores tray registration after Explorer recreates the taskbar.</summary>
    private void OnTaskbarCreated()
    {
        try
        {
            // Reuse the live window subclass and HICON; repeated broadcasts must not create duplicate native owners.
            EnsureIconRegistered();
            _logger.LogInformation("Notification-area icon verified after taskbar recreation.");
        }
        catch (Exception exception)
        {
            // Recovery is best-effort inside a native callback. Expose the player and keep its owner attached for a later retry.
            RestoreMainWindowIfHidden();
            _logger.LogError(exception, "Notification-area icon recovery after taskbar recreation failed; the main window remains available.");
        }
    }

    /// <summary>Exposes the main window when tray recovery cannot guarantee access.</summary>
    private void RestoreMainWindowIfHidden()
    {
        if (!IsWindowVisible(_windowHandle))
        {
            _ = ShowWindow(_windowHandle, ShowWindowNormal);
            if (!IsWindowVisible(_windowHandle))
            {
                _logger.LogError("The main window could not be restored after notification-area icon failure.");
            }
        }
    }

    /// <summary>Toggles the existing window while ensuring a usable tray icon before hiding it.</summary>
    private void ToggleMainWindowVisibility()
    {
        if (_disposed || _windowHandle == IntPtr.Zero)
        {
            return;
        }

        if (IsMainWindowPresented())
        {
            EnsureIconRegistered();
            _ = ShowWindow(_windowHandle, ShowWindowHide);
            return;
        }

        // Restoring the same native window preserves the active WinUI surface and places it in the foreground after a tray click.
        ShowMainWindow();
    }

    /// <summary>Builds the localized native tray menu and forwards the selected command.</summary>
    private void ShowContextMenu()
    {
        if (_disposed || _windowHandle == IntPtr.Zero || _menuLabels is null)
        {
            return;
        }

        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not create its notification-area context menu.");
        }

        try
        {
            IReadOnlyList<WindowViewDefinition> views = [];
            var toggleText = IsMainWindowPresented()
                ? _menuLabels.HideMainWindow
                : _menuLabels.ShowMainWindow;
            AppendCommand(menu, MenuCommandToggleWindow, toggleText);
            if (MenuStateProvider?.Invoke() is { } state)
            {
                AppendCommand(menu, (uint)TrayIconMenuCommand.ShowAllWindows, state.ShowAllWindows, state.WorkspaceReady);
                AppendSeparator(menu);
                views = WindowViewCatalog.All;
                for (var index = 0; index < views.Count; index++)
                {
                    AppendCommand(menu, MenuCommandFirstView + (uint)index, state.ViewLabels[views[index].WindowKey], state.WorkspaceReady);
                }
                AppendSeparator(menu);
                AppendCommand(menu, (uint)TrayIconMenuCommand.Settings, state.Settings, state.WorkspaceReady);
                AppendCommand(menu, (uint)TrayIconMenuCommand.About, state.About, state.WorkspaceReady);
                AppendSeparator(menu);
            }
            AppendCommand(menu, MenuCommandCloseApplication, _menuLabels.CloseApplication);

            if (!GetCursorPos(out var cursorPosition))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not position its notification-area context menu.");
            }

            // Windows requires the owner to be foreground before a tray popup so outside clicks dismiss it correctly.
            _ = SetForegroundWindow(_windowHandle);
            var command = TrackPopupMenuEx(
                menu,
                TrackPopupMenuReturnCommand | TrackPopupMenuNoNotify | TrackPopupMenuRightButton | TrackPopupMenuWorkArea,
                cursorPosition.X,
                cursorPosition.Y,
                _windowHandle,
                IntPtr.Zero);
            if (command == MenuCommandToggleWindow)
            {
                ToggleMainWindowVisibility();
            }
            else if (command == MenuCommandCloseApplication)
            {
                ExitRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (command >= MenuCommandFirstView && command - MenuCommandFirstView < (uint)views.Count)
            {
                ViewRequested?.Invoke(views[(int)(command - MenuCommandFirstView)].WindowKey);
            }
            else if (Enum.IsDefined(typeof(TrayIconMenuCommand), command))
            {
                CommandRequested?.Invoke((TrayIconMenuCommand)command);
            }
        }
        finally
        {
            _ = DestroyMenu(menu);
            _ = PostMessage(_windowHandle, NullWindowMessage, IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>Distinguishes a launcher on the desktop from a hidden or minimized one.</summary>
    private bool IsMainWindowPresented() => IsWindowVisible(_windowHandle) && !IsIconic(_windowHandle);

    // menu identifies the owned native popup being populated.
    // command identifies the action returned by TrackPopupMenuEx.
    // label contains the current localized action text.
    // enabled indicates whether the existing application surface can handle this action now.
    /// <summary>Appends a labelled command with its current enabled state to the popup.</summary>
    private static void AppendCommand(IntPtr menu, uint command, string label, bool enabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var flags = MenuString | (enabled ? 0u : MenuDisabled);
        if (!AppendMenu(menu, flags, new UIntPtr(command), label))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not populate its notification-area context menu.");
        }
    }

    // menu identifies the owned native popup whose next action group is being separated.
    /// <summary>Adds a separator between native tray menu action groups.</summary>
    private static void AppendSeparator(IntPtr menu)
    {
        if (!AppendMenu(menu, MenuSeparator, UIntPtr.Zero, string.Empty))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HoldMyTimezone could not separate notification-area menu groups.");
        }
    }

    /// <summary>Builds the shell notification structure from the currently owned window and icon.</summary>
    private NotifyIconData CreateNotificationData() => new()
    {
        Size = Marshal.SizeOf<NotifyIconData>(),
        WindowHandle = _windowHandle,
        Id = 1,
        Flags = _iconHandle == IntPtr.Zero
            ? NotificationIconMessage
            : NotificationIconMessage | NotificationIconIcon | NotificationIconTip | NotificationIconShowTip,
        CallbackMessage = TrayCallbackMessage,
        IconHandle = _iconHandle,
        ToolTip = _toolTip,
        Info = string.Empty,
        InfoTitle = string.Empty,
        Version = NotificationIconVersion4
    };

    /// <summary>Dispatches tray and taskbar messages without unwinding exceptions through Windows.</summary>
    private static IntPtr WindowSubclassProcedure(
        IntPtr windowHandle,
        uint message,
        UIntPtr wParam,
        IntPtr lParam,
        UIntPtr subclassId,
        IntPtr referenceData)
    {
        if (referenceData != IntPtr.Zero
            && GCHandle.FromIntPtr(referenceData).Target is TrayIconService service
            && !service._disposed)
        {
            try
            {
                if (message == service._taskbarCreatedMessage)
                {
                    service.OnTaskbarCreated();
                }
                else if (message == TrayCallbackMessage)
                {
                    var activationMessage = (uint)lParam.ToInt64() & 0xFFFF;
                    // Version 4 emits semantic selection/context-menu events; handling raw button-up as well toggles twice.
                    if (activationMessage is IconSelectMessage or IconKeySelectMessage)
                    {
                        service.ToggleMainWindowVisibility();
                    }
                    else if (activationMessage == ContextMenuMessage)
                    {
                        service.ShowContextMenu();
                    }
                }
            }
            catch (Exception exception)
            {
                // Native window callbacks must always return control to Windows, even if the tray state is no longer usable.
                service._logger.LogError(exception, "Notification-area icon activation failed.");
            }
        }

        return DefSubclassProc(windowHandle, message, wParam, lParam);
    }

    /// <summary>Rejects tray operations after native resources have been released.</summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    #endregion

    #region Nested types

    /// <summary>Matches the shell notification structure, including fixed-size Unicode strings.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct NotifyIconData
    {
        public int Size;
        public IntPtr WindowHandle;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr IconHandle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string ToolTip;

        public uint State;
        public uint StateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;

        public uint TimeoutOrVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;

        public uint InfoFlags;
        public Guid GuidItem;
        public IntPtr BalloonIconHandle;

        public uint Version
        {
            readonly get => TimeoutOrVersion;
            set => TimeoutOrVersion = value;
        }
    }

    /// <summary>Matches a native point in physical desktop coordinates.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr SubclassProcDelegate(
        IntPtr windowHandle,
        uint message,
        UIntPtr wParam,
        IntPtr lParam,
        UIntPtr subclassId,
        IntPtr referenceData);

    internal delegate bool NotifyIconDelegate(uint message, ref NotifyIconData notificationData);

    #endregion

    #region Implementation

    /// <summary>Registers a named shell notification message.</summary>
    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessage(string message);

    /// <summary>Adds, updates, or removes a shell notification-area icon.</summary>
    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData notificationData);

    /// <summary>Loads the native icon resource from the supplied source.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int desiredWidth, int desiredHeight, uint loadFlags);

    /// <summary>Releases an owned native icon handle.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr iconHandle);

    /// <summary>Checks the native window visibility flag.</summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr windowHandle);

    // windowHandle identifies the main window whose minimized state is being read.
    /// <summary>Checks whether the native window is minimized.</summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr windowHandle);

    /// <summary>Changes native window visibility according to the supplied show command.</summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr windowHandle, int command);

    /// <summary>Requests foreground activation for a native window.</summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr windowHandle);

    /// <summary>Allocates a native popup menu.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreatePopupMenu();

    /// <summary>Adds a labelled command or separator to a native menu.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(IntPtr menuHandle, uint flags, UIntPtr itemId, string text);

    /// <summary>Displays a native popup and returns the selected command.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint TrackPopupMenuEx(IntPtr menuHandle, uint flags, int x, int y, IntPtr ownerWindowHandle, IntPtr parameters);

    /// <summary>Reads the pointer position in desktop coordinates.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);

    /// <summary>Releases an owned native menu.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr menuHandle);

    /// <summary>Queues a native message without waiting for its handler.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr windowHandle, uint message, IntPtr wParam, IntPtr lParam);

    /// <summary>Installs a native window callback with caller-owned lifetime.</summary>
    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr windowHandle, SubclassProcDelegate procedure, UIntPtr subclassId, IntPtr referenceData);

    /// <summary>Detaches the registered native window callback.</summary>
    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr windowHandle, SubclassProcDelegate procedure, UIntPtr subclassId);

    /// <summary>Forwards an unhandled message to the remaining native callback chain.</summary>
    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr windowHandle, uint message, UIntPtr wParam, IntPtr lParam);

    #endregion

}
