using System.Diagnostics;
using System.Xml.Linq;

namespace ILC;

/// <summary>
/// Determines the version of the .NET runtime shipped with the SDK that 'dotnet' selects for the
/// current directory (which takes 'global.json' into account).
/// </summary>
static class SdkRuntimeVersion
{
    /// <summary>
    /// Returns the runtime version, or 'null' (after printing an error) if it can't be determined.
    /// </summary>
    public static string? Resolve()
    {
        string? sdkVersion = RunDotnet("--version")?.Trim();
        if (string.IsNullOrEmpty(sdkVersion)) {
            Console.Error.WriteLine("wrapper error: could not determine the .NET SDK version via 'dotnet --version'");
            return null;
        }

        string? sdkDir = FindSdkDirectory(sdkVersion);
        if (sdkDir == null) {
            Console.Error.WriteLine($"wrapper error: could not find .NET SDK {sdkVersion} in the output of 'dotnet --list-sdks'");
            return null;
        }

        // Every SDK records the version of the runtime it ships with in this file.
        string propsPath = Path.Combine(sdkDir, "Microsoft.NETCoreSdk.BundledVersions.props");
        if (!File.Exists(propsPath)) {
            Console.Error.WriteLine($"wrapper error: .NET SDK {sdkVersion} has no '{propsPath}'");
            return null;
        }

        string? runtimeVersion = XDocument.Load(propsPath)
            .Descendants()
            .FirstOrDefault(x => x.Name.LocalName == "BundledNETCoreAppPackageVersion")
            ?.Value
            .Trim();

        if (string.IsNullOrEmpty(runtimeVersion)) {
            Console.Error.WriteLine($"wrapper error: '{propsPath}' does not specify a runtime version");
            return null;
        }

        return runtimeVersion;
    }

    // 'dotnet --list-sdks' prints one SDK per line, e.g. "11.0.100 [/usr/local/share/dotnet/sdk]".
    static string? FindSdkDirectory(string sdkVersion)
    {
        string? output = RunDotnet("--list-sdks");
        if (output == null)
            return null;

        foreach (string line in output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
            int bracket = line.IndexOf(" [", StringComparison.Ordinal);
            if (bracket < 0 || !line.EndsWith(']'))
                continue;

            if (line[..bracket] != sdkVersion)
                continue;

            string sdksRoot = line[(bracket + 2)..^1];
            return Path.Combine(sdksRoot, sdkVersion);
        }

        return null;
    }

    static string? RunDotnet(string argument)
    {
        var psi = new ProcessStartInfo("dotnet", argument) {
            WorkingDirectory = Directory.GetCurrentDirectory(),
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process == null)
            return null;

        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0 ? output : null;
    }
}
