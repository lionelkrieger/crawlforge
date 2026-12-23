using System.Diagnostics;
using System.Runtime.InteropServices;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Security;

namespace CrawlForge.Security.Diagnostics;

/// <summary>
/// Native minidump crash handler (FS-CRAWL-001 §2.3/§10.5, acceptance criterion
/// #21): on abnormal backend termination a native diagnostic minidump is
/// written to the local diagnostics directory. Artifacts are local-only,
/// user-viewable and purgeable through the shared
/// <see cref="DiagnosticArtifactRegistry"/>, bounded with oldest-first
/// reclamation, and NEVER transmitted automatically (exclusion row 6).
/// </summary>
/// <remarks>
/// <para>
/// Capture uses the Windows <c>dbghelp!MiniDumpWriteDump</c> API against the
/// current process. On non-Windows platforms capture is not possible and
/// <see cref="CaptureMinidumpAsync"/> returns null (Windows primary, macOS and
/// Linux secondary per spec §13 portability).
/// </para>
/// <para>
/// Two abnormal-termination paths are covered:
/// <list type="bullet">
/// <item>managed — <see cref="AppDomain.UnhandledException"/> captures a dump
/// synchronously before the process dies;</item>
/// <item>native — a vectored exception handler
/// (<c>kernel32!AddVectoredExceptionHandler</c>) captures a dump when a native
/// fault (access violation and friends) is raised, before structured handling.
/// </item>
/// </list>
/// Both are installed by <see cref="InstallCrashHooks"/>; the host composition
/// root wires that at startup.
/// </para>
/// <para>
/// This type contains no network code path of any kind: dumps are written to
/// the local filesystem only, and no transmission API is referenced.
/// </para>
/// </remarks>
public sealed class MinidumpCrashHandler : ICrashDumpHandler
{
    private readonly DiagnosticArtifactRegistry _registry;
    private readonly object _hookGate = new();
    private IntPtr _vectoredHandle;
    private NativeMethods.VectoredExceptionHandler? _vectoredDelegate;
    private int _hooksInstalled;
    private int _nativeCaptureStarted;

    /// <summary>Creates a crash handler storing dumps in the given local registry.</summary>
    /// <param name="registry">Shared local diagnostic artifact registry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is null.</exception>
    public MinidumpCrashHandler(DiagnosticArtifactRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>True while the abnormal-termination capture hooks are installed.</summary>
    public bool IsCrashHooksInstalled
    {
        get
        {
            lock (_hookGate)
            {
                return Volatile.Read(ref _hooksInstalled) != 0;
            }
        }
    }

    /// <summary>True while the native-fault vectored handler is installed.</summary>
    public bool IsNativeFaultHandlerInstalled
    {
        get
        {
            lock (_hookGate)
            {
                return _vectoredHandle != IntPtr.Zero;
            }
        }
    }

    /// <summary>
    /// Installs the abnormal-termination capture hooks (idempotent): the managed
    /// <see cref="AppDomain.UnhandledException"/> hook and, on Windows, the
    /// native vectored exception handler. Neither throws and neither transmits.
    /// </summary>
    public void InstallCrashHooks()
    {
        lock (_hookGate)
        {
            if (_hooksInstalled == 0)
            {
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
                _hooksInstalled = 1;
            }
        }

        InstallNativeFaultHandler();
    }

    /// <summary>Removes the abnormal-termination capture hooks (idempotent).</summary>
    public void UninstallCrashHooks()
    {
        lock (_hookGate)
        {
            if (_hooksInstalled != 0)
            {
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                _hooksInstalled = 0;
            }
        }

        UninstallNativeFaultHandler();
    }

    /// <summary>
    /// Installs the native-fault vectored handler (idempotent, Windows only).
    /// A native fault captures one local dump; the handler always returns
    /// <c>EXCEPTION_CONTINUE_SEARCH</c> so normal fault handling is untouched.
    /// </summary>
    public void InstallNativeFaultHandler()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        lock (_hookGate)
        {
            if (_vectoredHandle != IntPtr.Zero)
            {
                return;
            }

            try
            {
                // The delegate must outlive the native registration: the CLR
                // cannot keep it alive across the unmanaged call boundary.
                var handler = new NativeMethods.VectoredExceptionHandler(OnVectoredException);
                IntPtr handle = NativeMethods.AddVectoredExceptionHandler(1, Marshal.GetFunctionPointerForDelegate(handler));
                if (handle == IntPtr.Zero)
                {
                    return;
                }

                _vectoredDelegate = handler;
                _vectoredHandle = handle;
            }
            catch (DllNotFoundException)
            {
                // No vectored-handler support on this platform.
            }
            catch (EntryPointNotFoundException)
            {
                // No vectored-handler support on this platform.
            }
        }
    }

    /// <summary>Removes the native-fault vectored handler (idempotent).</summary>
    public void UninstallNativeFaultHandler()
    {
        lock (_hookGate)
        {
            IntPtr handle = _vectoredHandle;
            _vectoredHandle = IntPtr.Zero;
            _vectoredDelegate = null;
            if (handle != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.RemoveVectoredExceptionHandler(handle);
                }
                catch (DllNotFoundException)
                {
                    // Already gone with the platform.
                }
                catch (EntryPointNotFoundException)
                {
                    // Already gone with the platform.
                }
            }
        }
    }

    /// <summary>
    /// Abnormal-termination hook target: captures a local minidump synchronously
    /// because the process is dying. Never throws; capture failure is silent so
    /// termination is never masked or delayed by diagnostics.
    /// </summary>
    /// <param name="sender">Event sender (unused; may be null).</param>
    /// <param name="e">Unhandled-exception event arguments.</param>
    public void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        try
        {
            CaptureCore();
        }
        catch (Exception)
        {
            // Diagnostics must never interfere with process termination.
        }
    }

    /// <summary>
    /// Native-fault vectored handler target: captures one local dump for the
    /// fault, then returns <c>EXCEPTION_CONTINUE_SEARCH</c> so the normal fault
    /// path (and any managed hook) still runs. Never throws.
    /// </summary>
    /// <param name="exceptionInfo">Pointer to the native EXCEPTION_POINTERS record.</param>
    /// <returns>Always <c>EXCEPTION_CONTINUE_SEARCH</c>.</returns>
    public int OnVectoredException(IntPtr exceptionInfo)
    {
        // One dump per process: a fault storm must not flood the artifact bound.
        if (Interlocked.Exchange(ref _nativeCaptureStarted, 1) != 0)
        {
            return NativeMethods.ExceptionContinueSearch;
        }

        try
        {
            CaptureCore(exceptionInfo);
        }
        catch (Exception)
        {
            // Diagnostics must never mask or change fault handling.
        }

        return NativeMethods.ExceptionContinueSearch;
    }

    /// <inheritdoc />
    public Task<DiagnosticArtifactDto?> CaptureMinidumpAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CaptureCore());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<DiagnosticArtifactDto>> ListArtifactsAsync(
        DiagnosticArtifactKind? kind,
        CancellationToken cancellationToken = default) =>
        _registry.ListAsync(kind, cancellationToken);

    /// <inheritdoc />
    public Task<int> PurgeArtifactsAsync(
        DiagnosticArtifactKind? kind,
        CancellationToken cancellationToken = default) =>
        _registry.PurgeAsync(kind, cancellationToken);

    private DiagnosticArtifactDto? CaptureCore(IntPtr exceptionInfo = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            // Native minidump capture is a Windows capability (spec §13 portability).
            return null;
        }

        string fileName = FormattableString.Invariant(
            $"minidump-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Path.GetRandomFileName()}.dmp");
        string path = Path.Combine(_registry.MinidumpDirectory, fileName);

        IntPtr exceptionParam = BuildExceptionParam(exceptionInfo);
        try
        {
            Directory.CreateDirectory(_registry.MinidumpDirectory);

            using (Process process = Process.GetCurrentProcess())
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                bool written = NativeMethods.MiniDumpWriteDump(
                    process.Handle,
                    (uint)Environment.ProcessId,
                    file.SafeFileHandle.DangerousGetHandle(),
                    NativeMethods.MiniDumpNormal,
                    exceptionParam,
                    IntPtr.Zero,
                    IntPtr.Zero);

                if (!written)
                {
                    TryDelete(path);
                    return null;
                }
            }

            DiagnosticArtifactDto dto = _registry
                .RegisterAsync(path, DiagnosticArtifactKind.Minidump)
                .GetAwaiter()
                .GetResult();

            // Retention may have reclaimed the fresh dump when bounds are smaller
            // than the artifact; a vanished file means "capture not retained".
            return File.Exists(dto.FilePath) ? dto : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException
            or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            TryDelete(path);
            return null;
        }
        finally
        {
            FreeExceptionParam(exceptionParam);
        }
    }

    /// <summary>
    /// Marshals the optional native exception record into the
    /// MINIDUMP_EXCEPTION_INFORMATION block dbghelp expects. Returns
    /// <see cref="IntPtr.Zero"/> when no record is available.
    /// </summary>
    private static IntPtr BuildExceptionParam(IntPtr exceptionInfo)
    {
        if (exceptionInfo == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr block = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.MinidumpExceptionInformation>());
        Marshal.StructureToPtr(
            new NativeMethods.MinidumpExceptionInformation
            {
                ThreadId = NativeMethods.GetCurrentThreadId(),
                ExceptionPointers = exceptionInfo,
                ClientPointers = 0,
            },
            block,
            fDeleteOld: false);
        return block;
    }

    private static void FreeExceptionParam(IntPtr exceptionParam)
    {
        if (exceptionParam != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(exceptionParam);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of a partial dump.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of a partial dump.
        }
    }
}
