using System.Text.RegularExpressions;

namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// A line of a station file that says something: not blank, not a comment, not a section header.
/// </summary>
/// <param name="Number">Counted from 1.</param>
/// <param name="Section">The section it stands in, in upper case; see <see cref="StationSection"/>.</param>
/// <param name="Text">The line without surrounding whitespace.</param>
internal sealed partial record StationLine(int Number, string Section, string Text)
{
    [GeneratedRegex(@"^\[(\w+)\]$")]
    private static partial Regex HeaderPattern();

    public static IEnumerable<StationLine> ReadAll(IReadOnlyList<string> lines)
    {
        var section = StationSection.Name;
        for (var i = 0; i < lines.Count; i++)
        {
            var text = lines[i].Trim();
            if (text.Length == 0 || text.StartsWith('\'')) continue;

            if (section == StationSection.Name)
            {
                yield return new StationLine(i + 1, section, text);
                section = StationSection.None;
            }
            else if (HeaderPattern().Match(text) is { Success: true } header)
            {
                section = header.Groups[1].Value.ToUpperInvariant();
            }
            else
            {
                yield return new StationLine(i + 1, section, text);
            }
        }
    }
}
