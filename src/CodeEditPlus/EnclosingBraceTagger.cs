using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;

namespace CodeEditPlus
{
    internal static class EnclosingBraceFormat
    {
        public const string Name = "MouseSelectPlus/EnclosingBrace";
    }

    /// <summary>Color of the highlight. Editable in Tools > Options > Environment > Fonts and Colors.</summary>
    [Export(typeof(EditorFormatDefinition))]
    [Name(EnclosingBraceFormat.Name)]
    [UserVisible(true)]
    internal sealed class EnclosingBraceFormatDefinition : MarkerFormatDefinition
    {
        public EnclosingBraceFormatDefinition()
        {
            DisplayName = "Code Edit Plus - Enclosing Brackets";
            BackgroundColor = Color.FromArgb(0x50, 0x80, 0x80, 0x80);
            ForegroundColor = Color.FromArgb(0xB0, 0x90, 0x90, 0x90);
            ZOrder = 5;
        }
    }

    [Export(typeof(IViewTaggerProvider))]
    [ContentType("text")]
    [TagType(typeof(TextMarkerTag))]
    [TextViewRole(PredefinedTextViewRoles.Interactive)]
    internal sealed class EnclosingBraceTaggerProvider : IViewTaggerProvider
    {
        [Import]
        internal IClassifierAggregatorService ClassifierAggregatorService { get; set; }

        public ITagger<T> CreateTagger<T>(ITextView textView, ITextBuffer buffer) where T : ITag
        {
            if (textView == null || buffer != textView.TextBuffer)
                return null;

            return textView.Properties.GetOrCreateSingletonProperty(
                () => new EnclosingBraceTagger(textView, ClassifierAggregatorService)) as ITagger<T>;
        }
    }

    /// <summary>Highlights the two brackets of the nearest pair that encloses the caret.</summary>
    internal sealed class EnclosingBraceTagger : ITagger<TextMarkerTag>
    {
        /// <summary>Scan limit per caret move, so huge files stay responsive.</summary>
        private const int MaxScan = 300_000;

        private static readonly TextMarkerTag Tag = new TextMarkerTag(EnclosingBraceFormat.Name);

        private readonly ITextView _view;
        private readonly IClassifierAggregatorService _classifierService;
        private readonly DispatcherTimer _timer;
        private IClassifier _classifier;

        private SnapshotSpan? _open;
        private SnapshotSpan? _close;

        public event EventHandler<SnapshotSpanEventArgs> TagsChanged;

        public EnclosingBraceTagger(ITextView view, IClassifierAggregatorService classifierService)
        {
            _view = view;
            _classifierService = classifierService;

            // Wait a moment after the caret stops, so typing and holding arrow keys stay cheap.
            _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(120) };
            _timer.Tick += (s, e) => { _timer.Stop(); Guard.Run(Update, "BraceHighlight"); };

            _view.Caret.PositionChanged += OnCaretMoved;
            _view.TextBuffer.Changed += OnBufferChanged;
            _view.Closed += OnViewClosed;

            Schedule();
        }

        public IEnumerable<ITagSpan<TextMarkerTag>> GetTags(NormalizedSnapshotSpanCollection spans)
        {
            if (spans.Count == 0 || _open == null || _close == null)
                yield break;

            var snapshot = spans[0].Snapshot;
            foreach (var marker in new[] { _open.Value, _close.Value })
            {
                var span = marker.Snapshot == snapshot ? marker : marker.TranslateTo(snapshot, SpanTrackingMode.EdgeExclusive);
                if (span.IsEmpty || !spans.IntersectsWith(span))
                    continue;
                yield return new TagSpan<TextMarkerTag>(span, Tag);
            }
        }

        private void OnCaretMoved(object sender, CaretPositionChangedEventArgs e) => Guard.Run(Schedule, "CaretMoved");

        private void OnBufferChanged(object sender, TextContentChangedEventArgs e) => Guard.Run(Schedule, "BufferChanged");

        private void Schedule()
        {
            _timer.Stop();
            _timer.Start();
        }

        private void Update()
        {
            if (_view.IsClosed)
                return;

            SnapshotSpan? open = null, close = null;

            var snapshot = _view.TextSnapshot;
            var caret = _view.Caret.Position.BufferPosition;
            if (caret.Snapshot != snapshot)
                caret = caret.TranslateTo(snapshot, PointTrackingMode.Positive);

            var filter = new CodeFilter(snapshot, GetClassifier());
            var block = BraceFinder.FindEnclosing(snapshot, caret.Position, filter.IsCode, MaxScan);
            if (block != null)
            {
                var span = block.Value.Span;
                open = new SnapshotSpan(span.Start, 1);
                close = new SnapshotSpan(span.End - 1, 1);
            }

            if (Same(open, _open) && Same(close, _close))
                return;

            var old = Union(_open, _close);
            _open = open;
            _close = close;
            var now = Union(_open, _close);

            Raise(old, snapshot);
            Raise(now, snapshot);
        }

        private void Raise(SnapshotSpan? span, ITextSnapshot snapshot)
        {
            if (span == null)
                return;
            var s = span.Value.Snapshot == snapshot ? span.Value : span.Value.TranslateTo(snapshot, SpanTrackingMode.EdgeInclusive);
            TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(s));
        }

        private static SnapshotSpan? Union(SnapshotSpan? a, SnapshotSpan? b)
        {
            if (a == null || b == null)
                return a ?? b;
            var bb = b.Value.Snapshot == a.Value.Snapshot ? b.Value : b.Value.TranslateTo(a.Value.Snapshot, SpanTrackingMode.EdgeInclusive);
            return new SnapshotSpan(a.Value.Snapshot, Span.FromBounds(Math.Min(a.Value.Start, bb.Start), Math.Max(a.Value.End, bb.End)));
        }

        private static bool Same(SnapshotSpan? a, SnapshotSpan? b)
        {
            if (a == null || b == null)
                return a == null && b == null;
            return a.Value.Snapshot == b.Value.Snapshot && a.Value.Span == b.Value.Span;
        }

        private IClassifier GetClassifier()
        {
            if (_classifier == null && _classifierService != null)
            {
                try { _classifier = _classifierService.GetClassifier(_view.TextBuffer); }
                catch { /* classification is optional */ }
            }
            return _classifier;
        }

        private void OnViewClosed(object sender, EventArgs e)
        {
            _timer.Stop();
            _view.Caret.PositionChanged -= OnCaretMoved;
            _view.TextBuffer.Changed -= OnBufferChanged;
            _view.Closed -= OnViewClosed;
            (_classifier as IDisposable)?.Dispose();
            _classifier = null;
        }
    }
}
