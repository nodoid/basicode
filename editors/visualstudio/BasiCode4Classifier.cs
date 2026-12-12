using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Utilities;

namespace BasiCode4.VisualStudio
{
    /// <summary>
    /// Colours BASICODE with the same token categories as the Rider plugin: line numbers, keywords,
    /// built-in functions, variables, numbers, strings, comments, operators and punctuation.
    /// </summary>
    [Export(typeof(IClassifierProvider))]
    [ContentType("text")]
    [ContentType("BASICODE")]
    [Name("BASICODE classifier")]
    internal sealed class BasiCode4ClassifierProvider : IClassifierProvider
    {
        [Import]
        internal IClassificationTypeRegistryService ClassificationRegistry = null;

        public IClassifier GetClassifier(ITextBuffer buffer)
        {
            if (buffer == null)
            {
                return null;
            }

            var isBasicode = buffer.ContentType.IsOfType("BASICODE");
            if (!isBasicode &&
                buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument document) &&
                document != null)
            {
                isBasicode = IsBasicodePath(document.FilePath);
            }

            if (!isBasicode)
            {
                return new BasiCode4Classifier(buffer, null);
            }

            return new BasiCode4Classifier(buffer, ClassificationRegistry);
        }

        internal static bool IsBasicodePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var extension = Path.GetExtension(path);
            return string.Equals(extension, ".bas", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(extension, ".bascode", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(extension, ".bc1", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(extension, ".bc2", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(extension, ".bc3", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class BasiCode4Classifier : IClassifier
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "LET", "PRINT", "INPUT", "GOTO", "GOSUB", "RETURN", "IF", "THEN", "FOR", "TO", "STEP",
            "NEXT", "REM", "END", "STOP", "DIM", "READ", "DATA", "RESTORE", "ON", "DEF", "RUN",
            "AND", "OR", "NOT", "TAB",
        };

        private static readonly HashSet<string> Functions = new HashSet<string>(StringComparer.Ordinal)
        {
            "ABS", "ASC", "ATN", "CHR$", "COS", "EXP", "INT", "LEFT$", "LEN", "LOG", "MID$",
            "RIGHT$", "SGN", "SIN", "SQR", "TAN", "VAL",
        };

        private readonly ITextBuffer _buffer;
        private readonly IClassificationType _lineNumber;
        private readonly IClassificationType _keyword;
        private readonly IClassificationType _function;
        private readonly IClassificationType _identifier;
        private readonly IClassificationType _number;
        private readonly IClassificationType _string;
        private readonly IClassificationType _comment;
        private readonly IClassificationType _operator;

        internal BasiCode4Classifier(ITextBuffer buffer, IClassificationTypeRegistryService registry)
        {
            _buffer = buffer;
            if (registry == null)
            {
                return;
            }

            // Line numbers and comments share the muted grey the Rider plugin gives them.
            _lineNumber = Resolve(registry, "comment");
            _comment = _lineNumber;
            _keyword = Resolve(registry, "keyword");
            _function = Resolve(registry, "keyword");
            _identifier = Resolve(registry, "identifier");
            _number = Resolve(registry, BasiCode4Number.ClassificationName, "number", "literal");
            _string = Resolve(registry, "string", "literal");
            _operator = Resolve(registry, "operator", "identifier");
        }

        private static IClassificationType Resolve(IClassificationTypeRegistryService registry, params string[] names)
        {
            foreach (var name in names)
            {
                var type = registry.GetClassificationType(name);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

#pragma warning disable 67
        public event EventHandler<ClassificationChangedEventArgs> ClassificationChanged;
#pragma warning restore 67

        public IList<ClassificationSpan> GetClassificationSpans(SnapshotSpan span)
        {
            var result = new List<ClassificationSpan>();
            if (_keyword == null || span.Length == 0 && span.Start.Position >= span.Snapshot.Length)
            {
                return result;
            }

            var snapshot = span.Snapshot;
            var first = snapshot.GetLineFromPosition(span.Start.Position);
            var last = snapshot.GetLineFromPosition(span.End.Position);
            for (var number = first.LineNumber; number <= last.LineNumber; number++)
            {
                ClassifyLine(snapshot.GetLineFromLineNumber(number), span, result);
            }

            return result;
        }

        private void ClassifyLine(ITextSnapshotLine line, SnapshotSpan window, List<ClassificationSpan> result)
        {
            var text = line.GetText();
            var index = 0;
            var statementStart = true;

            // The line number is its own muted token.
            while (index < text.Length && text[index] == ' ')
            {
                index++;
            }

            var digits = index;
            while (index < text.Length && IsDigit(text[index]))
            {
                index++;
            }

            if (index > digits)
            {
                Add(result, line, window, digits, index - digits, _lineNumber);
            }

            while (index < text.Length)
            {
                var character = text[index];
                if (character == ' ')
                {
                    index++;
                    continue;
                }

                if (character == '"')
                {
                    var end = text.IndexOf('"', index + 1);
                    var length = (end < 0 ? text.Length : end + 1) - index;
                    Add(result, line, window, index, length, _string);
                    index += length;
                    statementStart = false;
                    continue;
                }

                if (IsDigit(character))
                {
                    var start = index;
                    while (index < text.Length && IsDigit(text[index]))
                    {
                        index++;
                    }

                    if (index < text.Length && text[index] == '.')
                    {
                        index++;
                        while (index < text.Length && IsDigit(text[index]))
                        {
                            index++;
                        }
                    }

                    if (index < text.Length && (text[index] == 'E' || text[index] == 'e'))
                    {
                        var exponent = index + 1;
                        if (exponent < text.Length && (text[exponent] == '+' || text[exponent] == '-'))
                        {
                            exponent++;
                        }

                        if (exponent < text.Length && IsDigit(text[exponent]))
                        {
                            index = exponent;
                            while (index < text.Length && IsDigit(text[index]))
                            {
                                index++;
                            }
                        }
                    }

                    Add(result, line, window, start, index - start, _number);
                    statementStart = false;
                    continue;
                }

                if (char.IsLetter(character))
                {
                    var start = index;
                    while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '$'))
                    {
                        index++;
                    }

                    var word = text.Substring(start, index - start).ToUpperInvariant();
                    if (word == "REM" && statementStart)
                    {
                        // REM takes the rest of the line, exactly like the lexer.
                        Add(result, line, window, start, text.Length - start, _comment);
                        return;
                    }

                    if (Keywords.Contains(word))
                    {
                        Add(result, line, window, start, index - start, _keyword);
                    }
                    else if (Functions.Contains(word))
                    {
                        Add(result, line, window, start, index - start, _function);
                    }
                    else
                    {
                        Add(result, line, window, start, index - start, _identifier);
                    }

                    statementStart = false;
                    continue;
                }

                var symbolLength = 1;
                if (index + 1 < text.Length &&
                    (text.Substring(index, 2) == "<=" || text.Substring(index, 2) == ">=" || text.Substring(index, 2) == "<>"))
                {
                    symbolLength = 2;
                }

                Add(result, line, window, index, symbolLength, _operator);
                statementStart = character == ':';
                index += symbolLength;
            }
        }

        private static bool IsDigit(char character) => character >= '0' && character <= '9';

        private static void Add(
            List<ClassificationSpan> result,
            ITextSnapshotLine line,
            SnapshotSpan window,
            int start,
            int length,
            IClassificationType type)
        {
            if (type == null || length <= 0)
            {
                return;
            }

            var span = new SnapshotSpan(line.Start + start, length);
            if (span.IntersectsWith(window))
            {
                result.Add(new ClassificationSpan(span, type));
            }
        }
    }
}
