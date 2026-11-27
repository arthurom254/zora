using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// One-time move of a token that older builds left in plain files (log.txt, start.log) into the secure
    /// store. After the token has been written AND read back from the secure store, the leftover copies are
    /// wiped so the secret no longer sits on disk.
    /// </summary>
    public static class LegacyTokenMigrator
    {
        // log.txt wins over start.log when both exist.
        private static readonly string[] FileNames = { "log.txt", "start.log" };

        /// <summary>Directory the old builds used: %LocalAppData%\..\LocalLow\atom\slingtone.</summary>
        public static string LegacyDirectory => AuthPaths.Directory;

        public static IEnumerable<string> CandidateFiles()
        {
            var directories = new List<string> { LegacyDirectory };
            AddIfNew(directories, Application.persistentDataPath);
            AddIfNew(directories, Path.GetDirectoryName(Application.dataPath)); // next to the game executable

            foreach (string name in FileNames)
                foreach (string dir in directories)
                    yield return Path.Combine(dir, name);
        }

        /// <summary>
        /// Looks for a token in the legacy files, saves it into <paramref name="store"/>, verifies it, and (only for a
        /// secure store) scrubs the old copies. Returns false when no legacy token exists or saving failed.
        /// </summary>
        public static bool TryMigrate(ITokenStore store, out string token)
        {
            token = null;
            var sources = new List<LegacySource>();

            foreach (string path in CandidateFiles())
            {
                if (!TryRead(path, out string text)) continue;
                if (!TokenExtractor.TryExtractLatest(text, out string found, out bool wholeFile)) continue;

                sources.Add(new LegacySource { Path = path, Text = text, WholeFile = wholeFile });
                if (token == null) token = found; // first hit = highest priority file
            }

            if (token == null) return false;

            try
            {
                store.Save(token);
                if (!store.TryLoad(out string readBack) || readBack != token)
                    throw new IOException("token read back from the store does not match what was written");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Auth] Could not move the token into {store.Description}: {e.Message}. Legacy files were left untouched.");
                token = null;
                return false;
            }

            Debug.Log($"[Auth] Token moved from {sources[0].Path} into {store.Description}.");

            if (store.IsSecure)
                foreach (LegacySource source in sources)
                    Scrub(source);

            return true;
        }

        private struct LegacySource
        {
            public string Path;
            public string Text;
            public bool WholeFile;
        }

        private static void AddIfNew(List<string> list, string dir)
        {
            if (!string.IsNullOrEmpty(dir) && !list.Contains(dir)) list.Add(dir);
        }

        private static bool TryRead(string path, out string text)
        {
            text = null;
            try
            {
                if (!File.Exists(path)) return false;
                // Other processes may still hold a log open, so read without demanding exclusive access.
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    text = reader.ReadToEnd();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Auth] Could not read {path}: {e.Message}");
                return false;
            }
        }

        private static void Scrub(LegacySource source)
        {
            try
            {
                if (source.WholeFile)
                {
                    // Token-only file: overwrite, then delete.
                    File.WriteAllBytes(source.Path, new byte[Math.Max(1, Encoding.UTF8.GetByteCount(source.Text))]);
                    File.Delete(source.Path);
                    Debug.Log($"[Auth] Deleted legacy token file {source.Path}");
                }
                else
                {
                    // A real log: keep the lines, blank out the secret.
                    File.WriteAllText(source.Path, TokenExtractor.Redact(source.Text));
                    Debug.Log($"[Auth] Redacted token in {source.Path}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Auth] Token was stored securely but {source.Path} could not be cleaned up: {e.Message}");
            }
        }
    }
}
