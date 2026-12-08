using System.Runtime.InteropServices;
using System.Text;

namespace MyThumbsApp;

public static class ExplorerHelper
{
    private static readonly Guid SID_STopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
    private static readonly Guid IID_IShellBrowser = new("000214E2-0000-0000-C000-000000000046");

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig]
        int QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object? ppvObject);
    }

    [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IOleWindow
    {
        [PreserveSig]
        int GetWindow(out IntPtr phwnd);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    public static string GetWindowClassName(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return string.Empty;
        var sb = new StringBuilder(256);
        GetClassName(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public static bool IsExplorerOrDesktopForeground(bool allowDesktop, out bool isDesktop)
    {
        isDesktop = false;
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        string cls = GetWindowClassName(fg);
        if (cls == "CabinetWClass" || cls == "ExploreWClass")
        {
            isDesktop = false;
        }
        else if (allowDesktop && (cls == "Progman" || cls == "WorkerW"))
        {
            isDesktop = true;
        }
        else
        {
            return false;
        }

        // 避免在重命名文件或搜索框打字时误触发
        uint tid = GetWindowThreadProcessId(fg, out _);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(tid, ref info) && info.hwndFocus != IntPtr.Zero)
        {
            string focusCls = GetWindowClassName(info.hwndFocus);
            if (focusCls.Contains("Edit", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("Search", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("RichEdit", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("TextBox", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static string? GetSelectedFile(bool allowDesktop)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return null;

        if (!IsExplorerOrDesktopForeground(allowDesktop, out bool isDesktop))
            return null;

        try
        {
            Type? shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return null;

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null) return null;

            dynamic windows = shell.Windows();

            if (isDesktop)
            {
                try
                {
                    object empty = Type.Missing;
                    int pHwnd = 0;
                    // SWC_DESKTOP = 8, SWFO_NEEDDISPATCH = 1
                    dynamic? desktopWin = windows.FindWindowSW(ref empty, ref empty, 8, ref pHwnd, 1);
                    if (desktopWin != null)
                    {
                        dynamic doc = desktopWin.Document;
                        dynamic selected = doc.SelectedItems();
                        if (selected != null && selected.Count > 0)
                        {
                            string path = selected.Item(0).Path;
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                                return path;
                        }
                    }
                }
                catch
                {
                    // Ignore desktop COM fallback errors
                }
                return null;
            }

            // Windows 11 多标签页支持：获取当前激活标签页句柄
            IntPtr activeTabHwnd = FindWindowEx(fg, IntPtr.Zero, "ShellTabWindowClass", null);
            string? fallbackPath = null;

            int count = windows.Count;
            for (int i = 0; i < count; i++)
            {
                try
                {
                    dynamic win = windows.Item(i);
                    if (win == null) continue;
                    long hwndVal = (long)win.HWND;
                    if ((IntPtr)hwndVal != fg) continue;

                    string? itemPath = TryGetFirstSelectedPath(win);
                    if (string.IsNullOrEmpty(itemPath)) continue;

                    if (activeTabHwnd == IntPtr.Zero)
                    {
                        return itemPath;
                    }

                    // 精准比对当前激活的 Win11 标签页
                    if (IsMatchingTab(win, activeTabHwnd))
                    {
                        return itemPath;
                    }

                    fallbackPath ??= itemPath;
                }
                catch
                {
                    // Ignore individual window errors
                }
            }

            return fallbackPath;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetFirstSelectedPath(dynamic win)
    {
        try
        {
            dynamic doc = win.Document;
            dynamic selected = doc.SelectedItems();
            if (selected != null && selected.Count > 0)
            {
                string path = selected.Item(0).Path;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    return path;
            }
        }
        catch
        {
            // Ignore
        }
        return null;
    }

    private static bool IsMatchingTab(object winObj, IntPtr activeTabHwnd)
    {
        try
        {
            if (winObj is IServiceProvider sp)
            {
                Guid sid = SID_STopLevelBrowser;
                Guid iid = IID_IShellBrowser;
                if (sp.QueryService(ref sid, ref iid, out object? browserObj) == 0 && browserObj is IOleWindow oleWin)
                {
                    if (oleWin.GetWindow(out IntPtr tabHwnd) == 0)
                    {
                        return tabHwnd == activeTabHwnd;
                    }
                }
            }
        }
        catch
        {
            // Ignore
        }
        return false;
    }
}
