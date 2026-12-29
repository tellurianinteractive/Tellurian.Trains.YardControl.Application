using System.Text;

namespace YardController.Web.Services;

public static class FileNameExtensions
{
    extension(string? fileName)
    {
        /// <summary>
        /// Whether two names mean the same file. An accented letter can be spelled as one character
        /// or as a letter followed by its accent, and macOS opens a file by either spelling while
        /// reporting the one it was saved with. A station named Öxnered may therefore be configured
        /// with one and reported with the other.
        /// </summary>
        public bool IsSameFileNameAs(string? other) =>
            string.Equals(fileName?.Normalize(NormalizationForm.FormC), other?.Normalize(NormalizationForm.FormC), StringComparison.OrdinalIgnoreCase);
    }
}
