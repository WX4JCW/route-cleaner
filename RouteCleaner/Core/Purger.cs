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

                // Re-verify identity right before deleting: many formats reuse a fixed name
                // (KLAXKORD.rte), so the Downloader may have overwritten this path with a
                // brand-new flight since the scan. 2s tolerance covers FAT timestamp granularity.
                var currentModifiedUtc = File.GetLastWriteTimeUtc(fullPath);
                if ((currentModifiedUtc - file.ModifiedUtc).Duration() > TimeSpan.FromSeconds(2))
                {
                    failures.Add(new PurgeFailure(file, "File changed since it was scanned; skipped for safety. Rescan to include it."));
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
    /// SHFileOperationW interop. The native SHFILEOPSTRUCTW uses natural member alignment
    /// on both x86 and x64 (pointer width is the only difference, which IntPtr absorbs),
    /// so a single sequential layout serves both.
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
            var op = new SHFILEOPSTRUCTW
            {
                wFunc = FO_DELETE,
                pFrom = fullPath + "\0",
                fFlags = Flags,
            };
            var result = SHFileOperationW(ref op);
            return (result, op.fAnyOperationsAborted);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCTW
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
        private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);
    }
}
