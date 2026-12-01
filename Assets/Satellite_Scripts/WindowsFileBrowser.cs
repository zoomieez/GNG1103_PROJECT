using System;
using System.Text;
using System.Runtime.InteropServices;

public static class WindowsFileBrowser
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private class OpenFileName
    {
        public int structSize;
        public IntPtr owner;
        public IntPtr instance;
        public string filter;
        public string customFilter;
        public int maxCustomFilter;
        public int filterIndex;
        public IntPtr file;
        public int maxFile;
        public IntPtr fileTitle;
        public int maxFileTitle;
        public string initialDir;
        public string title;
        public int flags;
        public short fileOffset;
        public short fileExtension;
        public string defaultExtension;
        public IntPtr customData;
        public IntPtr hook;
        public string templateName;
        public IntPtr reserved;
        public int reservedInt;
        public int flagsEx;
    }

    [DllImport("comdlg32.dll",
        CharSet = CharSet.Unicode,
        EntryPoint = "GetOpenFileNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileName(
        [In, Out] OpenFileName data
    );

    [DllImport("comdlg32.dll")]
    private static extern int CommDlgExtendedError();

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

#endif

    public static string Browse(string initialDirectory)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

        const int capacity = 32768;

        IntPtr buffer =
            Marshal.AllocHGlobal(capacity * 2);

        try
        {
            Marshal.Copy(
                new byte[capacity * 2],
                0,
                buffer,
                capacity * 2
            );

            OpenFileName data = new OpenFileName();

            data.structSize =
                Marshal.SizeOf(typeof(OpenFileName));

            data.owner = GetActiveWindow();

            data.filter =
                "NDJSON Mission Files\0*.ndjson\0\0";

            data.filterIndex = 1;
            data.file = buffer;
            data.maxFile = capacity;

            data.initialDir = initialDirectory;
            data.title = "Select Mission Telemetry File";
            data.defaultExtension = "ndjson";

            data.flags =
                0x00080000 | // Explorer
                0x00001000 | // File must exist
                0x00000800 | // Path must exist
                0x00000008;  // Preserve working directory

            if (GetOpenFileName(data))
            {
                return Marshal.PtrToStringUni(buffer);
            }

            int error = CommDlgExtendedError();

            if (error != 0)
            {
                throw new Exception(
                    "Windows file browser error: " + error
                );
            }

            return null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

#else

        return null;

#endif
    }
}