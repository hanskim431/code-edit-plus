# Code Edit Plus

VS Code style mouse and keyboard editing helpers for Visual Studio 2019.

| Action | Result |
|---|---|
| Middle-button drag | Box (column) selection. Drag outside the editor to auto-scroll |
| Arrow keys / Home / End / Ctrl+←→ in a box selection (with or without Shift) | The box becomes one caret per line and **every caret moves together** (by default Visual Studio drops all but one). Esc returns to a single caret |
| Double-click on or right after a bracket | Select everything inside `{ }`, `( )` or `[ ]` (brackets excluded) |
| Caret anywhere inside brackets | Highlight the nearest bracket pair around it |
| Shift+Alt+↑ / ↓ | Copy the current line (or selected lines) up / down and move to the copy |

## Please note

- **Shift+Alt+↑ / ↓ is taken over.** In Visual Studio these keys normally extend a box selection with the keyboard (`Edit.LineUpExtendColumn` / `Edit.LineDownExtendColumn`). With this extension they copy lines instead. Box selection is still available with Alt+drag or middle-button drag.
- Brackets inside comments and strings are ignored when matching.
- Double-clicking anywhere that is not a bracket selects a word as usual. Holding Ctrl, Shift or Alt while double-clicking turns the bracket selection off.
- The highlight color can be changed in **Tools > Options > Environment > Fonts and Colors > Code Edit Plus - Enclosing Brackets**.

## Requirements

Visual Studio 2019 (16.x).

## Source and issues

[github.com/hanskim431/code-edit-plus](https://github.com/hanskim431/code-edit-plus). MIT licensed.
