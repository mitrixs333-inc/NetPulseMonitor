using System.Runtime.InteropServices;

namespace NetPulseMonitor.Core;

internal static class NativeMethods
{
    // --- IP Helper API (GetIfTable2 / FreeMibTable) ---

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    public static extern int GetIfTable2(out IntPtr table);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    public static extern void FreeMibTable(IntPtr memory);

    public const uint IF_TYPE_OTHER = 1;
    public const uint IF_TYPE_ETHERNET_CSMACD = 6;
    public const uint IF_TYPE_SOFTWARE_LOOPBACK = 24;
    public const uint IF_TYPE_TUNNEL = 131;
    public const uint IF_TYPE_IEEE80211 = 71;
    public const uint IF_TYPE_WWANPP = 243;
    public const uint IF_TYPE_WWANPP2 = 244;

    public const int IF_OPER_STATUS_UP = 1;

    /// <summary>
    /// Exact x64 layout of Windows SDK MIB_IF_ROW2 (1352 bytes).
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 1352, CharSet = CharSet.Unicode)]
    public unsafe struct MIB_IF_ROW2
    {
        [FieldOffset(0)] public ulong InterfaceLuid;
        [FieldOffset(8)] public uint InterfaceIndex;
        [FieldOffset(12)] public Guid InterfaceGuid;
        [FieldOffset(28)] public fixed char Alias[257];
        [FieldOffset(542)] public fixed char Description[257];
        [FieldOffset(1056)] public uint PhysicalAddressLength;
        [FieldOffset(1060)] public fixed byte PhysicalAddress[32];
        [FieldOffset(1092)] public fixed byte PermanentPhysicalAddress[32];
        [FieldOffset(1124)] public uint Mtu;
        [FieldOffset(1128)] public uint Type;
        [FieldOffset(1132)] public uint TunnelType;
        [FieldOffset(1136)] public uint MediaType;
        [FieldOffset(1140)] public uint PhysicalMediumType;
        [FieldOffset(1144)] public uint AccessType;
        [FieldOffset(1148)] public uint DirectionType;
        [FieldOffset(1152)] public byte InterfaceAndOperStatusFlags;
        [FieldOffset(1156)] public int OperStatus;
        [FieldOffset(1160)] public int AdminStatus;
        [FieldOffset(1164)] public int MediaConnectState;
        [FieldOffset(1168)] public Guid NetworkGuid;
        [FieldOffset(1184)] public uint ConnectionType;
        [FieldOffset(1192)] public ulong TransmitLinkSpeed;
        [FieldOffset(1200)] public ulong ReceiveLinkSpeed;
        [FieldOffset(1208)] public ulong InOctets;
        [FieldOffset(1216)] public ulong InUcastPkts;
        [FieldOffset(1224)] public ulong InNUcastPkts;
        [FieldOffset(1232)] public ulong InDiscards;
        [FieldOffset(1240)] public ulong InErrors;
        [FieldOffset(1248)] public ulong InUnknownProtos;
        [FieldOffset(1256)] public ulong InUcastOctets;
        [FieldOffset(1264)] public ulong InMulticastOctets;
        [FieldOffset(1272)] public ulong InBroadcastOctets;
        [FieldOffset(1280)] public ulong OutOctets;
        [FieldOffset(1288)] public ulong OutUcastPkts;
        [FieldOffset(1296)] public ulong OutNUcastPkts;
        [FieldOffset(1304)] public ulong OutDiscards;
        [FieldOffset(1312)] public ulong OutErrors;
        [FieldOffset(1320)] public ulong OutUcastOctets;
        [FieldOffset(1328)] public ulong OutMulticastOctets;
        [FieldOffset(1336)] public ulong OutBroadcastOctets;
        [FieldOffset(1344)] public ulong OutQLen;

        // InterfaceAndOperStatusFlags bit flags:
        // bit 0: HardwareInterface
        // bit 1: FilterInterface
        // bit 2: ConnectorPresent
        // bit 3: NotAuthenticated
        // bit 4: NotMediaConnected
        // bit 5: Paused
        // bit 6: LowPower
        // bit 7: EndPointInterface
        public bool IsHardwareInterface => (InterfaceAndOperStatusFlags & 0x01) != 0;
        public bool IsFilterInterface => (InterfaceAndOperStatusFlags & 0x02) != 0;

        public string GetAlias()
        {
            fixed (char* ptr = Alias)
                return new string(ptr);
        }

        public string GetDescription()
        {
            fixed (char* ptr = Description)
                return new string(ptr);
        }
    }

    // --- Window / Taskbar APIs ---

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int X,
        int Y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    public static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    public static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    public static nint GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);

    public static nint SetWindowLongPtr(IntPtr hWnd, int nIndex, nint newValue) =>
        IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, newValue) : SetWindowLong32(hWnd, nIndex, (int)newValue);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_LAYERED = 0x00080000;

    public const int WM_NCLBUTTONDOWN = 0xA1;
    public const int HTCAPTION = 0x2;

    // --- DWM (Windows 10/11 Dark Mode & Rounded Corners) ---

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWCP_ROUND = 2;

    // --- Fullscreen Detection ---

    public enum QUERY_USER_NOTIFICATION_STATE
    {
        QUNS_NOT_PRESENT = 1,
        QUNS_BUSY = 2,
        QUNS_RUNNING_D3D_FULL_SCREEN = 3,
        QUNS_PRESENTATION_MODE = 4,
        QUNS_ACCEPTS_NOTIFICATIONS = 5,
        QUNS_QUIET_TIME = 6,
        QUNS_APP = 7
    }

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE pquns);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
}
