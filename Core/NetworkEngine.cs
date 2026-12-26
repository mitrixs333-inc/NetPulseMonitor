using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetPulseMonitor.Core;

public sealed record NetworkSnapshot(
    double DownloadBytesPerSec,
    double UploadBytesPerSec,
    ulong DeltaDownloadBytes,
    ulong DeltaUploadBytes,
    ulong SessionDownloadBytes,
    ulong SessionUploadBytes,
    string AdapterName,
    string LocalIpAddress,
    int? PingMs,
    double[] DownloadHistory,
    double[] UploadHistory);

public sealed class NetworkEngine
{
    public const int HistoryCapacity = 60;

    private static readonly string[] ExcludedKeywords =
    {
        "loopback",
        "hyper-v",
        "vethernet",
        "wsl",
        "docker",
        "teredo",
        "isatap",
        "6to4",
        "virtualbox",
        "vmware",
        "vmnet",
        "tap-windows",
        "tap adapter",
        "wintun",
        "wireguard",
        "openvpn",
        "vpn",
        "nordlynx",
        "protonvpn",
        "zerotier",
        "tailscale",
        "hamachi",
        "bluetooth",
        "wan miniport",
        "qos packet scheduler",
        "wfp ",
        "npcap",
        "lightweight filter",
        "kernel debug"
    };

    private readonly Stopwatch _stopwatch = new();
    private readonly double[] _downloadHistory = new double[HistoryCapacity];
    private readonly double[] _uploadHistory = new double[HistoryCapacity];
    private int _historyIndex;
    private bool _hasBaseline;
    private static string _adapterSet = "";
    private string _prevAdapterSet = "";

    private ulong _prevTotalInBytes;
    private ulong _prevTotalOutBytes;

    public ulong SessionDownloadBytes { get; private set; }
    public ulong SessionUploadBytes { get; private set; }
    public string ActiveAdapterName { get; private set; } = "Detecting...";
    public string LocalIpAddress { get; private set; } = "—";
    public int? LastPingMs { get; private set; }

    private int _pingInFlight;
    private long _lastPingTick;

    public NetworkSnapshot Sample(bool enablePing, string pingTarget)
    {
        if (!_stopwatch.IsRunning)
        {
            _stopwatch.Start();
        }

        double elapsedSeconds = _stopwatch.Elapsed.TotalSeconds;
        _stopwatch.Restart();

        var (currentIn, currentOut, primaryAdapter, primaryIp) = ReadFilteredCounters();
        ActiveAdapterName = primaryAdapter;
        LocalIpAddress = primaryIp;

        double downBps = 0;
        double upBps = 0;
        ulong deltaIn = 0;
        ulong deltaOut = 0;

        // An adapter joining or leaving changes the totals; do not count that jump as traffic
        bool sameAdapters = _adapterSet == _prevAdapterSet;
        _prevAdapterSet = _adapterSet;

        if (_hasBaseline && sameAdapters && elapsedSeconds > 0.05)
        {
            // Protect against counter reset or adapter reconnect
            if (currentIn >= _prevTotalInBytes)
                deltaIn = currentIn - _prevTotalInBytes;
            if (currentOut >= _prevTotalOutBytes)
                deltaOut = currentOut - _prevTotalOutBytes;

            downBps = deltaIn / elapsedSeconds;
            upBps = deltaOut / elapsedSeconds;

            SessionDownloadBytes += deltaIn;
            SessionUploadBytes += deltaOut;

            RecordHistory(downBps, upBps);
        }
        else
        {
            _hasBaseline = true;
        }

        _prevTotalInBytes = currentIn;
        _prevTotalOutBytes = currentOut;

        if (enablePing)
        {
            TriggerPingIfDue(pingTarget);
        }
        else
        {
            LastPingMs = null;
        }

        return new NetworkSnapshot(
            DownloadBytesPerSec: downBps,
            UploadBytesPerSec: upBps,
            DeltaDownloadBytes: deltaIn,
            DeltaUploadBytes: deltaOut,
            SessionDownloadBytes: SessionDownloadBytes,
            SessionUploadBytes: SessionUploadBytes,
            AdapterName: ActiveAdapterName,
            LocalIpAddress: LocalIpAddress,
            PingMs: LastPingMs,
            DownloadHistory: GetOrderedHistory(_downloadHistory),
            UploadHistory: GetOrderedHistory(_uploadHistory));
    }

    public void ResetSessionUsage()
    {
        SessionDownloadBytes = 0;
        SessionUploadBytes = 0;
    }

    private void RecordHistory(double downBps, double upBps)
    {
        _downloadHistory[_historyIndex] = downBps;
        _uploadHistory[_historyIndex] = upBps;
        _historyIndex = (_historyIndex + 1) % HistoryCapacity;
    }

    private double[] GetOrderedHistory(double[] ring)
    {
        var ordered = new double[HistoryCapacity];
        for (int i = 0; i < HistoryCapacity; i++)
        {
            ordered[i] = ring[(_historyIndex + i) % HistoryCapacity];
        }
        return ordered;
    }

    private void TriggerPingIfDue(string target)
    {
        long nowTick = (Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency);
        if (nowTick - _lastPingTick < 2500)
            return;

        if (Interlocked.CompareExchange(ref _pingInFlight, 1, 0) != 0)
            return;

        _lastPingTick = nowTick;

        _ = Task.Run(async () =>
        {
            try
            {
                using var ping = new Ping();
                PingReply reply = await ping.SendPingAsync(target, 1500).ConfigureAwait(false);
                LastPingMs = reply.Status == IPStatus.Success ? (int)reply.RoundtripTime : null;
            }
            catch
            {
                LastPingMs = null;
            }
            finally
            {
                Interlocked.Exchange(ref _pingInFlight, 0);
            }
        });
    }

    private static (ulong totalIn, ulong totalOut, string adapterName, string localIp) ReadFilteredCounters()
    {
        var ipMap = BuildAdapterIpMap(out var preferredAdapterName, out var preferredIp);

        if (TryReadWithGetIfTable2(ipMap, out ulong inOctets, out ulong outOctets, out string bestName, out string bestIp))
        {
            return (
                inOctets,
                outOctets,
                bestName != "—" ? bestName : preferredAdapterName,
                bestIp != "—" ? bestIp : preferredIp);
        }

        // Fallback to managed NetworkInterface API if GetIfTable2 fails
        return ReadWithManagedApi(preferredAdapterName, preferredIp);
    }

    private static unsafe bool TryReadWithGetIfTable2(
        Dictionary<uint, (string ip, string name)> ipMap,
        out ulong totalIn,
        out ulong totalOut,
        out string bestAdapterName,
        out string bestIp)
    {
        totalIn = 0;
        totalOut = 0;
        bestAdapterName = "—";
        bestIp = "—";

        int result;
        IntPtr tablePtr;
        try
        {
            result = NativeMethods.GetIfTable2(out tablePtr);
        }
        catch
        {
            return false;
        }

        if (result != 0 || tablePtr == IntPtr.Zero)
            return false;

        try
        {
            uint numEntries = (uint)Marshal.ReadInt32(tablePtr, 0);
            // On x64, MIB_IF_TABLE2 has 4 bytes NumEntries + 4 bytes padding before Table[0]
            int tableOffset = IntPtr.Size == 8 ? 8 : 4;
            int rowSize = sizeof(NativeMethods.MIB_IF_ROW2);
            byte* basePtr = (byte*)tablePtr + tableOffset;

            ulong maxActivity = 0;
            bool anyValid = false;
            var ids = new System.Text.StringBuilder();

            for (uint i = 0; i < numEntries; i++)
            {
                var row = (NativeMethods.MIB_IF_ROW2*)(basePtr + (i * rowSize));

                if (row->OperStatus != NativeMethods.IF_OPER_STATUS_UP)
                    continue;

                if (row->Type == NativeMethods.IF_TYPE_SOFTWARE_LOOPBACK ||
                    row->Type == NativeMethods.IF_TYPE_TUNNEL)
                    continue;

                if (row->TunnelType != 0)
                    continue;

                // Skip filter interfaces so traffic is never double-counted
                if (row->IsFilterInterface)
                    continue;

                string desc = row->GetDescription();
                string alias = row->GetAlias();

                if (IsExcludedAdapter(desc, alias))
                    continue;

                // Only include physical hardware adapters or standard Ethernet/Wi-Fi/WWAN links
                bool isSupportedType =
                    row->Type == NativeMethods.IF_TYPE_ETHERNET_CSMACD ||
                    row->Type == NativeMethods.IF_TYPE_IEEE80211 ||
                    row->Type == NativeMethods.IF_TYPE_WWANPP ||
                    row->Type == NativeMethods.IF_TYPE_WWANPP2;

                if (!row->IsHardwareInterface && !isSupportedType)
                    continue;

                totalIn += row->InOctets;
                totalOut += row->OutOctets;
                anyValid = true;
                ids.Append(row->InterfaceIndex).Append(',');

                ulong combined = row->InOctets + row->OutOctets;
                bool hasIp = ipMap.TryGetValue(row->InterfaceIndex, out var ipInfo);

                // Prefer adapters with an active IPv4 address and highest cumulative traffic
                ulong score = hasIp ? combined + (1UL << 50) : combined;
                if (score >= maxActivity)
                {
                    maxActivity = score;
                    bestAdapterName = !string.IsNullOrWhiteSpace(desc) ? desc : alias;
                    bestIp = hasIp ? ipInfo.ip : "—";
                }
            }

            _adapterSet = ids.ToString();
            return anyValid;
        }
        finally
        {
            NativeMethods.FreeMibTable(tablePtr);
        }
    }

    private static (ulong totalIn, ulong totalOut, string adapterName, string localIp) ReadWithManagedApi(
        string preferredName,
        string preferredIp)
    {
        ulong totalIn = 0;
        ulong totalOut = 0;
        string bestName = preferredName;
        string bestIp = preferredIp;
        ulong maxScore = 0;

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                if (IsExcludedAdapter(nic.Description, nic.Name))
                    continue;

                var stats = nic.GetIPStatistics();
                ulong inBytes = (ulong)Math.Max(0, stats.BytesReceived);
                ulong outBytes = (ulong)Math.Max(0, stats.BytesSent);

                totalIn += inBytes;
                totalOut += outBytes;

                string ip = GetIpv4Address(nic);
                ulong score = (ip != "—" ? (1UL << 50) : 0UL) + inBytes + outBytes;
                if (score > maxScore)
                {
                    maxScore = score;
                    bestName = nic.Description;
                    bestIp = ip;
                }
            }
        }
        catch
        {
            // Return zeroed snapshot safely
        }

        return (totalIn, totalOut, bestName, bestIp);
    }

    private static Dictionary<uint, (string ip, string name)> BuildAdapterIpMap(
        out string preferredName,
        out string preferredIp)
    {
        var map = new Dictionary<uint, (string ip, string name)>();
        preferredName = "No Active Network";
        preferredIp = "—";
        long bestSpeed = -1;

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                if (IsExcludedAdapter(nic.Description, nic.Name))
                    continue;

                var props = nic.GetIPProperties();
                var ipv4Props = props.GetIPv4Properties();
                if (ipv4Props is null)
                    continue;

                string ip = GetIpv4Address(nic);
                if (ip != "—")
                {
                    map[(uint)ipv4Props.Index] = (ip, nic.Description);
                    bool hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                    long score = hasGateway ? nic.Speed + 1_000_000_000_000L : nic.Speed;
                    if (score > bestSpeed)
                    {
                        bestSpeed = score;
                        preferredName = nic.Description;
                        preferredIp = ip;
                    }
                }
            }
        }
        catch
        {
            // Ignore transient interface enumeration errors
        }

        return map;
    }

    private static string GetIpv4Address(NetworkInterface nic)
    {
        foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
        {
            if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
            {
                string ip = unicast.Address.ToString();
                if (!ip.StartsWith("169.254.", StringComparison.Ordinal))
                    return ip;
            }
        }
        return "—";
    }

    public static bool IsExcludedAdapter(string? description, string? alias)
    {
        string combined = $"{description} {alias}".ToLowerInvariant();
        foreach (string keyword in ExcludedKeywords)
        {
            if (combined.IndexOf(keyword, StringComparison.Ordinal) >= 0)
                return true;
        }
        return false;
    }
}
