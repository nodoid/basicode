using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Utilities;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// Defines the BASICODE content type and binds it to the file extensions: .bas/.bascode plus
    /// .bc1/.bc2/.bc3, which are the extensions used by the BASICODE broadcast archive.
    /// </summary>
    internal static class BasiCode4ContentType
    {
        [Export(typeof(ContentTypeDefinition))]
        [Name("BASICODE")]
        [BaseDefinition("code")]
        internal static ContentTypeDefinition Definition = null;

        [Export(typeof(FileExtensionToContentTypeDefinition))]
        [FileExtension(".bas")]
        [ContentType("BASICODE")]
        internal static FileExtensionToContentTypeDefinition BasExtension = null;

        [Export(typeof(FileExtensionToContentTypeDefinition))]
        [FileExtension(".bascode")]
        [ContentType("BASICODE")]
        internal static FileExtensionToContentTypeDefinition BascodeExtension = null;

        [Export(typeof(FileExtensionToContentTypeDefinition))]
        [FileExtension(".bc1")]
        [ContentType("BASICODE")]
        internal static FileExtensionToContentTypeDefinition Bc1Extension = null;

        [Export(typeof(FileExtensionToContentTypeDefinition))]
        [FileExtension(".bc2")]
        [ContentType("BASICODE")]
        internal static FileExtensionToContentTypeDefinition Bc2Extension = null;

        [Export(typeof(FileExtensionToContentTypeDefinition))]
        [FileExtension(".bc3")]
        [ContentType("BASICODE")]
        internal static FileExtensionToContentTypeDefinition Bc3Extension = null;
    }
}
