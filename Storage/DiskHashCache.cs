using System;
using System.Collections.Generic;
using System.IO;

namespace RepoModManager
{
    /// <summary>
    /// Cache persistente de SHA-1 (Git blob) baseado em (Tamanho + LastWriteTimeUtc.Ticks).
    /// Reduz a verificacao do disco de varios segundos em HD antigo para poucos milissegundos.
    /// </summary>
    internal static class DiskHashCache
    {
        private const int MaxEntries = 4500;
        private static readonly object SyncLock = new object();
        private static Dictionary<string, FileHashCacheEntry> _map;
        private static bool _dirty;

        private static Dictionary<string, FileHashCacheEntry> EnsureLoadedLocked()
        {
            if (_map == null)
            {
                var settings = AppSettingsStore.Load();
                _map = new Dictionary<string, FileHashCacheEntry>(
                    settings.DiskHashCache ?? new Dictionary<string, FileHashCacheEntry>(StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase);
            }
            return _map;
        }

        public static string CalcularGitBlobSha1(string caminhoArquivo)
        {
            if (string.IsNullOrEmpty(caminhoArquivo) || !File.Exists(caminhoArquivo))
                return "";

            string chave;
            long size;
            long ticks;
            try
            {
                chave = Path.GetFullPath(caminhoArquivo);
                var fi = new FileInfo(chave);
                size = fi.Length;
                ticks = fi.LastWriteTimeUtc.Ticks;
            }
            catch
            {
                return GameStorageService.CalcularGitBlobSha1(caminhoArquivo);
            }

            lock (SyncLock)
            {
                var map = EnsureLoadedLocked();
                if (map.TryGetValue(chave, out var entry) &&
                    entry != null &&
                    entry.Size == size &&
                    entry.LastWriteUtcTicks == ticks &&
                    !string.IsNullOrEmpty(entry.GitBlobSha1) &&
                    entry.GitBlobSha1.Length == 40)
                {
                    return entry.GitBlobSha1;
                }
            }

            string shaReal = GameStorageService.CalcularGitBlobSha1(caminhoArquivo);
            if (!string.IsNullOrEmpty(shaReal))
            {
                lock (SyncLock)
                {
                    var map = EnsureLoadedLocked();
                    if (map.Count >= MaxEntries)
                        PruneDeadEntriesLocked(map);

                    map[chave] = new FileHashCacheEntry
                    {
                        Size = size,
                        LastWriteUtcTicks = ticks,
                        GitBlobSha1 = shaReal
                    };
                    _dirty = true;
                }
            }

            return shaReal;
        }

        public static void InvalidarArquivo(string caminhoArquivo)
        {
            if (string.IsNullOrEmpty(caminhoArquivo)) return;
            try
            {
                string chave = Path.GetFullPath(caminhoArquivo);
                lock (SyncLock)
                {
                    if (_map != null && _map.Remove(chave))
                        _dirty = true;
                }
            }
            catch { }
        }

        public static void FlushIfDirty()
        {
            Dictionary<string, FileHashCacheEntry> snapshot = null;
            lock (SyncLock)
            {
                if (!_dirty || _map == null)
                    return;

                if (_map.Count > MaxEntries)
                    PruneDeadEntriesLocked(_map);

                snapshot = new Dictionary<string, FileHashCacheEntry>(_map, StringComparer.OrdinalIgnoreCase);
                _dirty = false;
            }

            try
            {
                AppSettingsStore.Update(s => s.DiskHashCache = snapshot);
            }
            catch { }
        }

        private static void PruneDeadEntriesLocked(Dictionary<string, FileHashCacheEntry> map)
        {
            var remover = new List<string>();
            foreach (string path in map.Keys)
            {
                if (!File.Exists(path))
                    remover.Add(path);
            }
            foreach (string path in remover)
                map.Remove(path);

            if (map.Count > MaxEntries)
                map.Clear();
        }
    }
}
