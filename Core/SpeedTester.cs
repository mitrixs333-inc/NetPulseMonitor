using System.Diagnostics;

namespace NetPulseMonitor.Core;

public static class SpeedTester
{
    private const string TestUrl = "https://speed.cloudflare.com/__down?bytes=10000000";

    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static async Task<(bool ok, double bytesPerSec, string error)> RunQuickDownloadTestAsync(CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, TestUrl);
            req.Headers.UserAgent.ParseAdd("NetPulseMonitor/2.0");

            var sw = Stopwatch.StartNew();
            using var resp = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();

            using var stream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
            byte[] buffer = new byte[32768];
            long totalRead = 0;
            int read;

            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
            {
                totalRead += read;
                if (sw.Elapsed.TotalSeconds >= 8.0 && totalRead > 512_000)
                    break;
            }

            sw.Stop();
            double seconds = Math.Max(0.1, sw.Elapsed.TotalSeconds);
            return (true, totalRead / seconds, string.Empty);
        }
        catch (Exception ex)
        {
            return (false, 0, ex.Message);
        }
    }

    public static async Task<double> RunUploadTestAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using var content = new ByteArrayContent(new byte[4_000_000]);
            using var response = await client.PostAsync("https://speed.cloudflare.com/__up", content);
            response.EnsureSuccessStatusCode();
            return 4_000_000 / watch.Elapsed.TotalSeconds;
        }
        catch { return -1; }
    }
}
