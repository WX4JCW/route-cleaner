using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace RouteCleaner.Core;

/// <summary>
/// Sends files to the Windows Recycle Bin via SHFileOperation with
/// FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI, so no shell
/// dialog can ever appear. Continues past failures; never throws.
/// </summary>
public sealed class Purger
{
    /// <summary>
    /// Recycles each file individually so one failure cannot abort the rest.
    /// Every failure becomes a <see cref="PurgeFailure"/> entry.
    /// </summary>
    public PurgeOutcome Recycle(IEnumerable<ScannedFile> files)
    {
        var recycled = new List<ScannedFile>();
        var failures = new List<PurgeFailure>();

        foreach (var file in files ?? Array.Empty<ScannedFile>())
        {
            if (file is null)
                continue;

            try
            {
                var fullPath = Path.GetFullPath(file.FullPath);
                if (!File.Exists(fullPath))
                {
                    failures.Add(new PurgeFailure(file, "File no longer exists."));
                    continue;
                }

                var (result, aborted) = NativeMethods.RecycleSilently(fullPath);
                if (result == 0 && !aborted)
                    recycled.Add(file);
                else if (aborted)
                    failures.Add(new PurgeFailure(file, "The shell aborted the recycle operation."));
                else
                    failures.Add(new PurgeFailure(file, DescribeShellError(result)));
            }
            catch (Exception ex)
            {
                failures.Add(new PurgeFailure(file, ex.Message));
            }
        }

        return new PurgeOutcome(recycled, failures);
    }

    private static string DescribeShellError(int code) => code switch
    {
        0x71 => "Source and destination are the same file (DE_SAMEFILE).",
        0x74 => "The path is a root directory (DE_ROOTDIR).",
        0x76 => "Security settings denied access (DE_ACCESSDENIEDSRC).",
        0x78 => "Access denied (DE_ACCESSDENIEDDEST).",
        0x7C => "The path is invalid (DE_INVALIDFILES).",
        0x81 => "The file is too large for the Recycle Bin (DE_FILE_TOO_LARGE).",
        0xB7 => "Path too long (DE_ERROR_MAX).",
        0x402 => "Unknown or removable-drive path; cannot recycle.",
        _ => $"SHFileOperation failed with code 0x{code:X}.",
    };

    /// <summary>
    /// SHFileOperationW interop. The native SHFILEOPSTRUCTW is packed(1) on x86 but uses
    /// natural alignment on x64, so both layouts are declared and chosen at runtime.
    /// </summary>
    private static class NativeMethods
    {
        private const uint FO_DELETE = 0x0003;

        private const ushort FOF_SILENT = 0x0004;         // No progress UI.
        private const ushort FOF_NOCONFIRMATION = 0x0010; // No "are you sure" prompts.
        private const ushort FOF_ALLOWUNDO = 0x0040;      // Recycle Bin instead of hard delete.
        private const ushort FOF_NOERRORUI = 0x0400;      // Errors return codes, never dialogs.

        private const ushort Flags = FOF_SILENT | FOF_NOCONFIRMATION | FOF_ALLOWUNDO | FOF_NOERRORUI;

        internal static (int Result, bool Aborted) RecycleSilently(string fullPath)
        {
            // pFrom must be double-null-terminated; the marshaler appends the second null.
            var from = fullPath + "\0";

            if (Environment.Is64BitProcess)
            {
                var op = new SHFILEOPSTRUCTW64
                {
                    wFunc = FO_DELETE,
                    pFrom = from,
                    fFlags = Flags,
                };
                var result = SHFileOperationW(ref op);
                return (result, op.fAnyOperationsAborted);
            }
            else
            {
                var op = new SHFILEOPSTRUCTW32
                {
                    wFunc = FO_DELETE,
                    pFrom = from,
                    fFlags = Flags,
                };
                var result = SHFileOperationW(ref op);
                return (result, op.fAnyOperationsAborted);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCTW64
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        private struct SHFILEOPSTRUCTW32
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
        private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW64 lpFileOp);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
        private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW32 lpFileOp);
    }
}
