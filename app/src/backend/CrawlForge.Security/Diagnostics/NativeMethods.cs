using System.Runtime.InteropServices;

namespace CrawlForge.Security.Diagnostics;

/// <summary>
/// Native Windows crash-dump interop (dbghelp + kernel32). Local capture only
/// — the dump is written to the local diagnostics directory and never
/// transmitted (FS-CRAWL-001 §10.5, exclusion row 6).
/// </summary>
internal static class NativeMethods
{
    /// <summary>MiniDumpNormal: standard minidump with thread stacks and module list.</summary>
    internal const uint MiniDumpNormal = 0;

    /// <summary>EXCEPTION_CONTINUE_SEARCH: hand the fault back to normal handling.</summary>
    internal const int ExceptionContinueSearch = 0;

    /// <summary>
    /// Writes a minidump of the given process to an open file handle.
    /// Windows-only; callers must guard with <see cref="OperatingSystem.IsWindows"/>.
    /// </summary>
    /// <param name="hProcess">Handle of the process to capture.</param>
    /// <param name="processId">Identifier of the process to capture.</param>
    /// <param name="hFile">Open writable file handle receiving the dump.</param>
    /// <param name="dumpType">MINIDUMP_TYPE flags (MiniDumpNormal).</param>
    /// <param name="exceptionParam">
    /// Optional <see cref="MinidumpExceptionInformation"/> pointer, or
    /// <see cref="IntPtr.Zero"/> when no exception record is available.
    /// </param>
    /// <param name="userStreamParam">Optional user stream (unused).</param>
    /// <param name="callbackParam">Optional callback (unused).</param>
    /// <returns>True when the dump was written successfully.</returns>
    [DllImport("dbghelp.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool MiniDumpWriteDump(
        IntPtr hProcess,
        uint processId,
        IntPtr hFile,
        uint dumpType,
        IntPtr exceptionParam,
        IntPtr userStreamParam,
        IntPtr callbackParam);

    /// <summary>
    /// Registers a vectored exception handler (kernel32). Unlike
    /// <c>SetUnhandledExceptionFilter</c>, vectored handlers run for native
    /// faults (access violations and friends) before structured handling, which
    /// is what makes a native-fault minidump possible.
    /// </summary>
    /// <param name="first">True to invoke this handler first.</param>
    /// <param name="handler">Pointer to the handler delegate.</param>
    /// <returns>An opaque handle, or <see cref="IntPtr.Zero"/> on failure.</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr AddVectoredExceptionHandler(uint first, IntPtr handler);

    /// <summary>Removes a vectored exception handler (kernel32).</summary>
    /// <param name="handle">Handle returned by <see cref="AddVectoredExceptionHandler"/>.</param>
    /// <returns>Non-zero on success.</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RemoveVectoredExceptionHandler(IntPtr handle);

    /// <summary>Current thread identifier (kernel32).</summary>
    /// <returns>The thread identifier.</returns>
    [DllImport("kernel32.dll")]
    internal static extern uint GetCurrentThreadId();

    /// <summary>Vectored exception handler callback shape.</summary>
    /// <param name="exceptionInfo">Pointer to the native EXCEPTION_POINTERS record.</param>
    /// <returns><see cref="ExceptionContinueSearch"/> to keep normal handling.</returns>
    internal delegate int VectoredExceptionHandler(IntPtr exceptionInfo);

    /// <summary>
    /// MINIDUMP_EXCEPTION_INFORMATION (dbghelp): attaches the faulting thread
    /// and exception record to the dump so the native fault is diagnosable.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MinidumpExceptionInformation
    {
        /// <summary>Identifier of the thread that raised the fault.</summary>
        public uint ThreadId;

        /// <summary>Pointer to the native EXCEPTION_POINTERS record.</summary>
        public IntPtr ExceptionPointers;

        /// <summary>False: the exception pointers belong to the current process.</summary>
        public int ClientPointers;
    }
}
