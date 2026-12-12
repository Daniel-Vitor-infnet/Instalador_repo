using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RepoModManager
{
    internal sealed class DownloadProgressInfo
    {
        public int Percent { get; set; }
        public bool Indeterminate { get; set; }
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public double BytesPerSecond { get; set; }
    }

    /// <summary>
    /// Cliente HTTP unificado da v20 (.NET 4.8):
    /// - HttpClient compartilhado (keep-alive + GZip/Deflate + TLS 1.2)
    /// - Timeout real por operacao + CancellationToken
    /// - Retry automatico (ate 3 tentativas) para oscilacoes de Wi-Fi
    /// - Download paralelo controlado (ate 4 conexoes simultaneas)
    /// </summary>
    internal static class HttpDownloadService
    {
        private static readonly HttpClient SharedClient = CreateClient();
        private static readonly int[] RetryDelaysMs = { 500, 1400, 2800 };

        private static HttpClient CreateClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 12);
                ServicePointManager.Expect100Continue = false;
            }
            catch { }

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = true
            };

            var client = new HttpClient(handler, disposeHandler: true)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RepoModManager/" + AppConfig.VersaoApp);
            client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true
            };
            return client;
        }

        public static async Task<string> GetStringAsync(
            string url,
            int timeoutSeconds = 25,
            int maxRetries = 2,
            string userAgentOverride = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            byte[] bytes = await GetBytesAsync(url, timeoutSeconds, maxRetries, userAgentOverride, cancellationToken).ConfigureAwait(false);
            return Encoding.UTF8.GetString(bytes);
        }

        public static async Task<byte[]> GetBytesAsync(
            string url,
            int timeoutSeconds = 35,
            int maxRetries = 3,
            string userAgentOverride = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            Exception lastError = null;
            int attempts = Math.Max(1, maxRetries);

            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, timeoutSeconds)));
                    try
                    {
                        using (var req = BuildGetRequest(url, userAgentOverride))
                        using (var resp = await SharedClient.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                        {
                            resp.EnsureSuccessStatusCode();
                            return await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex) when (attempt < attempts && IsTransientError(ex))
                    {
                        lastError = ex;
                        int delay = RetryDelaysMs[Math.Min(attempt - 1, RetryDelaysMs.Length - 1)];
                        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                        break;
                    }
                }
            }

            throw lastError ?? new IOException("Falha ao baixar: " + url);
        }

        public static async Task DownloadFileAsync(
            string url,
            string destinationPath,
            Action<DownloadProgressInfo> onProgress = null,
            int idleTimeoutSeconds = 45,
            int maxRetries = 3,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            string dir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tempPath = destinationPath + ".dl_tmp";
            Exception lastError = null;
            int attempts = Math.Max(1, maxRetries);

            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (File.Exists(tempPath))
                        GameStorageService.ExcluirArquivoSeguro(tempPath);

                    using (var req = BuildGetRequest(url, null))
                    using (var headersCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                    {
                        headersCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(10, idleTimeoutSeconds)));
                        using (var resp = await SharedClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, headersCts.Token).ConfigureAwait(false))
                        {
                            resp.EnsureSuccessStatusCode();
                            long totalBytes = resp.Content.Headers.ContentLength ?? 0;

                            using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                            {
                                byte[] buffer = new byte[65536];
                                long received = 0;
                                var swTotal = Stopwatch.StartNew();
                                var swReport = Stopwatch.StartNew();

                                while (true)
                                {
                                    cancellationToken.ThrowIfCancellationRequested();
                                    int read;
                                    using (var readCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                                    {
                                        readCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(10, idleTimeoutSeconds)));
                                        read = await ReadWithCancellationAsync(netStream, buffer, 0, buffer.Length, readCts.Token).ConfigureAwait(false);
                                    }

                                    if (read <= 0)
                                        break;

                                    await fs.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                                    received += read;

                                    if (onProgress != null && (swReport.ElapsedMilliseconds >= 160 || (totalBytes > 0 && received >= totalBytes)))
                                    {
                                        swReport.Restart();
                                        double sec = Math.Max(0.1, swTotal.Elapsed.TotalSeconds);
                                        int pct = totalBytes > 0
                                            ? Math.Min(100, (int)Math.Round((received * 100.0) / totalBytes))
                                            : 0;
                                        onProgress(new DownloadProgressInfo
                                        {
                                            Percent = pct,
                                            Indeterminate = totalBytes <= 0,
                                            BytesReceived = received,
                                            TotalBytes = totalBytes,
                                            BytesPerSecond = received / sec
                                        });
                                    }
                                }

                                await fs.FlushAsync(cancellationToken).ConfigureAwait(false);
                            }
                        }
                    }

                    GameStorageService.MoverArquivoSeguro(tempPath, destinationPath);
                    return;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    TryDeleteSilent(tempPath);
                    throw;
                }
                catch (Exception ex) when (attempt < attempts && IsTransientError(ex))
                {
                    lastError = ex;
                    TryDeleteSilent(tempPath);
                    int delay = RetryDelaysMs[Math.Min(attempt - 1, RetryDelaysMs.Length - 1)];
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    TryDeleteSilent(tempPath);
                    break;
                }
            }

            throw lastError ?? new IOException("Falha ao baixar arquivo: " + url);
        }

        public static async Task RunParallelBatchAsync<T>(
            IReadOnlyList<T> items,
            Func<T, CancellationToken, Task> worker,
            int maxConcurrency = 4,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (items == null || items.Count == 0)
                return;

            int limit = Math.Max(1, Math.Min(maxConcurrency, items.Count));
            using (var gate = new SemaphoreSlim(limit, limit))
            {
                var tasks = new List<Task>(items.Count);
                foreach (T item in items)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await gate.WaitAsync(cancellationToken).ConfigureAwait(false);

                    T localItem = item;
                    tasks.Add(Task.Run(async () =>
                    {
                        try
                        {
                            await worker(localItem, cancellationToken).ConfigureAwait(false);
                        }
                        finally
                        {
                            gate.Release();
                        }
                    }, cancellationToken));
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
        }

        private static HttpRequestMessage BuildGetRequest(string url, string userAgentOverride)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(userAgentOverride))
            {
                req.Headers.UserAgent.Clear();
                req.Headers.TryAddWithoutValidation("User-Agent", userAgentOverride);
            }
            return req;
        }

        private static async Task<int> ReadWithCancellationAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken ct)
        {
            var readTask = stream.ReadAsync(buffer, offset, count, ct);
            var cancelTask = Task.Delay(Timeout.Infinite, ct);
            var finished = await Task.WhenAny(readTask, cancelTask).ConfigureAwait(false);
            if (finished == cancelTask)
            {
                ct.ThrowIfCancellationRequested();
            }
            return await readTask.ConfigureAwait(false);
        }

        private static bool IsTransientError(Exception ex)
        {
            if (ex is HttpRequestException || ex is IOException || ex is TimeoutException || ex is TaskCanceledException)
                return true;
            if (ex is WebException)
                return true;
            return false;
        }

        private static void TryDeleteSilent(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }
    }
}
