using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;

namespace CodeEditPlus
{
    internal struct BraceBlock
    {
        public SnapshotSpan Span;
        public bool ClickedClose;
    }

    internal static class BraceFinder
    {
        /// <summary>Stop looking after this many characters, so a huge file never freezes the UI.</summary>
        private const int MaxScan = 2_000_000;

        /// <summary>
        /// If the char at <paramref name="position"/> is a bracket in code, returns the span from it to its
        /// matching bracket, both brackets included.
        /// </summary>
        public static BraceBlock? FindBlock(ITextSnapshot snapshot, int position, Func<int, bool> isCode, int maxScan = MaxScan)
        {
            if (position < 0 || position >= snapshot.Length)
                return null;

            char c = snapshot[position];
            char open, close;
            bool forward;

            switch (c)
            {
                case '{': open = '{'; close = '}'; forward = true; break;
                case '(': open = '('; close = ')'; forward = true; break;
                case '[': open = '['; close = ']'; forward = true; break;
                case '}': open = '{'; close = '}'; forward = false; break;
                case ')': open = '('; close = ')'; forward = false; break;
                case ']': open = '['; close = ']'; forward = false; break;
                default: return null;
            }

            if (!isCode(position))
                return null;

            int depth = 0;
            int step = forward ? 1 : -1;
            int scanned = 0;

            for (int i = position + step; i >= 0 && i < snapshot.Length && scanned < maxScan; i += step, scanned++)
            {
                char ch = snapshot[i];
                if (ch != open && ch != close)
                    continue;
                if (!isCode(i))
                    continue;

                bool towardsMatch = forward ? ch == close : ch == open;
                if (!towardsMatch)
                {
                    depth++;
                    continue;
                }

                if (depth > 0)
                {
                    depth--;
                    continue;
                }

                int start = forward ? position : i;
                int end = (forward ? i : position) + 1;
                return new BraceBlock
                {
                    Span = new SnapshotSpan(snapshot, Span.FromBounds(start, end)),
                    ClickedClose = !forward,
                };
            }

            return null;
        }

        /// <summary>
        /// Finds the nearest bracket pair of any kind that encloses <paramref name="caret"/>
        /// (the caret sits after the opening bracket and at or before the closing one).
        /// </summary>
        public static BraceBlock? FindEnclosing(ITextSnapshot snapshot, int caret, Func<int, bool> isCode, int maxScan)
        {
            int curly = 0, paren = 0, square = 0;
            int scanned = 0;

            for (int i = Math.Min(caret, snapshot.Length) - 1; i >= 0 && scanned < maxScan; i--, scanned++)
            {
                char ch = snapshot[i];
                switch (ch)
                {
                    case '}': case ')': case ']':
                    case '{': case '(': case '[':
                        break;
                    default:
                        continue;
                }

                if (!isCode(i))
                    continue;

                switch (ch)
                {
                    case '}': curly++; continue;
                    case ')': paren++; continue;
                    case ']': square++; continue;
                    case '{': if (curly > 0) { curly--; continue; } break;
                    case '(': if (paren > 0) { paren--; continue; } break;
                    case '[': if (square > 0) { square--; continue; } break;
                }

                // Unmatched opening bracket: it should enclose the caret.
                var block = FindBlock(snapshot, i, isCode, maxScan);
                if (block == null || block.Value.Span.End.Position - 1 < caret)
                    return null;
                return block;
            }

            return null;
        }
    }

    /// <summary>Tells whether a position is real code (not inside a comment or string), one line at a time.</summary>
    internal sealed class CodeFilter
    {
        private readonly ITextSnapshot _snapshot;
        private readonly IClassifier _classifier;
        private readonly Dictionary<int, List<Span>> _excludedByLine = new Dictionary<int, List<Span>>();

        public CodeFilter(ITextSnapshot snapshot, IClassifier classifier)
        {
            _snapshot = snapshot;
            _classifier = classifier;
        }

        public bool IsCode(int position)
        {
            if (_classifier == null)
                return true;

            var line = _snapshot.GetLineFromPosition(position);
            if (!_excludedByLine.TryGetValue(line.LineNumber, out var excluded))
            {
                excluded = new List<Span>();
                try
                {
                    foreach (var cs in _classifier.GetClassificationSpans(line.Extent))
                    {
                        if (IsNonCode(cs.ClassificationType))
                            excluded.Add(cs.Span.TranslateTo(_snapshot, SpanTrackingMode.EdgeExclusive).Span);
                    }
                }
                catch
                {
                    // If a classifier fails, treat the line as plain code.
                }
                _excludedByLine[line.LineNumber] = excluded;
            }

            foreach (var span in excluded)
            {
                if (span.Contains(position))
                    return false;
            }
            return true;
        }

        private static bool IsNonCode(IClassificationType type)
        {
            if (type == null)
                return false;

            string name = type.Classification.ToLowerInvariant();
            if (name.Contains("comment") || name.Contains("string") || name.Contains("char") || name.Contains("excluded"))
                return true;

            foreach (var baseType in type.BaseTypes)
            {
                if (IsNonCode(baseType))
                    return true;
            }
            return false;
        }
    }
}
