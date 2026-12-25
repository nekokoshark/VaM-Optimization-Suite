using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Quest3TriggerUI
{
    // Only strings reach the disk worker. One latest file, no history or backups.
    internal sealed class SuiteSceneStore
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, string> pending = new Dictionary<string, string>();
        private bool running;
        internal bool Running { get { lock (gate) return running; } }
        private string error;
        internal static string Key(string value)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
        internal static string FilePath(string root, string scene, string person)
        { return Path.Combine(Path.Combine(root, Key(scene)), Key(person) + ".json"); }
        // Original is an independent immutable file. Atomic rename without overwrite.
        internal static bool WriteOriginal(string path, string text)
        {
            if (File.Exists(path)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = Path.Combine(Path.GetDirectoryName(path), "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) return false;
                File.Move(temp, path);
                return true;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal static bool WriteLatest(string path, string text)
        {
            if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(); }
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        internal void Put(string path, string text)
        {
            lock (gate)
            {
                pending[path] = text;
                if (running) return;
                running = true;
                ThreadPool.QueueUserWorkItem(WritePending);
            }
        }
        private void WritePending(object unused)
        {
            for (;;)
            {
                string path = null, text = null;
                lock (gate)
                {
                    foreach (var pair in pending) { path = pair.Key; text = pair.Value; break; }
                    if (path == null) { running = false; Monitor.PulseAll(gate); return; }
                    pending.Remove(path);
                }
                try { WriteLatest(path, text); }
                catch (Exception e) { lock (gate) error = e.GetType().Name + ": " + e.Message; }
            }
        }
        internal string TakeError() { lock (gate) { string result = error; error = null; return result; } }
        internal void Drain() { lock (gate) while (running) Monitor.Wait(gate); }
    }
}
