using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace NetPulseMonitor.Core;

public sealed record ActiveAppInfo(
    int ProcessId,
    string Name,
    string ExecutablePath,
    int ActiveConnections,
    bool IsBlocked,
    bool IsProtected);

public static class BlockerService
{
    private const string HostsBeginMarker = "# BEGIN NetPulseMonitor";
    private const string HostsEndMarker = "# END NetPulseMonitor";
    private const string FirewallPrefix = "NetPulseBlock_";

    private static readonly string HostsFilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");

    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "msmpeng",
        "nissrv",
        "securityhealthservice",
        "system",
        "idle",
        "svchost",
        "lsass",
        "csrss",
        "services",
        "wininit",
        "netpulsemonitor"
    };

    public static bool IsRunningAsAdmin()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static void RestartAsAdmin()
    {
        try
        {
            string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            Application.Exit();
        }
        catch
        {
            // User cancelled UAC prompt
        }
    }

    public static (bool ok, string message) ApplyWebsiteBlocks(IEnumerable<string> domains)
    {
        if (!IsRunningAsAdmin())
            return (false, "Administrator rights required to update the Windows hosts file.");

        try
        {
            string content = File.Exists(HostsFilePath) ? File.ReadAllText(HostsFilePath) : string.Empty;
            string cleaned = RemoveManagedBlock(content).TrimEnd();

            var cleanDomains = domains
                .Select(NormalizeDomain)
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(cleaned))
            {
                sb.AppendLine(cleaned);
                sb.AppendLine();
            }

            if (cleanDomains.Count > 0)
            {
                sb.AppendLine(HostsBeginMarker);
                foreach (string d in cleanDomains)
                {
                    sb.AppendLine($"127.0.0.1 {d}");
                    if (!d.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                        sb.AppendLine($"127.0.0.1 www.{d}");
                }
                sb.AppendLine(HostsEndMarker);
            }

            File.WriteAllText(HostsFilePath, sb.ToString(), new UTF8Encoding(false));
            FlushDns();
            return (true, cleanDomains.Count > 0
                ? $"Blocked {cleanDomains.Count} domain(s) successfully."
                : "All website blocks cleared.");
        }
        catch (Exception ex)
        {
            return (false, $"Failed to update hosts file: {ex.Message}");
        }
    }

    public static (bool ok, string message) SetAppBlocked(string exePath, bool block, out string error)
    {
        error = string.Empty;
        if (!IsRunningAsAdmin())
        {
            error = "Administrator rights required to modify Windows Firewall rules.";
            return (false, error);
        }

        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            error = "Executable path is unavailable.";
            return (false, error);
        }

        string fileName = Path.GetFileNameWithoutExtension(exePath);
        if (ProtectedProcesses.Contains(fileName))
        {
            error = "System/Security processes cannot be blocked for safety.";
            return (false, error);
        }

        string ruleName = GetRuleName(exePath);
        try
        {
            // Always remove existing rule first to avoid duplicates
            RunNetsh($"advfirewall firewall delete rule name=\"{ruleName}\"");

            if (block)
            {
                string args = $"advfirewall firewall add rule name=\"{ruleName}\" dir=out action=block program=\"{exePath}\" enable=yes profile=any";
                var (code, output) = RunNetsh(args);
                if (code != 0)
                {
                    error = string.IsNullOrWhiteSpace(output) ? "Firewall rule creation failed." : output.Trim();
                    return (false, error);
                }
                return (true, $"Blocked outbound traffic for {fileName}.");
            }

            return (true, $"Unblocked {fileName}.");
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return (false, error);
        }
    }

    public static List<ActiveAppInfo> GetActiveNetworkApps(HashSet<string> blockedPaths)
    {
        var countsByPid = GetTcpConnectionCountsByPid();
        var results = new List<ActiveAppInfo>();

        foreach (var kvp in countsByPid.OrderByDescending(k => k.Value))
        {
            int pid = kvp.Key;
            if (pid <= 4)
                continue;

            try
            {
                using var proc = Process.GetProcessById(pid);
                string name = proc.ProcessName;
                string exePath = string.Empty;
                try
                {
                    exePath = proc.MainModule?.FileName ?? string.Empty;
                }
                catch
                {
                    // Protected / elevated process without read access
                }

                bool isProtected = ProtectedProcesses.Contains(name);
                bool isBlocked = !string.IsNullOrEmpty(exePath) && blockedPaths.Contains(exePath);

                results.Add(new ActiveAppInfo(
                    pid,
                    name,
                    exePath,
                    kvp.Value,
                    isBlocked,
                    isProtected));
            }
            catch
            {
                // Process exited mid-scan
            }
        }

        return results;
    }

    public static string NormalizeDomain(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string d = input.Trim().ToLowerInvariant();
        if (d.StartsWith("https://", StringComparison.Ordinal))
            d = d[8..];
        else if (d.StartsWith("http://", StringComparison.Ordinal))
            d = d[7..];

        int slash = d.IndexOf('/');
        if (slash >= 0)
            d = d[..slash];

        int colon = d.IndexOf(':');
        if (colon >= 0)
            d = d[..colon];

        return d.Trim('.');
    }

    private static string GetRuleName(string exePath)
    {
        int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(exePath);
        string safeName = Path.GetFileNameWithoutExtension(exePath);
        return $"{FirewallPrefix}{safeName}_{Math.Abs(hash):X}";
    }

    private static string RemoveManagedBlock(string content)
    {
        int start = content.IndexOf(HostsBeginMarker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return content;

        int end = content.IndexOf(HostsEndMarker, start, StringComparison.OrdinalIgnoreCase);
        if (end < 0)
            return content[..start];

        end += HostsEndMarker.Length;
        return content.Remove(start, end - start);
    }

    private static void FlushDns()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = "ipconfig",
                Arguments = "/flushdns",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            p?.WaitForExit(3000);
        }
        catch { }
    }

    private static (int exitCode, string output) RunNetsh(string args)
    {
        using var p = Process.Start(new ProcessStartInfo
        {
            FileName = "netsh",
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        });

        if (p is null)
            return (-1, "Failed to start netsh.");

        string stdout = p.StandardOutput.ReadToEnd();
        string stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(5000);
        return (p.ExitCode, string.IsNullOrWhiteSpace(stdout) ? stderr : stdout);
    }

    // --- GetExtendedTcpTable P/Invoke ---

    private const int AF_INET = 2;
    private const int TCP_TABLE_OWNER_PID_ALL = 5;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int pdwSize,
        bool bOrder,
        int ulAf,
        int tableClass,
        uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
        public uint owningPid;
    }

    private static Dictionary<int, int> GetTcpConnectionCountsByPid()
    {
        var counts = new Dictionary<int, int>();
        int size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
        if (size <= 0)
            return counts;

        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            uint ret = GetExtendedTcpTable(buffer, ref size, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
            if (ret != 0)
                return counts;

            int numEntries = Marshal.ReadInt32(buffer);
            IntPtr rowPtr = IntPtr.Add(buffer, 4);
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

            for (int i = 0; i < numEntries; i++)
            {
                var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                rowPtr = IntPtr.Add(rowPtr, rowSize);

                // Ignore loopback / unconnected entries
                if (row.remoteAddr == 0 || row.remoteAddr == 0x0100007F)
                    continue;

                int pid = (int)row.owningPid;
                counts[pid] = counts.GetValueOrDefault(pid, 0) + 1;
            }
        }
        catch
        {
            // Ignore transient table size mismatch
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return counts;
    }
}
