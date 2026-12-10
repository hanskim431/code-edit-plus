using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;

namespace CodeEditPlus
{
    /// <summary>
    /// 1) Middle button drag  -> box (column) selection.
    /// 2) Double-click on / right after a bracket -> select the whole bracket block.
    /// </summary>
    internal sealed class SelectMouseProcessor : MouseProcessorBase
    {
        private const double EdgeScrollPixels = 24;

        private readonly IWpfTextView _view;
        private readonly IClassifierAggregatorService _classifierService;
        private IClassifier _classifier;

        private bool _boxDragging;
        private VirtualSnapshotPoint _anchor;
        private DispatcherTimer _edgeScrollTimer;

        public SelectMouseProcessor(IWpfTextView view, IClassifierAggregatorService classifierService)
        {
            _view = view;
            _classifierService = classifierService;
            _view.VisualElement.LostMouseCapture += OnLostMouseCapture;
            _view.Closed += OnViewClosed;
        }

        // ---------------------------------------------------------------- box selection

        public override void PreprocessMouseDown(MouseButtonEventArgs e) => Guard.Run(() => MouseDownCore(e), "MouseDown");

        private void MouseDownCore(MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Middle || _view.IsClosed)
                return;

            var point = PointFromMouse(e.GetPosition(_view.VisualElement));
            if (point == null)
                return;

            _anchor = point.Value;
            _boxDragging = true;

            _view.VisualElement.Focus();
            _view.VisualElement.CaptureMouse();

            _view.Selection.Clear();
            _view.Caret.MoveTo(_anchor);

            _edgeScrollTimer = _edgeScrollTimer ?? CreateEdgeScrollTimer();
            _edgeScrollTimer.Start();

            e.Handled = true;
        }

        public override void PreprocessMouseMove(MouseEventArgs e) => Guard.Run(() => MouseMoveCore(e), "MouseMove");

        private void MouseMoveCore(MouseEventArgs e)
        {
            if (!_boxDragging)
                return;

            UpdateBox(e.GetPosition(_view.VisualElement));
            e.Handled = true;
        }

        public override void PreprocessMouseUp(MouseButtonEventArgs e) => Guard.Run(() => MouseUpCore(e), "MouseUp");

        private void MouseUpCore(MouseButtonEventArgs e)
        {
            if (!_boxDragging || e.ChangedButton != MouseButton.Middle)
                return;

            UpdateBox(e.GetPosition(_view.VisualElement));
            EndBox();
            e.Handled = true;
        }

        private void UpdateBox(Point mouse)
        {
            if (_view.IsClosed)
                return;

            var active = PointFromMouse(mouse);
            if (active == null)
                return;

            var snapshot = _view.TextSnapshot;
            var anchor = _anchor.TranslateTo(snapshot);
            var current = active.Value.TranslateTo(snapshot);

            _view.Caret.MoveTo(current);
            _view.Selection.Mode = TextSelectionMode.Box;
            _view.Selection.Select(anchor, current);
        }

        private void EndBox()
        {
            if (!_boxDragging)
                return;

            _boxDragging = false;
            _edgeScrollTimer?.Stop();

            if (_view.VisualElement.IsMouseCaptured)
                _view.VisualElement.ReleaseMouseCapture();

            if (!_view.IsClosed && _view.Selection.IsEmpty)
                _view.Selection.Mode = TextSelectionMode.Stream;
        }

        private void OnLostMouseCapture(object sender, MouseEventArgs e) => Guard.Run(EndBox, "LostMouseCapture");

        private DispatcherTimer CreateEdgeScrollTimer()
        {
            var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += (s, e) => Guard.Run(EdgeScroll, "EdgeScroll");
            return timer;
        }

        /// <summary>Keep scrolling while the mouse is held outside the view.</summary>
        private void EdgeScroll()
        {
            if (!_boxDragging || _view.IsClosed)
                return;

            var mouse = Mouse.GetPosition(_view.VisualElement);
            bool scrolled = false;

            if (mouse.Y < 0)
            {
                _view.ViewScroller.ScrollViewportVerticallyByLine(ScrollDirection.Up);
                scrolled = true;
            }
            else if (mouse.Y > _view.ViewportHeight)
            {
                _view.ViewScroller.ScrollViewportVerticallyByLine(ScrollDirection.Down);
                scrolled = true;
            }

            if (mouse.X < 0 && _view.ViewportLeft > 0)
            {
                _view.ViewScroller.ScrollViewportHorizontallyByPixels(-EdgeScrollPixels);
                scrolled = true;
            }
            else if (mouse.X > _view.ViewportWidth)
            {
                _view.ViewScroller.ScrollViewportHorizontallyByPixels(EdgeScrollPixels);
                scrolled = true;
            }

            if (scrolled)
                UpdateBox(mouse);
        }

        /// <summary>Mouse position (relative to the view) -> virtual buffer point, clamped to the visible lines.</summary>
        private VirtualSnapshotPoint? PointFromMouse(Point mouse)
        {
            var lines = _view.TextViewLines;
            if (lines == null || lines.Count == 0)
                return null;

            double y = mouse.Y + _view.ViewportTop;
            double x = Math.Max(0, mouse.X) + _view.ViewportLeft;

            ITextViewLine line = lines.GetTextViewLineContainingYCoordinate(y);
            if (line == null)
                line = y < lines.FirstVisibleLine.Top ? lines.FirstVisibleLine : lines.LastVisibleLine;

            return line.GetVirtualBufferPositionFromXCoordinate(x);
        }

        // ---------------------------------------------------------------- bracket block

        public override void PreprocessMouseLeftButtonDown(MouseButtonEventArgs e) => Guard.Run(() => LeftButtonDownCore(e), "DoubleClick");

        private void LeftButtonDownCore(MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2 || _view.IsClosed || Keyboard.Modifiers != ModifierKeys.None)
                return;

            var mouse = e.GetPosition(_view.VisualElement);
            var line = _view.TextViewLines?.GetTextViewLineContainingYCoordinate(mouse.Y + _view.ViewportTop);
            if (line == null)
                return;

            double x = mouse.X + _view.ViewportLeft;
            var snapshot = line.Snapshot;

            // Candidates, in priority order: the char under the mouse, then the chars around the click boundary.
            var underMouse = line.GetBufferPositionFromXCoordinate(x);
            var boundary = line.GetInsertionBufferPositionFromXCoordinate(x);

            int?[] candidates =
            {
                underMouse?.Position,
                boundary.Position > line.Start.Position ? boundary.Position - 1 : (int?)null,
                boundary.Position < line.End.Position ? boundary.Position : (int?)null,
            };

            var filter = new CodeFilter(snapshot, GetClassifier());

            foreach (var candidate in candidates)
            {
                if (candidate == null)
                    continue;

                var block = BraceFinder.FindBlock(snapshot, candidate.Value, filter.IsCode);
                if (block == null)
                    continue;

                // Select only what is between the brackets.
                var outer = block.Value.Span;
                var inner = new SnapshotSpan(outer.Start + 1, outer.End - 1);
                bool clickedClose = block.Value.ClickedClose;

                _view.Selection.Mode = TextSelectionMode.Stream;
                _view.Caret.MoveTo(clickedClose ? inner.Start : inner.End);
                if (inner.IsEmpty)
                    _view.Selection.Clear();
                else
                    _view.Selection.Select(inner, isReversed: clickedClose);
                e.Handled = true;
                return;
            }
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
            Guard.Run(EndBox, "ViewClosed");
            _view.VisualElement.LostMouseCapture -= OnLostMouseCapture;
            _view.Closed -= OnViewClosed;
            (_classifier as IDisposable)?.Dispose();
            _classifier = null;
        }
    }
}
