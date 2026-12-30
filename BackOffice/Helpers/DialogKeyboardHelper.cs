using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Helpers;

/// <summary>
/// Helper navigasi keyboard penuh standar WinUI 3 untuk dialog pencarian barang.
/// </summary>
public static class DialogKeyboardHelper
{
    private const int PageJumpSize = 8;

    public static void WireSearchBoxToList(
        TextBox searchBox,
        ListView listView,
        Func<Task>? onSearchEnter = null,
        Action? onCommitSelection = null,
        Func<string>? getLastCompletedQuery = null,
        Action? onEscapeEmpty = null)
    {
        string lastSearched = "__UNSET__";

        static void MoveSelection(ListView lv, int targetIndex)
        {
            int count = lv.Items.Count;
            if (count <= 0) return;
            int clamped = Math.Clamp(targetIndex, 0, count - 1);
            lv.SelectedIndex = clamped;
            if (lv.SelectedItem is not null)
                lv.ScrollIntoView(lv.SelectedItem);
        }

        static bool IsCtrlDown() =>
            InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);

        static bool IsAltDown() =>
            InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);

        searchBox.PreviewKeyDown += async (_, e) =>
        {
            int count = listView.Items.Count;
            if (e.Key == VirtualKey.Down && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex + 1);
            }
            else if (e.Key == VirtualKey.Up && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex - 1);
            }
            else if (e.Key == VirtualKey.PageDown && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, (listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex) + PageJumpSize);
            }
            else if (e.Key == VirtualKey.PageUp && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, (listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex) - PageJumpSize);
            }
            else if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                string cur = searchBox.Text?.Trim() ?? string.Empty;
                string completed = getLastCompletedQuery?.Invoke() ?? lastSearched;

                if (onSearchEnter is not null)
                {
                    if (string.Equals(cur, completed, StringComparison.OrdinalIgnoreCase) &&
                        listView.SelectedIndex >= 0 &&
                        onCommitSelection is not null)
                    {
                        onCommitSelection();
                        return;
                    }

                    await onSearchEnter();
                    lastSearched = cur;

                    if (listView.Items.Count == 1 && listView.SelectedIndex >= 0 && onCommitSelection is not null)
                    {
                        onCommitSelection();
                    }
                }
                else if (listView.SelectedIndex >= 0 && onCommitSelection is not null)
                {
                    onCommitSelection();
                }
            }
            else if (e.Key == VirtualKey.Escape)
            {
                if (!string.IsNullOrEmpty(searchBox.Text))
                {
                    e.Handled = true;
                    searchBox.Text = string.Empty;
                    lastSearched = "__UNSET__";
                    if (onSearchEnter is not null)
                        await onSearchEnter();
                }
                else if (onEscapeEmpty is not null)
                {
                    e.Handled = true;
                    onEscapeEmpty();
                }
            }
        };

        listView.PreviewKeyDown += (_, e) =>
        {
            int count = listView.Items.Count;
            if (e.Key == VirtualKey.Enter && listView.SelectedIndex >= 0 && onCommitSelection is not null)
            {
                e.Handled = true;
                onCommitSelection();
            }
            else if (e.Key == VirtualKey.PageDown && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, (listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex) + PageJumpSize);
            }
            else if (e.Key == VirtualKey.PageUp && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, (listView.SelectedIndex < 0 ? 0 : listView.SelectedIndex) - PageJumpSize);
            }
            else if (e.Key == VirtualKey.Home && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, 0);
            }
            else if (e.Key == VirtualKey.End && count > 0)
            {
                e.Handled = true;
                MoveSelection(listView, count - 1);
            }
            else if (!IsCtrlDown() && !IsAltDown() &&
                     ((e.Key >= VirtualKey.A && e.Key <= VirtualKey.Z) ||
                      (e.Key >= VirtualKey.Number0 && e.Key <= VirtualKey.Number9) ||
                      (e.Key >= VirtualKey.NumberPad0 && e.Key <= VirtualKey.NumberPad9) ||
                      e.Key == VirtualKey.Back))
            {
                searchBox.Focus(FocusState.Programmatic);
                searchBox.SelectionStart = searchBox.Text?.Length ?? 0;
            }
        };
    }
}

