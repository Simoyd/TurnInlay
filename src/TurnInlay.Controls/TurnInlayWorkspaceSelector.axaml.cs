using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace TurnInlay.Controls;

public sealed partial class TurnInlayWorkspaceSelector : UserControl
{
    private static readonly IBrush StatusTextDefaultBrush = new ImmutableSolidColorBrush(Color.Parse("#6F7B89"));
    private static readonly IBrush StatusTextErrorBrush = new ImmutableSolidColorBrush(Color.Parse("#FFB7C8"));

    public static readonly StyledProperty<string> CurrentPathProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, string>(nameof(CurrentPath), string.Empty);

    public static readonly StyledProperty<string> EditorPathProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, string>(nameof(EditorPath), string.Empty);

    public static readonly StyledProperty<string> StatusTextProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, string>(nameof(StatusText), string.Empty);

    public static readonly StyledProperty<bool> IsStatusErrorProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(IsStatusError));

    public static readonly StyledProperty<bool> IsEditingProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(IsEditing));

    public static readonly StyledProperty<bool> CanChangeProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(CanChange), true);

    public static readonly StyledProperty<bool> CanUseHomeProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(CanUseHome), true);

    public static readonly StyledProperty<bool> CanBrowseProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(CanBrowse), true);

    public static readonly StyledProperty<bool> CanApplyProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(CanApply), true);

    public static readonly StyledProperty<bool> CanCancelProperty =
        AvaloniaProperty.Register<TurnInlayWorkspaceSelector, bool>(nameof(CanCancel), true);

    private readonly TextBlock _currentPathTextBlock;
    private readonly TextBlock _statusTextBlock;
    private readonly Button _changeButton;
    private readonly StackPanel _editorPanel;
    private readonly TextBox _pathEditor;
    private readonly Button _homeButton;
    private readonly Button _browseButton;
    private readonly Button _applyButton;
    private readonly Button _cancelButton;
    private bool _updatingEditor;

    public TurnInlayWorkspaceSelector()
    {
        InitializeComponent();
        _currentPathTextBlock = this.FindControl<TextBlock>("CurrentPathTextBlock") ?? throw new InvalidOperationException("CurrentPathTextBlock was not found.");
        _statusTextBlock = this.FindControl<TextBlock>("StatusTextBlock") ?? throw new InvalidOperationException("StatusTextBlock was not found.");
        _changeButton = this.FindControl<Button>("ChangeButton") ?? throw new InvalidOperationException("ChangeButton was not found.");
        _editorPanel = this.FindControl<StackPanel>("EditorPanel") ?? throw new InvalidOperationException("EditorPanel was not found.");
        _pathEditor = this.FindControl<TextBox>("PathEditor") ?? throw new InvalidOperationException("PathEditor was not found.");
        _homeButton = this.FindControl<Button>("HomeButton") ?? throw new InvalidOperationException("HomeButton was not found.");
        _browseButton = this.FindControl<Button>("BrowseButton") ?? throw new InvalidOperationException("BrowseButton was not found.");
        _applyButton = this.FindControl<Button>("ApplyButton") ?? throw new InvalidOperationException("ApplyButton was not found.");
        _cancelButton = this.FindControl<Button>("CancelButton") ?? throw new InvalidOperationException("CancelButton was not found.");

        _changeButton.Click += (_, _) => ChangeRequested?.Invoke(this, EventArgs.Empty);
        _homeButton.Click += (_, _) => HomeRequested?.Invoke(this, EventArgs.Empty);
        _browseButton.Click += (_, _) => BrowseRequested?.Invoke(this, EventArgs.Empty);
        _applyButton.Click += (_, _) => ApplyRequested?.Invoke(this, EventArgs.Empty);
        _cancelButton.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);
        _pathEditor.PropertyChanged += (_, args) =>
        {
            if (!_updatingEditor && args.Property == TextBox.TextProperty)
            {
                EditorPath = _pathEditor.Text ?? string.Empty;
            }
        };

        ApplyState();
    }

    public event EventHandler? ChangeRequested;

    public event EventHandler? HomeRequested;

    public event EventHandler? BrowseRequested;

    public event EventHandler? ApplyRequested;

    public event EventHandler? CancelRequested;

    public string CurrentPath
    {
        get => GetValue(CurrentPathProperty);
        set => SetValue(CurrentPathProperty, value ?? string.Empty);
    }

    public string EditorPath
    {
        get => GetValue(EditorPathProperty);
        set => SetValue(EditorPathProperty, value ?? string.Empty);
    }

    public string StatusText
    {
        get => GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value ?? string.Empty);
    }

    public bool IsStatusError
    {
        get => GetValue(IsStatusErrorProperty);
        set => SetValue(IsStatusErrorProperty, value);
    }

    public bool IsEditing
    {
        get => GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    public bool CanChange
    {
        get => GetValue(CanChangeProperty);
        set => SetValue(CanChangeProperty, value);
    }

    public bool CanUseHome
    {
        get => GetValue(CanUseHomeProperty);
        set => SetValue(CanUseHomeProperty, value);
    }

    public bool CanBrowse
    {
        get => GetValue(CanBrowseProperty);
        set => SetValue(CanBrowseProperty, value);
    }

    public bool CanApply
    {
        get => GetValue(CanApplyProperty);
        set => SetValue(CanApplyProperty, value);
    }

    public bool CanCancel
    {
        get => GetValue(CanCancelProperty);
        set => SetValue(CanCancelProperty, value);
    }

    public void FocusEditor()
    {
        _pathEditor.Focus();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CurrentPathProperty
            || change.Property == EditorPathProperty
            || change.Property == StatusTextProperty
            || change.Property == IsStatusErrorProperty
            || change.Property == IsEditingProperty
            || change.Property == CanChangeProperty
            || change.Property == CanUseHomeProperty
            || change.Property == CanBrowseProperty
            || change.Property == CanApplyProperty
            || change.Property == CanCancelProperty)
        {
            ApplyState();
        }
    }

    private void ApplyState()
    {
        if (_currentPathTextBlock is null)
        {
            return;
        }

        var currentPath = CurrentPath;
        _currentPathTextBlock.Text = string.IsNullOrWhiteSpace(currentPath) ? "No workspace selected" : currentPath;
        ToolTip.SetTip(_currentPathTextBlock, currentPath);
        _statusTextBlock.Text = StatusText;
        _statusTextBlock.Classes.Set("error", IsStatusError);
        _statusTextBlock.Foreground = IsStatusError ? StatusTextErrorBrush : StatusTextDefaultBrush;
        _statusTextBlock.FontWeight = IsStatusError ? FontWeight.SemiBold : FontWeight.Normal;
        ToolTip.SetTip(_statusTextBlock, StatusText);
        _changeButton.IsEnabled = CanChange;
        _homeButton.IsEnabled = CanUseHome;
        _browseButton.IsEnabled = CanBrowse;
        _applyButton.IsEnabled = CanApply;
        _cancelButton.IsEnabled = CanCancel;
        _editorPanel.IsVisible = IsEditing;

        if (!string.Equals(_pathEditor.Text, EditorPath, StringComparison.Ordinal))
        {
            _updatingEditor = true;
            try
            {
                _pathEditor.Text = EditorPath;
            }
            finally
            {
                _updatingEditor = false;
            }
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
