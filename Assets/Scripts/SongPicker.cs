using System;
using System.Runtime.InteropServices;

internal static class SongPicker
{
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OpenFile
    {
        public int size;
        public IntPtr owner, instance, filter, customFilter;
        public int maxCustom, filterIndex;
        public IntPtr file;
        public int maxFile;
        public IntPtr fileTitle;
        public int maxTitle;
        public string directory, title;
        public int flags;
        public ushort fileOffset, extensionOffset;
        public IntPtr extension, data, hook, template, reserved;
        public int reservedValue, flagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern bool GetOpenFileNameW(ref OpenFile dialog);
    [DllImport("comdlg32.dll")] static extern int CommDlgExtendedError();
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
#endif

    internal static string Choose()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        var dialog = new OpenFile {
            size = Marshal.SizeOf<OpenFile>(), owner = GetActiveWindow(),
            title = "Import Song", maxFile = 32768, filterIndex = 1,
            // Explorer dialog, existing file and path, preserve Unity's working directory.
            flags = 0x80000 | 0x1000 | 0x800 | 0x8 | 0x4
        };
        try
        {
            dialog.filter = Marshal.StringToHGlobalUni("Audio files (*.mp3;*.wav;*.ogg)\0*.mp3;*.wav;*.ogg\0All files\0*.*\0\0");
            dialog.file = Marshal.AllocHGlobal(dialog.maxFile * 2);
            Marshal.WriteInt16(dialog.file, 0);
            if (GetOpenFileNameW(ref dialog)) return Marshal.PtrToStringUni(dialog.file);
            if (CommDlgExtendedError() != 0) throw new InvalidOperationException("Windows could not open the file picker.");
            return null;
        }
        finally
        {
            Marshal.FreeHGlobal(dialog.file);
            Marshal.FreeHGlobal(dialog.filter);
        }
#else
        throw new PlatformNotSupportedException("Import is available in the Windows player.");
#endif
    }
}
