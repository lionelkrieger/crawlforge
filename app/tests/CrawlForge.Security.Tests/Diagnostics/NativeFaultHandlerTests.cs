using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Security;
using CrawlForge.Security.Diagnostics;
using CrawlForge.Security.Tests.TestInfrastructure;
using Xunit;

namespace CrawlForge.Security.Tests.Diagnostics;

/// <summary>
/// WP-12-14 G15 remainder: the crash handler covers native faults too, not
/// only managed <c>AppDomain.UnhandledException</c>. The vectored handler is
/// installed/removed idempotently and always returns
/// <c>EXCEPTION_CONTINUE_SEARCH</c> so normal fault handling is untouched.
/// </summary>
public sealed class NativeFaultHandlerTests
{
    [WindowsOnlyFact]
    public void InstallNativeFaultHandler_IsIdempotent_AndUninstallRemovesIt()
    {
        using var temp = new TempDirectory();
        var registry = new DiagnosticArtifactRegistry(new DiagnosticsOptions(temp.RootPath));
        var handler = new MinidumpCrashHandler(registry);

        try
        {
            Assert.False(handler.IsNativeFaultHandlerInstalled);

            handler.InstallNativeFaultHandler();
            Assert.True(handler.IsNativeFaultHandlerInstalled);

            handler.InstallNativeFaultHandler();
            Assert.True(handler.IsNativeFaultHandlerInstalled);
        }
        finally
        {
            handler.UninstallNativeFaultHandler();
        }

        Assert.False(handler.IsNativeFaultHandlerInstalled);
        handler.UninstallNativeFaultHandler();
        Assert.False(handler.IsNativeFaultHandlerInstalled);
    }

    [WindowsOnlyFact]
    public async Task VectoredHandler_ContinuesSearch_AndCapturesOneLocalDump()
    {
        using var temp = new TempDirectory();
        var registry = new DiagnosticArtifactRegistry(new DiagnosticsOptions(temp.RootPath));
        var handler = new MinidumpCrashHandler(registry);

        try
        {
            handler.InstallNativeFaultHandler();
            Assert.Equal(0, handler.OnVectoredException(IntPtr.Zero));
            Assert.Equal(0, handler.OnVectoredException(IntPtr.Zero));

            IReadOnlyList<DiagnosticArtifactDto> dumps = await handler.ListArtifactsAsync(DiagnosticArtifactKind.Minidump);
            DiagnosticArtifactDto dto = Assert.Single(dumps);
            Assert.True(File.Exists(dto.FilePath));
            Assert.True(dto.SizeBytes > 0);
        }
        finally
        {
            handler.UninstallNativeFaultHandler();
        }
    }

    [WindowsOnlyFact]
    public void InstallCrashHooks_AlsoInstallsTheNativeFaultHandler()
    {
        using var temp = new TempDirectory();
        var registry = new DiagnosticArtifactRegistry(new DiagnosticsOptions(temp.RootPath));
        var handler = new MinidumpCrashHandler(registry);

        try
        {
            handler.InstallCrashHooks();
            Assert.True(handler.IsCrashHooksInstalled);
            Assert.True(handler.IsNativeFaultHandlerInstalled);
        }
        finally
        {
            handler.UninstallCrashHooks();
        }

        Assert.False(handler.IsCrashHooksInstalled);
        Assert.False(handler.IsNativeFaultHandlerInstalled);
    }
}
