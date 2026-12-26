using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AirSend;

internal sealed record TrayItem(string Label, Action? Invoke = null, bool Enabled = true, bool Checked = false,
    IReadOnlyList<TrayItem>? Children = null)
{
    internal static readonly TrayItem Separator = new("");
}

internal sealed class TrayIcon : IDisposable
{
    private const uint Callback = 0x8001;
    private const uint ShowMenu = 0x8002;
    private const uint EndSession = 0x0016;
    private const uint LeftButtonUp = 0x0202;
    private const uint RightButtonUp = 0x0205;
    private const uint ContextMenu = 0x007B;
    private readonly IntPtr window;
    private readonly IntPtr icon;
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly Subclass procedure;
    private readonly Action toggle;
    private readonly Action menuRequested;
    private readonly Action sessionEnding;
    private IReadOnlyList<TrayItem>? pendingMenu;
    private NotifyIconData data;

    internal bool IsAvailable { get; private set; }

    internal TrayIcon(IntPtr window, string iconPath, Action toggle, Action menuRequested, Action sessionEnding)
    {
        this.window = window;
        this.toggle = toggle;
        this.menuRequested = menuRequested;
        this.sessionEnding = sessionEnding;
        // SM_CXSMICON and SM_CYSMICON pick the image drawn for the notification area.
        icon = LoadImage(IntPtr.Zero, iconPath, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10);
        if (icon == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        data = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = window,
            Id = 1,
            Flags = 7,
            CallbackMessage = Callback,
            Icon = icon,
            Tip = "AirSend",
            Info = "",
            InfoTitle = ""
        };
        procedure = HandleMessage;
        if (!SetWindowSubclass(window, procedure, 1, 0))
        {
            DestroyIcon(icon);
            throw new InvalidOperationException("Unable to attach the AirSend tray icon.");
        }
        IsAvailable = Shell_NotifyIcon(0, ref data);
    }

    private IntPtr HandleMessage(IntPtr hwnd, uint message, UIntPtr wParam, IntPtr lParam,
        UIntPtr id, UIntPtr reference)
    {
        if (message == taskbarCreated)
        {
            IsAvailable = Shell_NotifyIcon(0, ref data);
        }
        else if (message == Callback)
        {
            switch ((uint)lParam.ToInt64())
            {
                case LeftButtonUp: toggle(); break;
                case RightButtonUp:
                case ContextMenu: menuRequested(); break;
            }
            return IntPtr.Zero;
        }
        else if (message == ShowMenu)
        {
            if (pendingMenu is { } items) TrackMenu(items);
            pendingMenu = null;
            return IntPtr.Zero;
        }
        else if (message == EndSession && wParam != UIntPtr.Zero) sessionEnding();
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    /// <summary>Opens the menu from the window procedure, because it runs its own message loop.</summary>
    internal void OpenMenu(IReadOnlyList<TrayItem> items)
    {
        if (pendingMenu is not null) return;
        pendingMenu = items;
        if (!PostMessage(window, ShowMenu, UIntPtr.Zero, IntPtr.Zero)) pendingMenu = null;
    }

    internal void SetTip(string tip)
    {
        tip = tip.Length > 127 ? tip[..127] : tip;
        if (tip == data.Tip) return;
        data.Tip = tip;
        if (IsAvailable) Shell_NotifyIcon(1, ref data);
    }

    internal void Notify(string title, string message)
    {
        if (!IsAvailable) return;
        var notification = data;
        notification.Flags = 0x10;
        notification.InfoTitle = title.Length > 63 ? title[..63] : title;
        notification.Info = message.Length > 255 ? message[..255] : message;
        Shell_NotifyIcon(1, ref notification);
    }

    private static IntPtr CreateMenu(IReadOnlyList<TrayItem> items, List<Action?> actions)
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return menu;
        foreach (var item in items)
        {
            if (item == TrayItem.Separator) { AppendMenu(menu, 0x800, 0, null); continue; }
            // Windows reads a single ampersand as a keyboard shortcut.
            var label = item.Label.Replace("&", "&&");
            var flags = (item.Enabled ? 0u : 1u) | (item.Checked ? 8u : 0u);
            if (item.Children is not null)
            {
                AppendMenu(menu, flags | 0x10, (nuint)CreateMenu(item.Children, actions), label);
                continue;
            }
            actions.Add(item.Invoke);
            AppendMenu(menu, flags, (nuint)actions.Count, label);
        }
        return menu;
    }

    private void TrackMenu(IReadOnlyList<TrayItem> items)
    {
        var actions = new List<Action?>();
        var menu = CreateMenu(items, actions);
        if (menu == IntPtr.Zero) return;
        uint selected;
        try
        {
            GetCursorPos(out var point);
            SetForegroundWindow(window);
            selected = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, window, IntPtr.Zero);
            PostMessage(window, 0, UIntPtr.Zero, IntPtr.Zero);
        }
        finally { DestroyMenu(menu); }
        if (selected != 0) actions[(int)selected - 1]?.Invoke();
    }

    public void Dispose()
    {
        Shell_NotifyIcon(2, ref data);
        RemoveWindowSubclass(window, procedure, 1);
        DestroyIcon(icon);
        IsAvailable = false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        internal uint Size;
        internal IntPtr Window;
        internal uint Id, Flags, CallbackMessage;
        internal IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Tip;
        internal uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Info;
        internal uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] internal string InfoTitle;
        internal uint InfoFlags;
        internal Guid Guid;
        internal IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { internal int X, Y; }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr Subclass(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr reference);

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr window, Subclass callback, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr window, Subclass callback, nuint id);
    [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint action, ref NotifyIconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? label);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
}
