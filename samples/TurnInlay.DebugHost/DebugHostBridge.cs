using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using TurnInlay.Controls;
using TurnInlay.Core;

namespace TurnInlay.DebugHost;

public sealed class DebugHostBridge : ITurnInlayHostBridge
{
    private readonly Func<Window?> _ownerProvider;
    private readonly Action<string> _log;
    private readonly Action<DebugHostDebugLogEntry>? _structuredLog;
    private readonly Func<TurnInlayExternalOpenRequest, CancellationToken, Task>? _openExternalAsync;
    private readonly Func<TurnInlayExternalOpenRequest, bool>? _suppressDefaultShellOpen;
    private readonly Func<string?>? _defaultOpenWorkspacePathProvider;
    private readonly Func<TurnInlayExternalOpenRequest, CancellationToken, Task> _defaultExternalOpenAsync;

    public DebugHostBridge(
        Func<Window?> ownerProvider,
        Action<string> log,
        Func<TurnInlayExternalOpenRequest, CancellationToken, Task>? openExternalAsync = null,
        Func<TurnInlayExternalOpenRequest, bool>? suppressDefaultShellOpen = null)
    {
        _ownerProvider = ownerProvider;
        _log = log;
        _openExternalAsync = openExternalAsync;
        _suppressDefaultShellOpen = suppressDefaultShellOpen;
        _defaultExternalOpenAsync = TurnInlayDefaultExternalOpenLauncher.OpenAsync;
    }

    internal DebugHostBridge(
        Func<Window?> ownerProvider,
        Action<string> log,
        Action<DebugHostDebugLogEntry> structuredLog,
        Func<TurnInlayExternalOpenRequest, CancellationToken, Task>? openExternalAsync = null,
        Func<TurnInlayExternalOpenRequest, bool>? suppressDefaultShellOpen = null,
        Func<string?>? defaultOpenWorkspacePathProvider = null,
        Func<TurnInlayExternalOpenRequest, CancellationToken, Task>? defaultExternalOpenAsync = null)
    {
        _ownerProvider = ownerProvider;
        _log = log;
        _structuredLog = structuredLog;
        _openExternalAsync = openExternalAsync;
        _suppressDefaultShellOpen = suppressDefaultShellOpen;
        _defaultOpenWorkspacePathProvider = defaultOpenWorkspacePathProvider;
        _defaultExternalOpenAsync = defaultExternalOpenAsync ?? TurnInlayDefaultExternalOpenLauncher.OpenAsync;
    }

    public async Task<TurnInlayApprovalDecision> RequestApprovalAsync(
        TurnInlayApprovalRequest request,
        CancellationToken cancellationToken = default)
    {
        _log($"bridge approval request: {request.RequestId} {request.Permission}");
        var decision = await InvokeOnUiThreadAsync(() => ShowApprovalDialogAsync(_ownerProvider(), request, cancellationToken)).ConfigureAwait(false);
        _log($"bridge approval decision: {request.RequestId} {decision.Reply}");
        return decision;
    }

    public async Task<TurnInlayQuestionResponse> RequestQuestionAsync(
        TurnInlayQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        _log($"bridge question request: {request.RequestId} prompts={request.Questions.Count}");
        var response = await InvokeOnUiThreadAsync(() => ShowQuestionDialogAsync(_ownerProvider(), request, cancellationToken)).ConfigureAwait(false);
        _log($"bridge question response: {request.RequestId}");
        return response;
    }

    public async Task OpenExternalAsync(TurnInlayExternalOpenRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Log(DebugHostDebugLogEntry.CreateExternalOpenEntry("bridge external open", request));

        if (_openExternalAsync is not null)
        {
            await _openExternalAsync(request, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (_suppressDefaultShellOpen?.Invoke(request) == true)
        {
            Log(DebugHostDebugLogEntry.CreateExternalOpenEntry(
                "bridge external open suppressed",
                request,
                "; host-owned handling required for managed WSL file targets"));
            return;
        }

        var defaultOpenRequest = TurnInlayDefaultExternalOpenLauncher.CreateDefaultOpenRequest(
            request,
            _defaultOpenWorkspacePathProvider?.Invoke());
        if (!TurnInlayDefaultExternalOpenLauncher.CanOpenByDefault(defaultOpenRequest))
        {
            return;
        }

        await _defaultExternalOpenAsync(defaultOpenRequest, cancellationToken).ConfigureAwait(false);
    }

    private void Log(DebugHostDebugLogEntry entry)
    {
        if (_structuredLog is not null)
        {
            _structuredLog(entry);
            return;
        }

        _log(entry.Message);
    }

    private static Task<T> InvokeOnUiThreadAsync<T>(Func<Task<T>> action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return action();
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                completion.SetResult(await action().ConfigureAwait(true));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });

        return completion.Task;
    }

    private static Task<TurnInlayApprovalDecision> ShowApprovalDialogAsync(Window? owner, TurnInlayApprovalRequest request, CancellationToken cancellationToken)
    {
        var fallback = new TurnInlayApprovalDecision(request.RequestId, TurnInlayApprovalReply.Reject, "Dialog closed without approval.");
        var completion = new TaskCompletionSource<TurnInlayApprovalDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialog = new Window
        {
            Title = "Debug host approval",
            Width = 520,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = true,
        };

        void Complete(TurnInlayApprovalDecision decision)
        {
            if (completion.TrySetResult(decision))
            {
                dialog.Close();
            }
        }

        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { FontWeight = Avalonia.Media.FontWeight.Bold, Text = "Runtime requested approval" },
                new TextBlock { Text = $"Permission: {request.Permission}", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new TextBlock { Text = $"Patterns: {string.Join(", ", request.Patterns)}", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new TextBlock { Opacity = 0.75, Text = $"Request: {request.RequestId}", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children =
                    {
                        CreateButton("Allow once", () => Complete(new TurnInlayApprovalDecision(request.RequestId, TurnInlayApprovalReply.Once))),
                        CreateButton("Always allow", () => Complete(new TurnInlayApprovalDecision(request.RequestId, TurnInlayApprovalReply.Always))),
                        CreateButton("Reject", () => Complete(fallback)),
                    },
                },
            },
        };

        return ShowDebugHostDialogAsync(dialog, owner, fallback, completion, cancellationToken);
    }

    private static Task<TurnInlayQuestionResponse> ShowQuestionDialogAsync(Window? owner, TurnInlayQuestionRequest request, CancellationToken cancellationToken)
    {
        var fallback = CreateDefaultQuestionResponse(request);
        var completion = new TaskCompletionSource<TurnInlayQuestionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialog = new Window
        {
            Title = "Debug host question",
            Width = 560,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = true,
        };
        var entries = new List<(TurnInlayQuestionPrompt Prompt, TextBox AnswerBox)>();
        var promptsPanel = new StackPanel { Spacing = 10 };

        foreach (var prompt in request.Questions)
        {
            var answerBox = new TextBox
            {
                PlaceholderText = prompt.AllowsMultiple ? "Comma-separated answers" : "Answer",
                Text = prompt.Options.FirstOrDefault()?.Label ?? string.Empty,
            };
            entries.Add((prompt, answerBox));
            promptsPanel.Children.Add(new Border
            {
                Padding = new Avalonia.Thickness(10),
                Background = Avalonia.Media.Brushes.Transparent,
                BorderThickness = new Avalonia.Thickness(1),
                BorderBrush = Avalonia.Media.Brushes.Gray,
                Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { FontWeight = Avalonia.Media.FontWeight.Bold, Text = prompt.Header },
                        new TextBlock { Text = prompt.Question, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                        new TextBlock { Opacity = 0.75, Text = FormatOptions(prompt), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                        answerBox,
                    },
                },
            });
        }

        void Complete(TurnInlayQuestionResponse response)
        {
            if (completion.TrySetResult(response))
            {
                dialog.Close();
            }
        }

        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { FontWeight = Avalonia.Media.FontWeight.Bold, Text = "Runtime asked a question" },
                promptsPanel,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children =
                    {
                        CreateButton("Submit", () => Complete(CreateQuestionResponse(request, entries))),
                        CreateButton("Use defaults", () => Complete(fallback)),
                    },
                },
            },
        };

        return ShowDebugHostDialogAsync(dialog, owner, fallback, completion, cancellationToken);
    }

    private static Task<T> ShowDebugHostDialogAsync<T>(Window dialog, Window? owner, T fallback, TaskCompletionSource<T> completion, CancellationToken cancellationToken)
    {
        dialog.Closed += (_, _) => completion.TrySetResult(fallback);
        var registration = cancellationToken.Register(() => Dispatcher.UIThread.Post(() =>
        {
            completion.TrySetCanceled(cancellationToken);
            dialog.Close();
        }));
        completion.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);

        if (owner is not null)
        {
            _ = dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }

        return completion.Task;
    }

    private static Button CreateButton(string content, Action onClick)
    {
        var button = new Button { Content = content };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static TurnInlayQuestionResponse CreateQuestionResponse(
        TurnInlayQuestionRequest request,
        IReadOnlyList<(TurnInlayQuestionPrompt Prompt, TextBox AnswerBox)> entries)
    {
        var answers = entries
            .Select(entry => ParseAnswer(entry.Prompt, entry.AnswerBox.Text ?? string.Empty))
            .ToArray();
        return new TurnInlayQuestionResponse(request.RequestId, answers);
    }

    private static TurnInlayQuestionResponse CreateDefaultQuestionResponse(TurnInlayQuestionRequest request)
    {
        var answers = request.Questions
            .Select(prompt => (IReadOnlyList<string>)(prompt.Options.FirstOrDefault() is { } option
                ? new[] { option.Label }
                : Array.Empty<string>()))
            .ToArray();
        return new TurnInlayQuestionResponse(request.RequestId, answers);
    }

    private static IReadOnlyList<string> ParseAnswer(TurnInlayQuestionPrompt prompt, string rawAnswer)
    {
        var answers = rawAnswer
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToArray();
        if (answers.Length > 0)
        {
            return prompt.AllowsMultiple ? answers : new[] { answers[0] };
        }

        return prompt.Options.FirstOrDefault() is { } option
            ? new[] { option.Label }
            : Array.Empty<string>();
    }

    private static string FormatOptions(TurnInlayQuestionPrompt prompt)
    {
        if (prompt.Options.Count == 0)
        {
            return prompt.AllowsCustomAnswer ? "Custom answer allowed." : "No predefined options.";
        }

        var mode = prompt.AllowsMultiple ? "Choose one or more" : "Choose one";
        return $"{mode}: {string.Join(", ", prompt.Options.Select(option => option.Label))}";
    }
}
