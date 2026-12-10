using System;
using System.ComponentModel.Composition;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace CodeEditPlus
{
    /// <summary>
    /// Shift+Alt+Up / Shift+Alt+Down copy the current line (or the selected lines) up / down,
    /// like VS Code. In VS those keys run Edit.LineUpExtendColumn / Edit.LineDownExtendColumn,
    /// so this filter takes over those two commands.
    /// </summary>
    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("text")]
    [TextViewRole(PredefinedTextViewRoles.Editable)]
    internal sealed class CopyLineCommandFilterProvider : IVsTextViewCreationListener
    {
        [Import]
        internal IVsEditorAdaptersFactoryService AdapterService { get; set; }

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            var view = AdapterService.GetWpfTextView(textViewAdapter);
            if (view == null)
                return;

            var filter = new CopyLineCommandFilter(view);
            if (ErrorHandler.Succeeded(textViewAdapter.AddCommandFilter(filter, out var next)))
                filter.Next = next;
        }
    }

    internal sealed class CopyLineCommandFilter : IOleCommandTarget
    {
        private static readonly Guid Std2K = VSConstants.VSStd2K;
        private const uint CopyUp = (uint)VSConstants.VSStd2KCmdID.UP_EXT_COL;
        private const uint CopyDown = (uint)VSConstants.VSStd2KCmdID.DOWN_EXT_COL;

        private readonly IWpfTextView _view;

        public IOleCommandTarget Next { get; set; }

        public CopyLineCommandFilter(IWpfTextView view)
        {
            _view = view;
        }

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
            if (pguidCmdGroup == Std2K && cCmds == 1 && (prgCmds[0].cmdID == CopyUp || prgCmds[0].cmdID == CopyDown))
            {
                prgCmds[0].cmdf = (uint)(OLECMDF.OLECMDF_SUPPORTED | OLECMDF.OLECMDF_ENABLED);
                return VSConstants.S_OK;
            }
            return Next?.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText) ?? (int)Constants.OLECMDERR_E_NOTSUPPORTED;
        }

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
            if (pguidCmdGroup == Std2K && (nCmdID == CopyUp || nCmdID == CopyDown))
            {
                bool done = false;
                Guard.Run(() => done = TryCopyLines(down: nCmdID == CopyDown), "CopyLines");
                if (done)
                    return VSConstants.S_OK;
            }
            return Next?.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut) ?? (int)Constants.OLECMDERR_E_NOTSUPPORTED;
        }

        private bool TryCopyLines(bool down)
        {
            if (_view.IsClosed)
                return false;

            var buffer = _view.TextBuffer;
            var snapshot = _view.TextSnapshot;
            var selection = _view.Selection;

            var anchor = selection.IsEmpty ? _view.Caret.Position.VirtualBufferPosition : selection.AnchorPoint;
            var active = selection.IsEmpty ? _view.Caret.Position.VirtualBufferPosition : selection.ActivePoint;
            anchor = anchor.TranslateTo(snapshot);
            active = active.TranslateTo(snapshot);

            var first = anchor.Position < active.Position ? anchor.Position : active.Position;
            var last = anchor.Position < active.Position ? active.Position : anchor.Position;

            var startLine = first.GetContainingLine();
            var endLine = last.GetContainingLine();

            // A selection that ends at the very start of a line does not include that line (VS Code does the same).
            if (!selection.IsEmpty && endLine.LineNumber > startLine.LineNumber && last.Position == endLine.Start.Position)
                endLine = snapshot.GetLineFromLineNumber(endLine.LineNumber - 1);

            string newLine = endLine.GetLineBreakText();
            if (string.IsNullOrEmpty(newLine))
                newLine = startLine.GetLineBreakText();
            if (string.IsNullOrEmpty(newLine))
                newLine = _view.Options.GetOptionValue(DefaultOptions.NewLineCharacterOptionId) ?? Environment.NewLine;

            string text = snapshot.GetText(Span.FromBounds(startLine.Start, endLine.End));

            int insertAt = down ? endLine.End.Position : startLine.Start.Position;
            if (buffer.IsReadOnly(insertAt))
                return true; // swallow the key on read-only text instead of box-selecting

            // Where the copy starts, measured from the original block's start.
            // Down: the copy goes after the block, so the selection moves down with it.
            // Up:   the copy goes before the block at the same offsets, so the selection stays put (it is now on the copy).
            int delta = down ? endLine.End.Position + newLine.Length - startLine.Start.Position : 0;

            ITextSnapshot after;
            using (var edit = buffer.CreateEdit())
            {
                edit.Insert(insertAt, down ? newLine + text : text + newLine);
                after = edit.Apply();
            }

            if (after == snapshot)
                return true;

            var newAnchor = Shift(after, anchor, delta);
            var newActive = Shift(after, active, delta);

            _view.Caret.MoveTo(newActive);
            if (selection.IsEmpty)
                selection.Clear();
            else
                selection.Select(newAnchor, newActive);

            _view.Caret.EnsureVisible();
            return true;
        }

        private static VirtualSnapshotPoint Shift(ITextSnapshot snapshot, VirtualSnapshotPoint point, int delta)
        {
            int pos = Math.Min(point.Position.Position + delta, snapshot.Length);
            return new VirtualSnapshotPoint(new SnapshotPoint(snapshot, pos), point.VirtualSpaces);
        }
    }
}
