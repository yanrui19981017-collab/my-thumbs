using System.Runtime.InteropServices;
using System.Text;

namespace MyThumbsApp;

public static class ExplorerHelper
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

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

    public static bool IsExplorerActiveAndNotEditing()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;

        string cls = GetWindowClassName(fg);
        if (cls != "CabinetWClass" && cls != "ExploreWClass")
            return false;

        uint tid = GetWindowThreadProcessId(fg, out _);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(tid, ref info))
        {
            string focusCls = GetWindowClassName(info.hwndFocus);
            if (focusCls.Contains("Edit", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("Search", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static string? GetSelectedExplorerFile()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return null;

        try
        {
            Type? shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return null;

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null) return null;

            dynamic windows = shell.Windows();
            int count = windows.Count;
            for (int i = 0; i < count; i++)
            {
                try
                {
                    dynamic win = windows.Item(i);
                    if (win == null) continue;
                    long hwndVal = (long)win.HWND;
                    if ((IntPtr)hwndVal == fg)
                    {
                        dynamic doc = win.Document;
                        dynamic selected = doc.SelectedItems();
                        if (selected != null && selected.Count > 0)
                        {
                            string path = selected.Item(0).Path;
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                            {
                                return path;
                            }
                        }
                        break;
                    }
                }
                catch
                {
                    // Ignore non-filesystem windows
                }
            }
        }
        catch
        {
            // Ignore COM errors
        }

        return null;
    }
}
