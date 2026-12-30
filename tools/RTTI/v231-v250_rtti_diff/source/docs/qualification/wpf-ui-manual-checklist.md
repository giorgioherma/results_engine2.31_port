# RTTI Diff Explorer — WPF UI qualification checklist

This document separates repeatable automated evidence from checks that require a visible interactive Windows session. A checked automated item is not a substitute for its corresponding release-machine interaction check.

## Session

- Date: 2026-11-01
- Available OS: Windows 10 22H2 x64, build 19045
- Build: Release, .NET 8 WPF host
- Visual automation status: blocked — the Windows Computer Use helper returned `native pipe is unavailable` during the prior qualification attempts and again on 2026-11-02 after retry plus session reset.
- Windows 11 Snap Layout/DWM qualification: pending on the publication machine.

## Automated evidence

- [x] Native `WindowChrome` caption region and interactive caption buttons are present.
- [x] Minimum shell size is 960 × 640 and invalid/off-screen saved bounds recover into a work area.
- [x] Minimize, maximize/restore, and close commands remain keyboard-invokable through the shell view model.
- [x] Dashboard, Compare, Explore, Reports, AI Connection, and Settings arrange at 960 × 640, 1240 × 840, 1920 × 1080, and 2560 × 1080 logical sizes.
- [x] Logical 100%, 125%, 150%, and 200% layout transforms keep finite, non-zero page layouts.
- [x] Dense tables remain virtualized and long paths remain contained or expose their complete value through a tooltip/copy action.
- [x] Focusable controls expose a visible label, tooltip, or automation name.
- [x] Source selection invokes only the chosen native picker; Cancel invokes none.
- [x] The source-type window is owned, centered, bounded, movable from its title bar, and cancel-safe.
- [x] The application ICO contains nine embedded sizes (16, 20, 24, 32, 40, 48, 64, 128, and 256 px).
- [x] High-contrast semantic resources fall back to Windows system brushes.
- [x] Release CLI host builds with the application icon and no compiler warnings.
- [x] Production assemblies and sources contain no WinForms dependency after the WPF cutover.
- [x] The Release GUI process opens a responsive `RTTI Diff Explorer` WPF window.
- [x] The rebuilt candidate runtime archive passes extraction, CLI, comparison,
  schema, MCP stdio (15 tools), privacy, and checksum smokes.
- [x] The custom report-removal dialog is owned, centered, movable, themed,
  absent from the taskbar, keyboard-safe, and exposes the exact report name and
  copyable canonical path.

## Interactive Windows 10 check

Run from a clean Release build. Record `Pass`, `Fail`, or `Not available` and a short note.

- [ ] Drag the main window from every empty part of the custom title bar.
- [ ] Resize from all four edges and corners down to 960 × 640.
- [ ] Snap left/right and restore; confirm no content becomes unreachable.
- [ ] Maximize, restore, and repeat after moving the window to another monitor.
- [ ] Minimize and restore from the taskbar; confirm the pink-violet diamond icon remains visible.
- [ ] Close while maximized, relaunch, and confirm usable placement recovery.
- [ ] Open Compare → Browse; verify one custom source-type window followed by exactly one native ZIP or directory picker.
- [ ] Cancel with the button, title-bar close button, and Escape; confirm no second picker appears.
- [ ] Navigate all six pages using Tab/Shift+Tab and activate primary actions with Enter/Space.
- [ ] In Reports, open a valid report through **Explore selected** and by double-click; use **Open HTML** separately.
- [x] In Reports, open **Remove** for the disposable
  `safe-removal-dialog-test-20261102` report; verify the amethyst presentation,
  exact identity/path, safe Cancel/Escape/title-bar close behavior, and the
  explicit **Move to Recycle Bin** action.
- [x] Confirm the affirmative removal moves only the disposable report folder
  to the Windows Recycle Bin and refreshes Reports/Dashboard. The report was no
  longer present under the managed Reports root after the 2026-11-02 test.
- [ ] At 960 Ã— 640, scroll the stacked Explore workspace from filters through Old/New evidence.
- [ ] Add and remove a custom allowed folder; confirm AI Connection updates immediately without restarting the application.
- [ ] Verify focus indicators remain visible on the dark amethyst surfaces.
- [ ] Enable Windows High Contrast, relaunch, and verify text, borders, focus, and actions remain distinguishable.
- [ ] At 100%, 125%, 150%, and 200% display scaling, inspect long paths, report tables, AI configuration tabs, and Old/New source views.

## Windows 11 publication-machine check

- [ ] Hover the maximize button and verify native Snap Layout behavior is available or document the supported custom-chrome limitation.
- [ ] Exercise Snap groups, taskbar restore, and DWM corner/shadow behavior.
- [ ] Repeat the multi-monitor/off-screen recovery check with mixed DPI monitors.

## Release sign-off

Publication requires all applicable Windows 10 items and the Windows 11 items supported by the release matrix to be completed in `wpf-release-evidence.md`. Any unchecked item must have a written disposition; it must not be silently treated as passed.
