using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KillerLauncher
{
    /// <summary>
    /// Keeps a portable payload open while its child runs. Files are held for reading with read sharing only,
    /// so the child can load them but nothing can rewrite, delete or rename them, and the folder is held
    /// without delete sharing, so it cannot be renamed and replaced underneath the child.
    /// </summary>
    internal sealed class PortablePayloadHold : IDisposable
    {
        private readonly List<IDisposable> handles = new List<IDisposable>();
        private readonly HashSet<string> held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal void HoldDirectory(string directory)
        {
            // FILE_READ_ATTRIBUTES, sharing read and write but not delete, FILE_FLAG_BACKUP_SEMANTICS to open a folder.
            var handle = CreateFile(Path.GetFullPath(directory), 0x80, 0x1 | 0x2, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            handles.Add(handle);
        }

        /// <summary>Opens <paramref name="path"/> for reading with read sharing only and keeps it open.</summary>
        internal FileStream HoldFile(string path)
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            handles.Add(stream);
            held.Add(Path.GetFullPath(path));
            return stream;
        }

        internal bool Holds(string path) => held.Contains(Path.GetFullPath(path));

        public void Dispose()
        {
            for (int i = handles.Count - 1; i >= 0; i--) handles[i].Dispose();
            handles.Clear();
            held.Clear();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security,
            uint disposition, uint flags, IntPtr template);
    }
}
