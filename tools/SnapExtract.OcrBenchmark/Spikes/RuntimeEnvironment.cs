using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SnapExtract.OcrBenchmark.Spikes;

internal static class RuntimeEnvironment
{
    public static string CpuName
        => Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string ?? "unknown";

    public static string OsDescription => $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})";

    public static string Runtime => $"{RuntimeInformation.FrameworkDescription}, process {RuntimeInformation.ProcessArchitecture}";

    public static long TotalMemoryBytes => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;

    // Registering a loose MSIX layout (Add-AppxPackage -Register) requires Developer Mode.
    public static bool DeveloperModeEnabled
        => Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock", "AllowDevelopmentWithoutDevLicense", 0) is 1;

    public static void ReportPackagedCase(SpikeReport report)
    {
        if (DeveloperModeEnabled)
        {
            report.Info("Packaged run (MSIX loose layout)", "Developer Mode is on; packaged run not executed by this command");
        }
        else
        {
            report.Blocked("Packaged run (MSIX loose layout)", "Windows Developer Mode is off; Add-AppxPackage -Register needs it. Not substituted.");
        }
    }

    // Package.Current throws when the process has no package identity (unpackaged run).
    public static string PackageIdentity()
    {
        try
        {
            var id = Windows.ApplicationModel.Package.Current.Id;
            return $"{id.Name} {id.Version.Major}.{id.Version.Minor}.{id.Version.Build}.{id.Version.Revision}";
        }
        catch (InvalidOperationException)
        {
            return "none (unpackaged)";
        }
    }

    public static IReadOnlyList<string> LoadedModules(params string[] names)
    {
        using var process = Process.GetCurrentProcess();
        return process.Modules.Cast<ProcessModule>()
            .Where(m => names.Contains(m.ModuleName, StringComparer.OrdinalIgnoreCase))
            .Select(m => $"{m.ModuleName} -> {m.FileName}")
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
