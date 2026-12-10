#pragma warning disable VSTHRD010 // 명령 필터는 항상 UI 스레드에서 호출됨
using System;
using System.ComponentModel.Composition;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace CodeEditPlus
{
    /// <summary>
    /// 휠클릭(또는 Alt+드래그)으로 만든 상자 선택에서 방향키를 누르면,
    /// 상자를 줄마다 하나씩인 다중 커서로 풀어서 모든 커서가 함께 움직이게 함.
    /// (VS 기본 동작은 상자 선택이 풀리며 커서가 하나만 남음)
    /// </summary>
    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("text")]
    [TextViewRole(PredefinedTextViewRoles.Editable)]
    internal sealed class BoxCaretFilterProvider : IVsTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            var view = Adapters.GetWpfTextView(textViewAdapter);
            if (view == null) return;
            var filter = new BoxCaretFilter(view);
            if (textViewAdapter.AddCommandFilter(filter, out var next) == VSConstants.S_OK)
                filter.Next = next;
        }
    }

    internal sealed class BoxCaretFilter : IOleCommandTarget
    {
        readonly ITextView _view;
        internal IOleCommandTarget Next;

        public BoxCaretFilter(ITextView view) { _view = view; }

        static bool IsCaretMove(uint id)
        {
            switch ((VSConstants.VSStd2KCmdID)id)
            {
                case VSConstants.VSStd2KCmdID.LEFT:
                case VSConstants.VSStd2KCmdID.RIGHT:
                case VSConstants.VSStd2KCmdID.UP:
                case VSConstants.VSStd2KCmdID.DOWN:
                case VSConstants.VSStd2KCmdID.LEFT_EXT:
                case VSConstants.VSStd2KCmdID.RIGHT_EXT:
                case VSConstants.VSStd2KCmdID.UP_EXT:
                case VSConstants.VSStd2KCmdID.DOWN_EXT:
                case VSConstants.VSStd2KCmdID.HOME:
                case VSConstants.VSStd2KCmdID.END:
                case VSConstants.VSStd2KCmdID.HOME_EXT:
                case VSConstants.VSStd2KCmdID.END_EXT:
                case VSConstants.VSStd2KCmdID.BOL:
                case VSConstants.VSStd2KCmdID.EOL:
                case VSConstants.VSStd2KCmdID.BOL_EXT:
                case VSConstants.VSStd2KCmdID.EOL_EXT:
                case VSConstants.VSStd2KCmdID.WORDPREV:
                case VSConstants.VSStd2KCmdID.WORDNEXT:
                case VSConstants.VSStd2KCmdID.WORDPREV_EXT:
                case VSConstants.VSStd2KCmdID.WORDNEXT_EXT:
                    return true;
                default:
                    return false;
            }
        }

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            if (pguidCmdGroup == VSConstants.VSStd2K && IsCaretMove(nCmdID))
            {
                try
                {
                    var broker = _view.GetMultiSelectionBroker();
                    // 여러 줄에 걸친 상자 선택일 때만: 줄마다 커서 하나로 풀고, 이어서 원래 명령이 모든 커서에 적용됨
                    if (broker.IsBoxSelection && _view.Selection.VirtualSelectedSpans.Count > 1)
                        broker.BreakBoxSelection();
                }
                catch { /* 실패하면 VS 기본 동작 */ }
            }
            return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
        }

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText) =>
            Next.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText);
    }
}
