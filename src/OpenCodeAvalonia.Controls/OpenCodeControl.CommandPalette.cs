using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    private void OnControlKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            if (!IsInteractive)
            {
                CloseCommandPalette();
                return;
            }

            CloseApprovalsManager();
            OpenCommandPalette();
            return;
        }

        if (_viewModel.ShowApprovalsManager && e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseApprovalsManager();
            return;
        }

        if (_commandPaletteCard.IsVisible && e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseCommandPalette();
        }
    }

    private void OnCommandPaletteClick(object? sender, RoutedEventArgs e)
    {
        if (!IsInteractive)
        {
            CloseCommandPalette();
            return;
        }

        CloseSessionMenu();
        OpenCommandPalette();
    }

    private void OnCloseCommandPaletteClick(object? sender, RoutedEventArgs e)
    {
        CloseCommandPalette();
    }

    private void OpenCommandPalette()
    {
        if (!IsInteractive)
        {
            CloseCommandPalette();
            return;
        }

        RefreshCommandPaletteItems();
        _commandPaletteCard.IsVisible = true;
    }

    private void CloseCommandPalette()
    {
        _commandPaletteCard.IsVisible = false;
        _commandPaletteItems.Clear();
    }

    private void RefreshCommandPaletteItems()
    {
        _commandPaletteItems.Clear();
        if (!IsInteractive)
        {
            return;
        }

        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.FocusComposer, "Focus composer", "Move keyboard focus to the prompt composer.", "Ctrl+P"));
        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.Cancel, "Stop current run", _viewModel.CanCancel ? "Cancel the active runtime operation." : "No cancellable run is active.", "Control", _viewModel.CanCancel));
        var canRetry = _activeSession is not null && _viewModel.Messages.Any(message => message.CanRetry);
        _commandPaletteItems.Add(CommandPaletteItemViewItem.ForControlAction(CommandPaletteActionKind.Retry, "Retry last turn", canRetry ? "Retry the previous user turn." : "No retryable turn is available.", "Control", canRetry));

        if (_viewModel.ShowRuntimeActions)
        {
            foreach (var descriptor in RuntimeActionCommandDescriptors)
            {
                var option = FindRuntimeActionOption(descriptor.Kind);
                if (option is null)
                {
                    continue;
                }

                _commandPaletteItems.Add(CommandPaletteItemViewItem.ForRuntimeAction(descriptor, option));
            }
        }
    }

    private void OnCommandPaletteItemClick(object? sender, RoutedEventArgs e)
    {
        if (!IsInteractive)
        {
            CloseCommandPalette();
            return;
        }

        if (sender is not Button { CommandParameter: CommandPaletteItemViewItem item } || !item.IsEnabled)
        {
            return;
        }

        CloseCommandPalette();
        switch (item.ActionKind)
        {
            case CommandPaletteActionKind.FocusComposer:
                FocusComposer();
                break;
            case CommandPaletteActionKind.Cancel:
                RunUiAction(() => CancelCurrentRunAsync());
                break;
            case CommandPaletteActionKind.Retry:
                RunUiAction(() => RetryLastTurnAsync());
                break;
            case CommandPaletteActionKind.RuntimeAction when item.RuntimeAction is { } action:
                RunUiAction(() => ExecuteRuntimeActionAsync(action));
                break;
        }
    }

    private enum CommandPaletteActionKind
    {
        FocusComposer,
        Cancel,
        Retry,
        RuntimeAction,
    }

    private sealed class CommandPaletteItemViewItem
    {
        private CommandPaletteItemViewItem(
            CommandPaletteActionKind actionKind,
            string title,
            string description,
            string kindText,
            string shortcut,
            bool isEnabled,
            OpenCodeRuntimeActionKind? runtimeAction = null)
        {
            ActionKind = actionKind;
            Title = title;
            Description = description;
            KindText = kindText;
            Shortcut = shortcut;
            IsEnabled = isEnabled;
            RuntimeAction = runtimeAction;
        }

        public CommandPaletteActionKind ActionKind { get; }

        public string Title { get; }

        public string Description { get; }

        public string KindText { get; }

        public string Shortcut { get; }

        public bool IsEnabled { get; }

        public OpenCodeRuntimeActionKind? RuntimeAction { get; }

        public string AutomationName => IsEnabled ? $"Command palette item {Title}" : $"Disabled command palette item {Title}";

        public static CommandPaletteItemViewItem ForControlAction(CommandPaletteActionKind actionKind, string title, string description, string shortcut, bool isEnabled = true)
        {
            return new CommandPaletteItemViewItem(actionKind, title, description, "Control", shortcut, isEnabled);
        }

        public static CommandPaletteItemViewItem ForRuntimeAction(RuntimeActionCommandDescriptor descriptor, OpenCodeRuntimeActionOption option)
        {
            var description = option.IsDisabled
                ? option.DisabledReason ?? "This runtime action is disabled for the active session."
                : string.IsNullOrWhiteSpace(option.Description) ? descriptor.Description : option.Description;
            return new CommandPaletteItemViewItem(
                CommandPaletteActionKind.RuntimeAction,
                descriptor.Title,
                description,
                "RuntimeAction",
                $"/{descriptor.Name}",
                !option.IsDisabled,
                descriptor.Kind);
        }
    }
}
