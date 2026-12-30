using System.Text;

namespace YardController.Tests;

/// <summary>The station files the application ships with, read without anything being made of a byte order mark.</summary>
internal static class StationFiles
{
    public static byte[] ReadBytes(string fileName) => File.ReadAllBytes(Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "YardController.Web", "Data", fileName)));

    public static string Read(string fileName) => Encoding.UTF8.GetString(ReadBytes(fileName));
}
