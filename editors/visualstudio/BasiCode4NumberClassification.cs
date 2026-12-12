using System.ComponentModel.Composition;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// Rider colours numbers distinctly; Visual Studio's built-in number classification is plain
    /// text in most themes, so BASICODE numbers get their own colour.
    /// </summary>
    internal static class BasiCode4Number
    {
        internal const string ClassificationName = "BASICODE Number";
    }

    internal static class BasiCode4NumberClassification
    {
        [Export(typeof(ClassificationTypeDefinition))]
        [Name(BasiCode4Number.ClassificationName)]
        [BaseDefinition("number")]
        internal static ClassificationTypeDefinition Definition = null;
    }

    [Export(typeof(EditorFormatDefinition))]
    [ClassificationType(ClassificationTypeNames = BasiCode4Number.ClassificationName)]
    [Name(BasiCode4Number.ClassificationName)]
    [UserVisible(true)]
    [Order(After = Priority.Default)]
    internal sealed class BasiCode4NumberFormat : ClassificationFormatDefinition
    {
        internal BasiCode4NumberFormat()
        {
            DisplayName = BasiCode4Number.ClassificationName;
            ForegroundColor = Color.FromRgb(0x68, 0x97, 0xBB);
        }
    }
}
