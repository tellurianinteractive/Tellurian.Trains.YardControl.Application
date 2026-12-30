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

    extension(string filePath)
    {
        /// <summary>
        /// The path as the file's name is spelled on disk. Windows and Linux open a file only by the
        /// spelling it was saved with, and a file moved from a Mac may arrive with its accents
        /// spelled as separate characters.
        /// </summary>
        public string AsSpelledOnDisk()
        {
            if (File.Exists(filePath)) return filePath;
            var directory = Path.GetDirectoryName(filePath);
            return Directory.Exists(directory) ? filePath.AsSpelledAmong(Directory.EnumerateFiles(directory)) : filePath;
        }

        internal string AsSpelledAmong(IEnumerable<string> existingPaths)
        {
            var fileName = Path.GetFileName(filePath);
            return existingPaths.FirstOrDefault(path => fileName.IsSameFileNameAs(Path.GetFileName(path))) ?? filePath;
        }
    }
}
