using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Web.Script.Serialization;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// Breakpoints owned by the extension, keyed by absolute file path and 1-based line number.
    /// They are persisted per user so they survive restarts, like native Visual Studio breakpoints.
    /// </summary>
    internal static class BreakpointStore
    {
        private static readonly object Sync = new object();
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();
        private static readonly Dictionary<string, SortedSet<int>> Files = Load();

        public static event EventHandler Changed;

        public static string DefaultPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BasiCode4", "breakpoints.json");

        public static IReadOnlyList<int> GetLines(string path)
        {
            var key = Normalize(path);
            lock (Sync)
            {
                SortedSet<int> lines;
                return Files.TryGetValue(key, out lines) ? lines.ToArray() : Array.Empty<int>();
            }
        }

        public static bool Toggle(string path, int line)
        {
            var key = Normalize(path);
            if (key == null || line < 1)
            {
                return false;
            }

            bool enabled;
            lock (Sync)
            {
                SortedSet<int> lines;
                if (!Files.TryGetValue(key, out lines))
                {
                    lines = new SortedSet<int>();
                    Files[key] = lines;
                }

                if (!lines.Add(line))
                {
                    lines.Remove(line);
                    enabled = false;
                    if (lines.Count == 0)
                    {
                        Files.Remove(key);
                    }
                }
                else
                {
                    enabled = true;
                }

                Save();
            }

            Changed?.Invoke(null, EventArgs.Empty);
            return enabled;
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                return Path.GetFullPath(path).ToUpperInvariant();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Dictionary<string, SortedSet<int>> Load()
        {
            var result = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
            try
            {
                var file = DefaultPath;
                if (!File.Exists(file))
                {
                    return result;
                }

                var stored = Serializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(file));
                if (stored == null)
                {
                    return result;
                }

                foreach (var pair in stored)
                {
                    if (pair.Value != null && pair.Value.Length > 0)
                    {
                        result[pair.Key] = new SortedSet<int>(pair.Value);
                    }
                }
            }
            catch (Exception)
            {
                // A damaged or unreadable breakpoint file must not break the editor.
            }

            return result;
        }

        private static void Save()
        {
            try
            {
                var file = DefaultPath;
                var directory = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var stored = Files.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
                File.WriteAllText(file, Serializer.Serialize(stored));
            }
            catch (Exception)
            {
                // Persistence is best effort.
            }
        }
    }

    /// <summary>Tag that marks a breakpoint line; rendered by the glyph factory.</summary>
    internal sealed class BreakpointTag : IGlyphTag
    {
    }

    [Export(typeof(ITaggerProvider))]
    [ContentType("text")]
    [TagType(typeof(BreakpointTag))]
    internal sealed class BreakpointTaggerProvider : ITaggerProvider
    {
        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag
        {
            ITextDocument document;
            if (!buffer.Properties.TryGetProperty(typeof(ITextDocument), out document) ||
                document == null ||
                string.IsNullOrEmpty(document.FilePath))
            {
                return null;
            }

            return buffer.Properties.GetOrCreateSingletonProperty(
                () => new BreakpointTagger(buffer, document.FilePath)) as ITagger<T>;
        }
    }

    internal sealed class BreakpointTagger : ITagger<BreakpointTag>
    {
        private readonly ITextBuffer _buffer;
        private readonly string _path;

        public BreakpointTagger(ITextBuffer buffer, string path)
        {
            _buffer = buffer;
            _path = path;
            BreakpointStore.Changed += OnBreakpointsChanged;
        }

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public IEnumerable<ITagSpan<BreakpointTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            if (spans.Count == 0)
            {
                yield break;
            }

            var snapshot = spans[0].Snapshot;
            foreach (var line in BreakpointStore.GetLines(_path))
            {
                if (line < 1 || line > snapshot.LineCount)
                {
                    continue;
                }

                var extent = snapshot.GetLineFromLineNumber(line - 1).Extent;
                yield return new TagSpan<BreakpointTag>(extent, new BreakpointTag());
            }
        }

        private void OnBreakpointsChanged(object sender, EventArgs e)
        {
            var snapshot = _buffer.CurrentSnapshot;
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(snapshot, 0, snapshot.Length)));
        }
    }

    [Export(typeof(IGlyphFactoryProvider))]
    [Name("BasiCode4BreakpointGlyph")]
    [Order(After = "VsTextMarker")]
    [ContentType("text")]
    [TagType(typeof(BreakpointTag))]
    internal sealed class BreakpointGlyphFactoryProvider : IGlyphFactoryProvider
    {
        public IGlyphFactory GetGlyphFactory(IWpfTextView view, IWpfTextViewMargin margin)
        {
            return new BreakpointGlyphFactory();
        }
    }

    internal sealed class BreakpointGlyphFactory : IGlyphFactory
    {
        public UIElement GenerateGlyph(IWpfTextViewLine line, IGlyphTag tag)
        {
            return new System.Windows.Shapes.Ellipse
            {
                Fill = new SolidColorBrush(Color.FromRgb(0xE5, 0x14, 0x00)),
                Width = 9,
                Height = 9,
                Margin = new Thickness(1, 0, 1, 0),
            };
        }
    }
}
