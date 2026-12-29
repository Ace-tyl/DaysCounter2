using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static DaysCounter2.Utils.WorkspaceText;
using R = DaysCounter2.Lang.Resources;

namespace DaysCounter2.Utils;

internal static partial class WorkspaceViews
{
    internal static async Task ShowLunarChangesAsync(Control host, WorkspaceManager manager, Event[] changes)
    {
        var dialog = new Dialog(host, Get("LunarMigrationTitle"), 620, changes.Length == 1 ? 260 : 420);
        var panel = new StackPanel { Spacing = 14 };
        panel.Children.Add(Label(Get("LunarMigrationNotice")));
        foreach (var item in changes)
        {
            var dates = ChineseLunisolar.LunarMigrationNotices.Describe(item, R.Culture);
            var row = new StackPanel { Spacing = 4 };
            row.Children.Add(Label(item.name, true));
            var comparison = Label($"{dates.Before} → {dates.After}");
            comparison.FlowDirection = FlowDirection.LeftToRight;
            row.Children.Add(comparison);
            var civil = Label($"{R.editor_calendar_gregorian}  {dates.Civil}");
            civil.Opacity = 0.75;
            row.Children.Add(civil);
            panel.Children.Add(row);
        }
        await dialog.ShowAsync(host, panel, dialog.CloseButton());
        manager.LunarNotices.Acknowledge(changes);
    }

    internal static async Task EditWorkspacesAsync(Control host, WorkspaceManager manager)
    {
        var dialog = new Dialog(host, Get("EditWorkspaces"), 590, 400);
        var list = dialog.SelectionList(Get("EditWorkspaces"));
        var add = ActionButton(R.ui_new);
        var remove = ActionButton(R.ui_delete);
        list.SelectionChanged += (_, _) => remove.IsEnabled = list.SelectedItem is Workspace { IsDefault: false };
        void Rebuild(Workspace? select = null)
        {
            list.ItemsSource = manager.LocalWorkspaces.ToList();
            list.SelectedItem = select ?? manager.LocalWorkspaces.First();
            dialog.Message(null);
        }
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Workspace>((item, _) => Label(item?.Name ?? ""));
        Rebuild();
        add.Click += async (_, _) =>
        {
            var created = await AddWorkspaceAsync(dialog.Host, manager);
            if (created != null)
                Rebuild(created);
        };
        remove.Click += async (_, _) =>
        {
            if (list.SelectedItem is not Workspace { IsDefault: false } selected
                || !await ConfirmAsync(dialog.Host, Get("DeleteWorkspace", selected.Name))) return;
            try
            {
                manager.Delete(selected);
                Rebuild();
            }
            catch (Exception ex) when (EventFile.IsFileError(ex) || ex is ArgumentException)
            {
                dialog.Message(Get("FileError"));
            }
        };
        await dialog.ShowAsync(host, list, dialog.Mobile ? [add, remove, dialog.CloseButton()] : [add, remove]);
    }

    private static async Task<Workspace?> AddWorkspaceAsync(Control host, WorkspaceManager manager)
    {
        var dialog = new Dialog(host, Get("AddWorkspace"), 600, 180);
        var name = Input();
        var confirm = ActionButton(Get("Confirm"), primary: true);
        confirm.IsEnabled = false;
        name.TextChanged += (_, _) =>
        {
            string text = name.Text?.Trim() ?? "";
            bool duplicate = manager.LocalWorkspaces.Any(w => string.Equals(w.Name, text, StringComparison.OrdinalIgnoreCase));
            dialog.Message(duplicate ? Get("DuplicateWorkspace") : null);
            confirm.IsEnabled = text.Length > 0 && !duplicate;
        };
        Workspace? created = null;
        confirm.Click += (_, _) =>
        {
            try
            {
                created = manager.Add(name.Text!.Trim());
                dialog.Close();
            }
            catch (ArgumentException) { dialog.Message(Get("DuplicateWorkspace")); }
            catch (Exception ex) when (EventFile.IsFileError(ex)) { dialog.Message(Get("FileError")); }
        };
        await dialog.ShowAsync(host, Field(dialog, Get("WorkspaceName"), name), confirm, ActionButton(Get("Cancel"), dialog.Close));
        return created;
    }

    internal static async Task OnlineSyncAsync(Control host, Workspace workspace)
    {
        var dialog = new Dialog(host, Get("Addresses"), 720, 450);
        var draft = workspace.Addresses.ToList();
        var empty = Label(Get("NoAddresses"));
        empty.TextAlignment = TextAlignment.Center;
        empty.Margin = new Thickness(10);
        empty.IsHitTestVisible = false;
        var list = dialog.SelectionList(Get("Addresses"), empty);
        var notice = Label(Get("CredentialsNotice"));
        notice.Opacity = 0.76;
        var content = new StackPanel
        {
            Spacing = 10,
            Children = { Label(workspace.Name, true), notice, new Grid { Children = { list, empty } } }
        };
        var add = ActionButton(R.ui_new);
        var remove = ActionButton(R.ui_delete);
        var save = ActionButton(R.editor_save, primary: true);
        list.SelectionChanged += (_, _) => remove.IsEnabled = list.SelectedIndex >= 0;
        var statuses = new List<(SyncAddress Address, TextBlock Label)>();
        void UpdateStatuses()
        {
            foreach (var (address, label) in statuses)
                label.Text = address.Status switch
                {
                    SyncStatus.Syncing => Get("Syncing"),
                    SyncStatus.Failed => Get("ReadFailed"),
                    SyncStatus.Latest => Get("Latest"),
                    SyncStatus.Outdated => Get("Outdated"),
                    _ => "—"
                };
        }
        void Refresh(int index = -1)
        {
            list.Items.Clear();
            statuses.Clear();
            foreach (var address in draft)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*"), ColumnSpacing = 10 };
                var page = Label($"{address.Site} | {address.PageName}");
                page.FlowDirection = FlowDirection.LeftToRight;
                row.Children.Add(page);
                var state = Label("");
                statuses.Add((address, state));
                state.TextAlignment = TextAlignment.End;
                Grid.SetColumn(state, 1);
                row.Children.Add(state);
                list.Items.Add(new ListBoxItem { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch });
            }
            list.SelectedIndex = index < draft.Count ? index : -1;
            remove.IsEnabled = list.SelectedIndex >= 0;
            notice.IsVisible = draft.Count > 0;
            empty.IsVisible = draft.Count == 0;
            UpdateStatuses();
        }
        Refresh();

        add.Click += async (_, _) =>
        {
            var added = await AddAddressAsync(dialog.Host, workspace, draft);
            if (added == null) return;
            draft.Add(added);
            dialog.Message(null);
            Refresh(draft.Count - 1);
        };
        remove.Click += async (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            var address = draft[list.SelectedIndex];
            if (!await ConfirmAsync(dialog.Host, Get("DeleteAddress"))) return;
            try
            {
                // Persist removal before asking whether to also clear the page. Unrelated
                // draft addresses remain local to the dialog until the user clicks Save.
                if (workspace.Addresses.Contains(address))
                    workspace.SetAddresses(workspace.Addresses.Where(a => a != address).ToList());
                draft.Remove(address);
                Refresh();
                dialog.Message(null);
                if (!await ConfirmAsync(dialog.Host, Get("ReleaseAddress"))) return;
                await ConfirmClearPageAsync(dialog.Host, workspace, address);
            }
            catch (Exception ex) when (EventFile.IsFileError(ex)) { dialog.Message(Get("FileError")); }
            catch (Exception) { dialog.Message(Get("ReleaseFailed")); }
        };
        save.Click += async (_, _) =>
        {
            dialog.Busy(true, Get("Syncing"));
            string? error = null;
            try
            {
                workspace.SetAddresses(draft);
                var conflict = await workspace.SyncAsync(dialog.Token);
                if (conflict != null)
                    await ConflictAsync(dialog.Host, workspace, conflict);
                if (!draft.SequenceEqual(workspace.Addresses))
                {
                    draft = workspace.Addresses.ToList();
                    Refresh(list.SelectedIndex);
                }
            }
            catch (Exception ex) when (EventFile.IsFileError(ex)) { error = Get("FileError"); }
            catch (Exception) { error = Get("SyncFailed"); }
            finally
            {
                dialog.Busy(false, error);
                UpdateStatuses();
            }
        };
        workspace.SyncStateChanged += UpdateStatuses;
        try
        {
            await dialog.ShowAsync(host, content, dialog.Mobile ? [add, remove, save, dialog.CloseButton()] : [add, remove, save]);
        }
        finally { workspace.SyncStateChanged -= UpdateStatuses; }
    }

    private static TextBox Input() => new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
    };

    private static TextBox PasswordInput()
    {
        var password = Input();
        password.Watermark = Get("PasswordHint");
        password.PasswordChar = '●';
        password.IsUndoEnabled = false;
        return password;
    }

    private static async Task ConfirmClearPageAsync(Control host, Workspace workspace, SyncAddress address)
    {
        var dialog = new Dialog(host, Get("ClearPage"), 520, 260, canResize: false) { RequireAction = true };
        var password = PasswordInput();
        var clear = ActionButton(Get("ClearPage"));
        var feedback = Label("", true);
        feedback.IsVisible = false;
        clear.IsEnabled = false;
        var content = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Label(Get("ConfirmClearPage", address)),
                Field(dialog, Get("Password"), password),
                feedback
            }
        };
        void SetFeedback(string text)
        {
            feedback.Text = text;
            feedback.IsVisible = true;
            // A translated error can wrap onto more lines than the progress text.
            feedback.UpdateLayout();
            feedback.BringIntoView();
        }
        password.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            clear.IsEnabled = SyncAddress.ValidInput(address.PageName, password.Text ?? "");
            if (!string.IsNullOrEmpty(password.Text)) feedback.IsVisible = false;
        };
        clear.Click += async (_, _) =>
        {
            if (!clear.IsEffectivelyEnabled) return;
            dialog.Busy(true);
            SetFeedback(Get("Checking"));
            try
            {
                var release = workspace.ReleaseAsync(address, password.Text!, dialog.Token);
                password.Text = "";
                bool released = await release;
                dialog.Busy(false);
                if (released) dialog.Close();
                else SetFeedback(Get("ReleaseFailed"));
            }
            catch (SyncAddressException ex) when (ex.Reason == SyncProblem.Password)
            {
                dialog.Busy(false);
                if (!dialog.Mobile) password.Focus();
                SetFeedback(Get("WrongPassword"));
            }
            catch (Exception)
            {
                dialog.Busy(false);
                SetFeedback(Get("ReleaseFailed"));
            }
        };
        try
        {
            await dialog.ShowAsync(host, content, ActionButton(Get("Cancel"), dialog.Close), clear);
        }
        finally { password.Text = ""; }
    }

    private static async Task<SyncAddress?> AddAddressAsync(Control host, Workspace workspace, List<SyncAddress> draft)
    {
        var dialog = new Dialog(host, Get("AddAddress"), 850, 250);
        var site = Selector();
        site.ItemsSource = SyncAddress.Sites;
        site.SelectedIndex = 0;
        var name = Input();
        var password = PasswordInput();
        name.Watermark = Get("NameHint");
        var confirm = ActionButton(Get("Confirm"), primary: true);
        var cancel = ActionButton(Get("Cancel"), dialog.Close);
        var fields = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Field(dialog, Get("Website"), site),
                Field(dialog, Get("PageName"), name),
                Field(dialog, Get("Password"), password)
            }
        };
        SyncAddress? added = null;
        bool checking = false;
        void CheckFields()
        {
            if (checking) return;
            string page = name.Text?.Trim() ?? "";
            bool duplicate = draft.Any(a => a.Site == (string?)site.SelectedItem && a.PageName == page);
            dialog.Message(duplicate ? Get("DuplicateAddress") : null);
            confirm.IsEnabled = !duplicate && site.SelectedItem != null && SyncAddress.ValidInput(page, password.Text ?? "");
        }
        name.TextChanged += (_, _) => CheckFields();
        // TextChanged is posted asynchronously. A delayed notification from clearing
        // the password would erase an error from a fast page check.
        password.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) CheckFields();
        };
        site.SelectionChanged += (_, _) => CheckFields();
        CheckFields();
        confirm.Click += async (_, _) =>
        {
            if (checking || !confirm.IsEnabled) return;
            checking = true;
            fields.IsEnabled = confirm.IsEnabled = false;
            dialog.Message(Get("Checking"));
            string? failure = null;
            try
            {
                var check = workspace.CheckAddressAsync((string)site.SelectedItem!, name.Text!.Trim(), password.Text!, dialog.Token);
                password.Text = "";
                added = await check;
                if (!dialog.IsClosed) dialog.Close();
            }
            catch (SyncAddressException ex)
            {
                failure = Get(ex.Reason switch
                {
                    SyncProblem.Occupied => "Occupied",
                    SyncProblem.Password => "WrongPassword",
                    _ => "ReadFailed"
                });
            }
            catch (OperationCanceledException) when (dialog.IsClosed) { }
            catch (Exception) { failure = Get("ReadFailed"); }
            finally
            {
                if (failure != null && !dialog.IsClosed)
                {
                    password.Text = "";
                    checking = false;
                    fields.IsEnabled = true;
                    dialog.Message(failure);
                    password.Focus();
                }
            }
        };
        await dialog.ShowAsync(host, fields, confirm, cancel);
        password.Text = "";
        return added;
    }
}
