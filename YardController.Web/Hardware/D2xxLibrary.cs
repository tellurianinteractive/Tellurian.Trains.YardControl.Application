using System.Reflection;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]

namespace YardController.Web.Hardware;

/// <summary>
/// The functions used of FTDI's D2XX library, as declared in its <c>ftd2xx.h</c> for macOS.
/// </summary>
internal static partial class D2xxLibrary
{
    private const string Name = "ftd2xx";
    private const string FileName = "libftd2xx.dylib";

    static D2xxLibrary() => NativeLibrary.SetDllImportResolver(typeof(D2xxLibrary).Assembly, Resolve);

    private static nint Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName != Name) return 0;
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "lib", FileName),
            Path.Combine("/usr/local/lib", FileName)
        ];
        // Load, not TryLoad: its exception says why macOS refused a library that is there.
        var installed = candidates.FirstOrDefault(File.Exists);
        return installed is null ? 0 : NativeLibrary.Load(installed);
    }

    [LibraryImport(Name)]
    public static partial uint FT_SetVIDPID(uint vendorId, uint productId);

    [LibraryImport(Name, StringMarshalling = StringMarshalling.Utf8)]
    public static partial uint FT_OpenEx(string argument, uint flags, out nint handle);

    [LibraryImport(Name)]
    public static partial uint FT_Close(nint handle);

    [LibraryImport(Name)]
    public static partial uint FT_Read(nint handle, [Out] byte[] buffer, uint bytesToRead, out uint bytesRead);

    [LibraryImport(Name)]
    public static partial uint FT_Write(nint handle, byte[] buffer, uint bytesToWrite, out uint bytesWritten);

    [LibraryImport(Name)]
    public static partial uint FT_GetQueueStatus(nint handle, out uint bytesWaiting);

    [LibraryImport(Name)]
    public static partial uint FT_SetBaudRate(nint handle, uint baudRate);

    [LibraryImport(Name)]
    public static partial uint FT_SetDataCharacteristics(nint handle, byte wordLength, byte stopBits, byte parity);

    [LibraryImport(Name)]
    public static partial uint FT_SetFlowControl(nint handle, ushort flowControl, byte xOn, byte xOff);

    [LibraryImport(Name)]
    public static partial uint FT_SetTimeouts(nint handle, uint readTimeout, uint writeTimeout);

    [LibraryImport(Name)]
    public static partial uint FT_Purge(nint handle, uint mask);
}
