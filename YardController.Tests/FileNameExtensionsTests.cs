using YardController.Web.Services;

namespace YardController.Tests;

[TestClass]
public class FileNameExtensionsTests
{
    [TestMethod]
    [DataRow("\u00D6xnered.txt", "O\u0308xnered.txt", true, DisplayName = "One character against letter and accent")]
    [DataRow("O\u0308xnered.txt", "\u00D6xnered.txt", true, DisplayName = "Letter and accent against one character")]
    [DataRow("Rotebro.txt", "rotebro.TXT", true, DisplayName = "Case does not matter")]
    [DataRow("\u00D6xnered.txt", "Oxnered.txt", false, DisplayName = "A missing accent is another name")]
    [DataRow("Rotebro.txt", "Steinsnes.txt", false, DisplayName = "Another file")]
    [DataRow("Rotebro.txt", null, false, DisplayName = "No name")]
    public void IsSameFileNameAs_ComparesTheNameAndNotItsSpelling(string name, string? other, bool expected) =>
        Assert.AreEqual(expected, name.IsSameFileNameAs(other));

    [TestMethod]
    [DataRow("\u00D6xnered.txt", "O\u0308xnered.txt", DisplayName = "File moved from a Mac")]
    [DataRow("O\u0308xnered.txt", "\u00D6xnered.txt", DisplayName = "Settings moved from a Mac")]
    public void AsSpelledAmong_FindsTheFileUnderItsOtherSpelling(string configured, string onDisk)
    {
        var expected = Path.Combine("Data", onDisk);
        string[] existing = [Path.Combine("Data", "Rotebro.txt"), expected];

        Assert.AreEqual(expected, Path.Combine("Data", configured).AsSpelledAmong(existing), StringComparer.Ordinal);
    }

    [TestMethod]
    public void AsSpelledAmong_KeepsThePathOfAMissingFile()
    {
        var configured = Path.Combine("Data", "\u00D6xnered.txt");

        Assert.AreEqual(configured, configured.AsSpelledAmong([Path.Combine("Data", "Oxnered.txt")]), StringComparer.Ordinal);
    }
}
