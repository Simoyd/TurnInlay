using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text;
using OpenCodeAvalonia.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace OpenCodeAvalonia.Controls.Tests;


public sealed partial class OpenCodeControlTests
{
    [Fact]
    public void XamlHelperImplementationTypesAreNotExportedPublicApi()
    {
        var assembly = typeof(OpenCodeControl).Assembly;
        string[] helperNames =
        [
            "MessageSideActionPanel",
            "MessageHorizontalAlignmentConverter",
            "MessageRoleForegroundConverter",
            "PositiveCountVisibilityConverter",
            "SyntaxTokenForegroundConverter",
        ];

        foreach (var helperName in helperNames)
        {
            var type = assembly.GetType($"OpenCodeAvalonia.Controls.{helperName}");

            Assert.NotNull(type);
            Assert.False(type!.IsPublic);
            Assert.DoesNotContain(assembly.GetExportedTypes(), exported => exported.FullName == type.FullName);
        }
    }

    [Fact]
    public void ProductBrushConvertersReuseImmutableBrushInstances()
    {
        var roleConverter = MessageRoleForegroundConverter.Instance;
        var syntaxConverter = SyntaxTokenForegroundConverter.Instance;

        var firstUserBrush = roleConverter.Convert(nameof(OpenCodeMessageRole.User), typeof(IBrush), null, CultureInfo.InvariantCulture);
        var secondUserBrush = roleConverter.Convert(nameof(OpenCodeMessageRole.User), typeof(IBrush), null, CultureInfo.InvariantCulture);
        var firstKeywordBrush = syntaxConverter.Convert(OpenCodeSyntaxTokenKind.Keyword, typeof(IBrush), null, CultureInfo.InvariantCulture);
        var secondKeywordBrush = syntaxConverter.Convert(OpenCodeSyntaxTokenKind.Keyword, typeof(IBrush), null, CultureInfo.InvariantCulture);

        Assert.Same(firstUserBrush, secondUserBrush);
        Assert.Same(firstKeywordBrush, secondKeywordBrush);
        Assert.IsType<ImmutableSolidColorBrush>(firstUserBrush);
        Assert.IsType<ImmutableSolidColorBrush>(firstKeywordBrush);
        AssertBrushColor((IBrush)firstUserBrush, "#7AA2F7", "user role brush");
        AssertBrushColor((IBrush)firstKeywordBrush!, "#8AA4FF", "keyword syntax brush");
    }

    [Fact]
    public void ControlsPublicExportSurfaceMatchesAllowlist()
    {
        var exported = typeof(OpenCodeControl).Assembly
            .GetExportedTypes()
            .Where(type => type.FullName?.StartsWith("OpenCodeAvalonia.Controls.", StringComparison.Ordinal) == true)
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "OpenCodeAvalonia.Controls.OpenCodeControl",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeApprovalRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeChildSessionsChangedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeChildTaskLifecyclesChangedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeErrorRaisedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeExternalOpenRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeMessageInvokedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodePendingInteractionStateChangedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeSessionNavigationRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeSessionStateChangedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeTaskFinishedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeTaskStartedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControl+OpenCodeUnreadOperatorInputStateChangedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodeControlInteractionMode",
                "OpenCodeAvalonia.Controls.OpenCodeControlStartupMode",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoChildOperatorRepairSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoEventRefreshStatusSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoHostSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoIdCount",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoPaneLinkSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoParentSourceSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoRefreshSummary",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoRequestContext",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoRequestedEventArgs",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoSafeTaskSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodePermissionDebugInfoTaskBindingSnapshot",
                "OpenCodeAvalonia.Controls.OpenCodeWorkspaceSelector",
            ],
            exported);
    }

    [Fact]
    public void PermissionDebugPublicHostHookSurfaceMatchesContract()
    {
        var controlType = typeof(OpenCodeControl);

        var eventInfo = controlType.GetEvent(
            nameof(OpenCodeControl.PermissionDebugInfoRequested),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotNull(eventInfo);
        Assert.Equal(typeof(EventHandler<OpenCodePermissionDebugInfoRequestedEventArgs>), eventInfo!.EventHandlerType);

        var parentHelper = controlType.GetMethod(
            nameof(OpenCodeControl.CreatePermissionDebugInfoParentSourceSnapshot),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(string)],
            modifiers: null);
        Assert.NotNull(parentHelper);
        Assert.Equal(typeof(OpenCodePermissionDebugInfoParentSourceSnapshot), parentHelper!.ReturnType);

        var eventRefreshHelper = controlType.GetMethod(
            nameof(OpenCodeControl.CreatePermissionDebugInfoEventRefreshStatusSnapshot),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(OpenCodePermissionDebugInfoRequestContext)],
            modifiers: null);
        Assert.NotNull(eventRefreshHelper);
        Assert.Equal(typeof(OpenCodePermissionDebugInfoEventRefreshStatusSnapshot), eventRefreshHelper!.ReturnType);

        var eventArgsMembers = typeof(OpenCodePermissionDebugInfoRequestedEventArgs)
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(member => member.MemberType is MemberTypes.Method or MemberTypes.Property)
            .Where(member => !member.Name.StartsWith("get_", StringComparison.Ordinal))
            .Select(member => member.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                nameof(OpenCodePermissionDebugInfoRequestedEventArgs.HostSnapshot),
                nameof(OpenCodePermissionDebugInfoRequestedEventArgs.Request),
                nameof(OpenCodePermissionDebugInfoRequestedEventArgs.SetHostSnapshot),
            ],
            eventArgsMembers);
    }

    [Fact]
    public void WorkspaceSelectorExposesNarrowReusableSurface()
    {
        var publicMembers = typeof(OpenCodeWorkspaceSelector)
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(member => member.MemberType is MemberTypes.Event or MemberTypes.Field or MemberTypes.Method or MemberTypes.Property)
            .Where(member => !member.Name.StartsWith("get_", StringComparison.Ordinal)
                             && !member.Name.StartsWith("set_", StringComparison.Ordinal)
                             && !member.Name.StartsWith("add_", StringComparison.Ordinal)
                             && !member.Name.StartsWith("remove_", StringComparison.Ordinal)
                             && !string.Equals(member.Name, "InitializeComponent", StringComparison.Ordinal))
            .Select(member => member.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                nameof(OpenCodeWorkspaceSelector.ApplyRequested),
                nameof(OpenCodeWorkspaceSelector.BrowseRequested),
                nameof(OpenCodeWorkspaceSelector.CanApply),
                nameof(OpenCodeWorkspaceSelector.CanApplyProperty),
                nameof(OpenCodeWorkspaceSelector.CanBrowse),
                nameof(OpenCodeWorkspaceSelector.CanBrowseProperty),
                nameof(OpenCodeWorkspaceSelector.CanCancel),
                nameof(OpenCodeWorkspaceSelector.CanCancelProperty),
                nameof(OpenCodeWorkspaceSelector.CanChange),
                nameof(OpenCodeWorkspaceSelector.CanChangeProperty),
                nameof(OpenCodeWorkspaceSelector.CanUseHome),
                nameof(OpenCodeWorkspaceSelector.CanUseHomeProperty),
                nameof(OpenCodeWorkspaceSelector.CancelRequested),
                nameof(OpenCodeWorkspaceSelector.ChangeRequested),
                nameof(OpenCodeWorkspaceSelector.CurrentPath),
                nameof(OpenCodeWorkspaceSelector.CurrentPathProperty),
                nameof(OpenCodeWorkspaceSelector.EditorPath),
                nameof(OpenCodeWorkspaceSelector.EditorPathProperty),
                nameof(OpenCodeWorkspaceSelector.FocusEditor),
                nameof(OpenCodeWorkspaceSelector.HomeRequested),
                nameof(OpenCodeWorkspaceSelector.IsEditing),
                nameof(OpenCodeWorkspaceSelector.IsEditingProperty),
                nameof(OpenCodeWorkspaceSelector.IsStatusError),
                nameof(OpenCodeWorkspaceSelector.IsStatusErrorProperty),
                nameof(OpenCodeWorkspaceSelector.StatusText),
                nameof(OpenCodeWorkspaceSelector.StatusTextProperty),
            ],
            publicMembers);
    }

    [Fact]
    public void FooterContentSlotIsNotPublicControlApi()
    {
        Assert.Null(typeof(OpenCodeControl).GetProperty("FooterContent"));
        Assert.Null(typeof(OpenCodeControl).GetField("FooterContentProperty"));
    }

    [Fact]
    public void OpenCodeControlPublicAvaloniaPropertiesRemainDirectProperties()
    {
        var propertyFields = typeof(OpenCodeControl)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => typeof(AvaloniaProperty).IsAssignableFrom(field.FieldType))
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                nameof(OpenCodeControl.AllowMonitorChildSessionApprovalActionsProperty),
                nameof(OpenCodeControl.AllowUserInputProperty),
                nameof(OpenCodeControl.DiagnosticsEnabledProperty),
                nameof(OpenCodeControl.FeatureTogglesProperty),
                nameof(OpenCodeControl.HasRecordedUserMessageProperty),
                nameof(OpenCodeControl.HasUnreadOperatorInputProperty),
                nameof(OpenCodeControl.HeaderContentProperty),
                nameof(OpenCodeControl.HeaderTitleProperty),
                nameof(OpenCodeControl.HostBridgeProperty),
                nameof(OpenCodeControl.InteractionModeProperty),
                nameof(OpenCodeControl.PersistenceOptionsProperty),
                nameof(OpenCodeControl.PlaceholderTextProperty),
                nameof(OpenCodeControl.RoutePendingRequestsToHostBridgeProperty),
                nameof(OpenCodeControl.RuntimeConfigurationProperty),
                nameof(OpenCodeControl.SessionProperty),
                nameof(OpenCodeControl.StartupModeProperty),
                nameof(OpenCodeControl.StorageRootProperty),
                nameof(OpenCodeControl.ToolbarContentProperty),
                nameof(OpenCodeControl.ToolbarDetailContentProperty),
                nameof(OpenCodeControl.WorkspacePathProperty),
            ],
            propertyFields.Select(field => field.Name));

        foreach (var field in propertyFields)
        {
            Assert.True(field.FieldType.IsGenericType, $"{field.Name} should keep its DirectProperty field type.");
            Assert.Equal(typeof(DirectProperty<,>), field.FieldType.GetGenericTypeDefinition());

            var property = (AvaloniaProperty)field.GetValue(null)!;
            Assert.Equal(field.Name[..^"Property".Length], property.Name);
        }
    }

    [Fact]
    public async Task OpenCodeControlPublicDirectPropertiesPreserveClrDefaults()
    {
        await _session.Dispatch(() =>
        {
            var control = new OpenCodeControl();

            Assert.Null(control.RuntimeConfiguration);
            Assert.Null(control.Session);
            Assert.Null(control.HostBridge);
            Assert.False(control.RoutePendingRequestsToHostBridge);
            Assert.Null(control.StorageRoot);
            Assert.Equal(OpenCodePersistenceOptions.Disabled, control.PersistenceOptions);
            Assert.True(control.AllowUserInput);
            Assert.False(control.AllowMonitorChildSessionApprovalActions);
            Assert.Equal(OpenCodeControlInteractionMode.Interactive, control.InteractionMode);
            Assert.False(control.HasRecordedUserMessage);
            Assert.False(control.HasUnreadOperatorInput);
            Assert.Empty(control.ChildSessions);
            Assert.Empty(control.SessionBoundTasks);
            Assert.Equal("Ask about your code, paste files/images, or attach context", control.PlaceholderText);
            Assert.Null(control.HeaderTitle);
            Assert.Null(control.HeaderContent);
            Assert.Null(control.ToolbarContent);
            Assert.Null(control.ToolbarDetailContent);
            Assert.True(control.DiagnosticsEnabled);
            Assert.Equal(OpenCodeFeatureToggles.Default, control.FeatureToggles);
            Assert.Equal(OpenCodeControlStartupMode.Automatic, control.StartupMode);
            Assert.False(string.IsNullOrWhiteSpace(control.WorkspacePath));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VisualAttachDetachAndRemountOwnTranscriptPresentationLifetime()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            var control = new OpenCodeControl { Session = session };
            Assert.Null(session.TranscriptPresentationOwner);

            var descriptor = CreateCompactionRegionDescriptor(
                "msg-start",
                "marker-1",
                1,
                1,
                "msg-summary",
                "summary");
            session.TranscriptBaseline = new OpenCodeTranscriptBaseline([descriptor]);

            var firstWindow = new Window { Content = control };
            firstWindow.Show();
            await WaitForLayoutAsync(4);
            Assert.Same(control, session.TranscriptPresentationOwner);
            Assert.Equal(1, session.TranscriptPresentationAttachCallCount);

            await session.SelectCompactionRegionAsync(descriptor);
            Assert.Equal(OpenCodeCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);

            firstWindow.Content = null;
            await WaitForLayoutAsync(4);
            Assert.Null(session.TranscriptPresentationOwner);
            Assert.Equal(1, session.TranscriptPresentationDetachCallCount);
            Assert.Equal(OpenCodeCompactionRegionBodyStatus.None, session.SelectedCompactionRegion.Status);

            var secondWindow = new Window { Content = control };
            secondWindow.Show();
            await WaitForLayoutAsync(4);
            Assert.Same(control, session.TranscriptPresentationOwner);
            Assert.Equal(2, session.TranscriptPresentationAttachCallCount);

            secondWindow.Close();
            firstWindow.Close();
            await WaitForLayoutAsync(4);
            Assert.Null(session.TranscriptPresentationOwner);
            Assert.Equal(2, session.TranscriptPresentationDetachCallCount);
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void SyntheticTranscriptProjectionKeysPreserveGeneratedValues()
    {
        Assert.StartsWith("oca-working:v2:", OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("work", "first-child"), StringComparison.Ordinal);
        Assert.StartsWith("oca-compacted:v2:", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId("work"), StringComparison.Ordinal);
        Assert.NotEqual(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("work:pre", "tail"),
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("work", "pre:tail"));
        Assert.Equal("v1:working|message:msg", OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey("msg"));
        Assert.Equal("v1:compaction-summary|message:msg", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey("msg"));
        Assert.Equal("v1:generated-context|message:msg|part:2", OpenCodeTranscriptProjectionKeys.CreateGeneratedContextExpansionKey("msg", 2));
        Assert.Equal("v1:reasoning|message:msg|part:3", OpenCodeTranscriptProjectionKeys.CreateReasoningExpansionKey("msg", 3));
        Assert.Equal("v2:tool|m:bXNn|c:Y2FsbC0x", OpenCodeTranscriptProjectionKeys.CreateToolCallExpansionKey("msg", "call-1"));
        Assert.Equal("v2:tool|m:dW5rbm93bg|o:4|n:YWJjZGVm", OpenCodeTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(string.Empty, 4, "abcdef"));
        Assert.Equal("msg:working", OpenCodeTranscriptProjectionKeys.CreateWorkingBlockKey("msg"));
        Assert.Equal("msg:compaction-summary", OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryBlockKey("msg"));
        Assert.Equal("msg:generated-context:2", OpenCodeTranscriptProjectionKeys.CreateGeneratedContextBlockKey("msg", 2));
        Assert.Equal("msg:text:2", OpenCodeTranscriptProjectionKeys.CreateTextBlockKey("msg", 2));
        Assert.Equal("msg:reasoning:2", OpenCodeTranscriptProjectionKeys.CreateReasoningBlockKey("msg", 2));
        Assert.Equal("msg:compaction:2", OpenCodeTranscriptProjectionKeys.CreateCompactionBlockKey("msg", 2));
        Assert.Equal("v2:child|m:bXNn|s:c2Vz", OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey("msg", "ses"));
        Assert.NotEqual(
            OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey("message:child", "session"),
            OpenCodeTranscriptProjectionKeys.CreateChildSessionBlockKey("message", "child:session"));
        Assert.Equal("msg:file:2", OpenCodeTranscriptProjectionKeys.CreateFileBlockKey("msg", 2));
        Assert.Equal("msg:protocol-notice", OpenCodeTranscriptProjectionKeys.CreateProtocolNoticeBlockKey("msg"));
        Assert.Equal("copy-reasoning", OpenCodeTranscriptProjectionKeys.CopyReasoningAction);
        Assert.Equal("copy-tool-input", OpenCodeTranscriptProjectionKeys.CopyToolInputAction);
        Assert.Equal("copy-tool-output", OpenCodeTranscriptProjectionKeys.CopyToolOutputAction);
        Assert.Equal("copy-tool-error", OpenCodeTranscriptProjectionKeys.CopyToolErrorAction);
        Assert.True(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|c:Y2FsbC0x"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:|c:Y2FsbC0x"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|c:Y2FsbC0x="));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:-1|n:YmFzaA"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:01|n:YmFzaA"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:1|n:"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:tool|message:msg|call:call-1"));
        Assert.True(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey(
            OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(
                OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId("msg", "span"))));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:working|message:msg"));
        Assert.True(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:generated-context|message:msg|part:2"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:compaction-summary|message:msg"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:reasoning|message:msg|part:3"));
        Assert.False(OpenCodeTranscriptProjectionKeys.IsPersistentExpansionKey("v1:unknown|message:msg"));
    }

    [Fact]
    public void ControlAdvancedEscapeHatchesAreEditorBrowsableAdvanced()
    {
        AssertEditorBrowsable(typeof(OpenCodeControl).GetField(nameof(OpenCodeControl.SessionProperty))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.Session))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.StageContextAsync), [typeof(OpenCodeStagedContext), typeof(CancellationToken)])!,
            EditorBrowsableState.Advanced);
    }

    [Fact]
    public void ControlMainlineApiRemainsEditorBrowsableByDefault()
    {
        MemberInfo[] members =
        [
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.RuntimeConfiguration))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.AllowMonitorChildSessionApprovalActions))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.AllowUserInput))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.InteractionMode))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HasRecordedUserMessage))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.PlaceholderText))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HeaderTitle))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HeaderContent))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ToolbarContent))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ToolbarDetailContent))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.StorageRoot))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.PersistenceOptions))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.HostBridge))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.RoutePendingRequestsToHostBridge))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.DiagnosticsEnabled))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.FeatureToggles))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.StartupMode))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.WorkspacePath))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ActiveSessionId))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ChildSessions))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.ChildTaskLifecycles))!,
            typeof(OpenCodeControl).GetProperty(nameof(OpenCodeControl.SessionBoundTasks))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.StartAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ShutdownAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ResetAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SubmitPromptAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SubmitActiveRunFollowUpAsync), [typeof(OpenCodePromptSubmission), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.AppendVisibleContextAsync), [typeof(OpenCodeVisibleContext), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.GetDraftText))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.CancelCurrentRunAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.RetryLastTurnAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.FocusComposer))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetModelAsync), [typeof(OpenCodeModelSelection), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetVariantAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.SetAgentAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteCommandAsync), [typeof(OpenCodeCommandInvocation), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteShellCommandAsync), [typeof(OpenCodeShellCommandInvocation), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteRuntimeActionAsync), [typeof(OpenCodeRuntimeActionKind), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExecuteRuntimeActionAsync), [typeof(OpenCodeRuntimeActionInvocation), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.DrainPresentationAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ExportSessionSnapshotAsync))!,
            typeof(OpenCodeControl).GetMethod(nameof(OpenCodeControl.ImportSessionSnapshotAsync), [typeof(OpenCodeSessionSnapshot), typeof(CancellationToken)])!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.PromptSubmitted))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.StartupRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.RecordedUserMessageStateChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.CancelRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ExternalOpenRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.SessionStateChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.MessageInvoked))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ApprovalRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.PendingInteractionStateChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.SessionNavigationRequested))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ChildSessionsChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ChildTaskLifecyclesChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.TaskStarted))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.TaskFinished))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.UnreadOperatorInputStateChanged))!,
            typeof(OpenCodeControl).GetEvent(nameof(OpenCodeControl.ErrorRaised))!,
        ];

        foreach (var member in members)
        {
            Assert.Null(member.GetCustomAttribute<EditorBrowsableAttribute>());
        }
    }

    [Fact]
    public async Task ChildSessionsChangedPublishesDeterministicControlOutput()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", null);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var observed = new List<IReadOnlyList<OpenCodeSessionReference>>();
            control.ChildSessionsChanged += (_, args) => observed.Add(args.ChildSessions);

            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };
            session.RaiseChanged(OpenCodeSessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            var published = Assert.Single(observed.Where(items => items.Count == 1));
            Assert.Same(child, Assert.Single(published));
            Assert.Equal(["child-1"], control.ChildSessions.Select(reference => reference.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildSessionsChangedPublishesMetadataUpdatesForSameSessionIds()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var observed = new List<IReadOnlyList<OpenCodeSessionReference>>();
            control.ChildSessionsChanged += (_, args) => observed.Add(args.ChildSessions);

            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [new OpenCodeSessionReference("child-1", "parent-1", "Old", null, "agent-a", new OpenCodeModelSelection("provider", "model-a"), "msg-1", null)],
            };
            session.RaiseChanged(OpenCodeSessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            session.Capabilities = session.Capabilities with
            {
                ChildSessions = [new OpenCodeSessionReference("child-1", "parent-1", "New", null, "agent-b", new OpenCodeModelSelection("provider", "model-b"), "msg-1", null)],
            };
            session.RaiseChanged(OpenCodeSessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            Assert.Equal(2, observed.Count(items => items.Count == 1));
            var latest = Assert.Single(observed.Last());
            Assert.Equal("New", latest.Title);
            Assert.Equal("agent-b", latest.Agent);
            Assert.Equal("model-b", latest.Model!.ModelId);
            Assert.Equal("New", Assert.Single(control.ChildSessions).Title);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void ToolActivityPresentationFingerprintCoversOrderingAndProvenanceFields()
    {
        var session = FakeSession.CreateReady("parent-1");
        var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-1", "tool-1")
        {
            TaskOrigin = new OpenCodeTaskOrigin("parent-1", "msg-1", "tool-1", "child-1", "agent", false)
            {
                AgentProvenance = OpenCodeTaskOriginAgentProvenance.Valid,
            },
        };
        session.SetToolActivitiesForTest(
        [
            new OpenCodeToolActivity("tool-1", "task", OpenCodeToolStatus.Running, "title", "summary", DateTimeOffset.UnixEpoch)
            {
                SourceMessageId = "msg-1",
            },
        ]);
        session.ChildTaskLifecycles =
        [
            new OpenCodeChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UnixEpoch)
            {
                Authority = OpenCodeTaskBindingAuthority.ExactLiveOrigin,
                OriginAgent = "agent",
                OriginAgentProvenance = OpenCodeTaskOriginAgentProvenance.Valid,
                InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Valid,
                OriginBackground = false,
                InputClassification = OpenCodeTaskInputClassification.Fresh,
            },
        ];
        var method = typeof(OpenCodeControl).GetMethod(
            "CreateToolActivityPresentationFingerprint",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        string Capture() => Assert.IsType<string>(method.Invoke(null, [session]));

        var baseline = Capture();
        Assert.Equal(baseline, Capture());
        session.SetToolActivitiesForTest([session.ToolActivities[0] with { SourceMessageId = "msg-2" }]);
        var sourceChanged = Capture();
        session.SetToolActivitiesForTest([session.ToolActivities[0] with { Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) }]);
        var timestampChanged = Capture();
        session.ChildTaskLifecycles = [session.ChildTaskLifecycles[0] with { OriginAgentProvenance = OpenCodeTaskOriginAgentProvenance.Absent }];
        var provenanceChanged = Capture();
        session.ChildTaskLifecycles =
        [
            session.ChildTaskLifecycles[0] with
            {
                ChildSession = child with
                {
                    TaskOrigin = child.TaskOrigin! with { AgentProvenance = OpenCodeTaskOriginAgentProvenance.Absent },
                },
            },
        ];
        var nestedProvenanceChanged = Capture();

        Assert.NotEqual(baseline, sourceChanged);
        Assert.NotEqual(sourceChanged, timestampChanged);
        Assert.NotEqual(timestampChanged, provenanceChanged);
        Assert.NotEqual(provenanceChanged, nestedProvenanceChanged);
    }

    [Fact]
    public async Task ChildTaskLifecyclesChangedPublishesGenericTaskFacts()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new OpenCodeChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var observed = new List<IReadOnlyList<OpenCodeChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var published = Assert.Single(observed.Where(items => items.Count == 1));
            Assert.Same(lifecycle, Assert.Single(published));
            Assert.Equal(["child-1"], control.ChildTaskLifecycles.Select(item => item.ChildSession.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildTaskLifecyclesChangedPublishesThreeActiveTaskFactsWithoutCap()
    {
        await _session.Dispatch(async () =>
        {
            var lifecycles = Enumerable.Range(1, 3)
                .Select(index =>
                {
                    var child = new OpenCodeSessionReference($"child-{index}", "parent-1", $"Child {index}", null, "agent", new OpenCodeModelSelection("provider", "model"), $"msg-{index}", $"tool-{index}");
                    return new OpenCodeChildTaskLifecycle(child, "parent-1", $"msg-{index}", $"tool-{index}", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
                })
                .ToArray();
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var observed = new List<IReadOnlyList<OpenCodeChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = lifecycles;
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var published = Assert.Single(observed.Where(items => items.Count == 3));
            Assert.Equal(["child-1", "child-2", "child-3"], published.Select(item => item.ChildSession.SessionId).ToArray());
            Assert.Equal(["child-1", "child-2", "child-3"], control.ChildTaskLifecycles.Select(item => item.ChildSession.SessionId).ToArray());
            Assert.All(control.ChildTaskLifecycles, lifecycle => Assert.Equal(OpenCodeToolStatus.Running, lifecycle.Status));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildTaskLifecyclesChangedDoesNotRepublishTimestampOnlyChanges()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new OpenCodeChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Completed, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var observed = new List<IReadOnlyList<OpenCodeChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.ChildTaskLifecycles = [lifecycle with { Timestamp = lifecycle.Timestamp.AddSeconds(30) }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Equal(1, observed.Count(items => items.Count == 1));
            Assert.Equal(lifecycle.Timestamp, Assert.Single(control.ChildTaskLifecycles).Timestamp);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildTaskLifecyclesChangedPublishesDefensiveReadOnlySnapshots()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", new OpenCodeModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new OpenCodeChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            IReadOnlyList<OpenCodeChildTaskLifecycle>? eventSnapshot = null;
            control.ChildTaskLifecyclesChanged += (_, args) => eventSnapshot = args.ChildTaskLifecycles;

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var propertySnapshot = control.ChildTaskLifecycles;
            Assert.NotNull(eventSnapshot);
            Assert.IsNotType<OpenCodeChildTaskLifecycle[]>(propertySnapshot);
            Assert.IsNotType<OpenCodeChildTaskLifecycle[]>(eventSnapshot!);
            Assert.True(Assert.IsAssignableFrom<IList<OpenCodeChildTaskLifecycle>>(propertySnapshot).IsReadOnly);
            Assert.True(Assert.IsAssignableFrom<IList<OpenCodeChildTaskLifecycle>>(eventSnapshot!).IsReadOnly);

            var source = new[] { lifecycle };
            var args = new OpenCodeControl.OpenCodeChildTaskLifecyclesChangedEventArgs(source);
            source[0] = lifecycle with
            {
                ChildSession = child with { SessionId = "mutated-child" },
            };

            Assert.Equal("child-1", Assert.Single(args.ChildTaskLifecycles).ChildSession.SessionId);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionBoundTaskEventsWaitForChildSessionAndPublishParentToolFacts()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", "Investigate", "agent", new OpenCodeModelSelection("provider", "model"), "msg-task", "tool-1");
            var runningLifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var started = new List<OpenCodeSessionBoundTask>();
            var finished = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);
            Assert.Empty(started);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Pending, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.ChildTaskLifecycles = [runningLifecycle with { Status = OpenCodeToolStatus.Pending }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(started);
            Assert.Equal(OpenCodeToolStatus.Pending, Assert.Single(control.SessionBoundTasks).Status);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.ChildTaskLifecycles = [runningLifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var startedTask = Assert.Single(started);
            Assert.Equal("parent-1", startedTask.ParentSessionId);
            Assert.Equal("msg-task", startedTask.SourceMessageId);
            Assert.Equal("tool-1", startedTask.ToolCallId);
            Assert.Equal("child-1", startedTask.ChildSession.SessionId);
            Assert.Equal(OpenCodeToolStatus.Running, startedTask.Status);
            Assert.Equal("Explore", startedTask.Title);
            Assert.Equal("{\"prompt\":\"inspect\"}", startedTask.Input);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Completed, "Explore", "{\"prompt\":\"inspect\"}", "done", null)];
            session.ChildTaskLifecycles = [runningLifecycle with { Status = OpenCodeToolStatus.Completed }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var finishedTask = Assert.Single(finished);
            Assert.Equal(OpenCodeToolStatus.Completed, finishedTask.Status);
            Assert.Equal("done", finishedTask.Output);
            Assert.Null(finishedTask.ErrorText);
            Assert.Single(control.SessionBoundTasks);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ExactSuppliedTaskProjectsAuthorizedActivityWithoutPublishingTaskEvents()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var pending = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Pending, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Pending, "Work", "input", null, null)];
            session.ChildTaskLifecycles = [pending];
            var control = new OpenCodeControl();
            var started = new List<OpenCodeSessionBoundTask>();
            var finished = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            control.Session = session;
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Empty(started);
            Assert.Equal(OpenCodeToolStatus.Pending, Assert.Single(control.SessionBoundTasks).Status);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Work", "input", null, null)];
            var summary = new OpenCodeTaskActivitySummary(
                "glob",
                OpenCodeToolStatus.Running,
                "Current resumed turn",
                DateTimeOffset.UtcNow);
            session.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>
            {
                [new OpenCodeSessionBoundTaskKey("parent-1", "msg-task", "tool-1")] = summary,
            };
            session.ChildTaskLifecycles =
            [
                pending with
                {
                    Status = OpenCodeToolStatus.Running,
                    InputClassification = OpenCodeTaskInputClassification.Supplied,
                },
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Empty(started);
            Assert.Empty(finished);
            var unauthorized = Assert.Single(control.SessionBoundTasks);
            Assert.Equal(OpenCodeTaskInputClassification.Supplied, unauthorized.InputClassification);
            Assert.Null(unauthorized.ActivitySummary);

            var authorizedLifecycle = session.ChildTaskLifecycles[0] with { };
            SetAnyProperty(authorizedLifecycle, "ChildTurnMessageId", "child-turn-1");
            SetAnyProperty(authorizedLifecycle, "InvocationActivityAuthorized", true);
            session.ChildTaskLifecycles = [authorizedLifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var authorized = Assert.Single(control.SessionBoundTasks);
            Assert.Equal(summary, authorized.ActivitySummary);
            Assert.Empty(started);
            Assert.Empty(finished);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VerifiedCompletedReceiptFinishesPreviouslyStartedTaskWithoutNavigation()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var started = new List<OpenCodeSessionBoundTask>();
            var finished = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Work", "input", null, null)];
            session.ChildTaskLifecycles = [running];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Completed, "Work", "input", "done", null)];
            session.ChildTaskLifecycles =
            [
                running with
                {
                    Status = OpenCodeToolStatus.Completed,
                    Authority = OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt,
                    ChildSession = new OpenCodeSessionReference(string.Empty, "parent-1", null, null, null, null, "msg-task", "tool-1"),
                    VerifiedDescription = "frozen work",
                },
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Single(started);
            var completed = Assert.Single(finished);
            Assert.Equal(OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt, completed.Authority);
            Assert.False(completed.CanNavigate);
            Assert.Equal(string.Empty, completed.ChildSession.SessionId);
            Assert.Equal("frozen work", completed.VerifiedDescription);
            var publishedReceipt = Assert.Single(control.ChildTaskLifecycles);
            Assert.Equal(OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt, publishedReceipt.Authority);
            Assert.Equal(string.Empty, publishedReceipt.ChildSession.SessionId);
            Assert.Equal("msg-task", publishedReceipt.SourceMessageId);
            Assert.Equal(completed, Assert.Single(control.SessionBoundTasks));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ControlDiagnosticsTokenizeChildSessionPartIdentifiers()
    {
        await _session.Dispatch(async () =>
        {
            const string sentinel = "ordinary-control-child-sentinel";
            var session = FakeSession.CreateReady("parent-1");
            session.Messages =
            [
                CreateTestMessage(
                    "message-child",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeChildSessionMessagePart(new OpenCodeSessionReference(sentinel, "parent-1", null, null, null, null, null, null))]),
            ];
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions());
            var childPart = Assert.Single(Assert.Single(diagnostics.Messages).Parts);

            Assert.Equal("child-session", childPart.Kind);
            Assert.StartsWith("childSession:", childPart.ChildSessionId, StringComparison.Ordinal);
            Assert.DoesNotContain(sentinel, System.Text.Json.JsonSerializer.Serialize(diagnostics), StringComparison.Ordinal);
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CanonicalWhitespaceTaskAndEffectiveClassificationDriveEventsNavigationAndMalformedProvenanceExclusion()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "general", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow) with
            {
                OriginAgentProvenance = OpenCodeTaskOriginAgentProvenance.Valid,
                InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Valid,
            };
            var source = new OpenCodeToolMessagePart("tool-1", "  TaSk  ", OpenCodeToolStatus.Running, "Work", null, null)
            {
                PresentationFacts = new OpenCodeToolPresentationFacts
                {
                    Description = "work",
                    SubagentType = " GENERAL ",
                    InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Valid,
                    Background = false,
                    TaskInputClassification = OpenCodeTaskInputClassification.Fresh,
                },
            };
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [source])];
            session.ChildTaskLifecycles = [lifecycle];
            var control = new OpenCodeControl();
            var started = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.Session = session;
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var exact = Assert.Single(control.SessionBoundTasks);
            Assert.True(exact.CanNavigate);
            Assert.Equal(OpenCodeTaskInputClassification.Fresh, exact.InputClassification);
            Assert.Single(started);

            session.ChildTaskLifecycles = [lifecycle with { Authority = OpenCodeTaskBindingAuthority.Inferred }];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.ChildTaskLifecycles = [lifecycle with { OriginBackground = true }];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.True(Assert.Single(control.SessionBoundTasks).CanNavigate);
            Assert.Single(started); // Promotion does not create a second invocation.

            session.ChildTaskLifecycles = [lifecycle with { InputClassification = OpenCodeTaskInputClassification.Supplied }];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.ChildTaskLifecycles = [lifecycle with { InputClassification = OpenCodeTaskInputClassification.Unknown }];
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Equal(OpenCodeTaskInputClassification.Fresh, Assert.Single(control.SessionBoundTasks).InputClassification);

            session.Messages =
            [
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant,
                [
                    source with
                    {
                        PresentationFacts = source.PresentationFacts! with
                        {
                            SubagentType = null,
                            InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Malformed,
                        },
                    },
                ]),
            ];
            session.ChildTaskLifecycles = [lifecycle with { InputAgentProvenance = OpenCodeTaskInputAgentProvenance.Malformed }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ToolActivitySyncUsesOneCaptureForTaskObservationAndPresentation(bool visible)
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            await using var mounted = MountControlForPresentation(control, session);
            await WaitForTranscriptAsync(control);
            control.IsVisible = visible;
            await WaitForLayoutAsync(4);

            var child = new OpenCodeSessionReference("child-1", session.SessionId, "Child", null, "general", null, "msg-task", "tool-1");
            var message = CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Work", "input", null, null);
            var lifecycle = CreateExactTaskLifecycle(child, session.SessionId, message.Id, "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var captures = 0;
            var started = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            session.OnCaptureTranscriptInput = first =>
            {
                // A separate recapture or a live getter can see a different generation.
                if (++captures != 1)
                    return first;
                return first with
                {
                    Messages = [message],
                    Baseline = new OpenCodeTranscriptBaseline([])
                    {
                        CurrentRows = [new(message.Id, OpenCodeTranscriptSemanticRowKind.Ordinary, message)],
                    },
                    ChildTasks = [lifecycle],
                };
            };
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Equal(0, captures); // An unchanged host tool-only event is still suppressed.

            session.SetToolActivitiesForTest([new("tool-1", "task", OpenCodeToolStatus.Running, "Work", null, message.CreatedAt) { SourceMessageId = message.Id }]);
            session.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            if (visible)
                await WaitForTranscriptAsync(control);

            Assert.Equal(1, captures);
            Assert.Same(lifecycle, Assert.Single(control.ChildTaskLifecycles));
            var task = Assert.Single(control.SessionBoundTasks);
            Assert.Equal(child.SessionId, task.ChildSession.SessionId);
            Assert.Equal(task, Assert.Single(started));
            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Equal(child.SessionId, Assert.Single(viewModel.ActiveToolActivityChips).ChildSession?.SessionId);
            if (visible)
            {
                var tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
                Assert.True(tool.CanOpenChildSession);
                Assert.Equal(child.SessionId, tool.ChildSessionNavigationTarget!.SessionId);
            }
            else
            {
                Assert.Empty(ReadViewModelMessages(control));
            }

            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DuplicateParentTaskToolIdentityFailsClosed()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var message = CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "First", "input", null, null);
            var tool = Assert.IsType<OpenCodeToolMessagePart>(Assert.Single(message.Parts));
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var started = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            session.Messages =
            [
                message with
                {
                    Parts = new OpenCodeMessagePart[] { tool, tool with { Title = "Conflicting duplicate" } },
                },
            ];
            session.ChildTaskLifecycles = [lifecycle];

            window.Show();
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.Empty(started);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages =
            [
                message with
                {
                    Parts = new OpenCodeMessagePart[]
                    {
                        tool with { Status = OpenCodeToolStatus.Completed, Title = "First updated", Summary = "first result" },
                        tool with { Status = OpenCodeToolStatus.Running, Title = "Second updated", Summary = "second result" },
                    },
                },
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(
                () =>
                {
                    var renderedMessages = ReadViewModelMessages(control).ToArray();
                    return renderedMessages.Length == 1
                           && ReadTranscriptBlocks(renderedMessages[0]).All(block =>
                               ReadProperty<string>(ReadProperty<object>(block, "Tool"), "Title").Contains("updated", StringComparison.OrdinalIgnoreCase));
                },
                TimeSpan.FromSeconds(2));

            var renderedTools = ReadTranscriptBlocks(Assert.Single(ReadViewModelMessages(control)))
                .Select(block => ReadProperty<object>(block, "Tool"))
                .ToArray();
            Assert.Equal(["First updated", "Second updated"], renderedTools.Select(rendered => ReadProperty<string>(rendered, "Title")).ToArray());
            Assert.Empty(started);
            Assert.Empty(control.SessionBoundTasks);
            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionBoundTaskDuplicateStartsUpdateSnapshotWithoutRepromotingEvent()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var started = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "First", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Second", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle with { ChildSession = child with { Title = "Child updated" } }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Single(started);
            Assert.Equal("Second", Assert.Single(control.SessionBoundTasks).Title);
            Assert.Equal("Child updated", Assert.Single(control.SessionBoundTasks).ChildSession.Title);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionBoundTaskTransientDisappearanceDoesNotReRaiseStarted()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var started = new List<OpenCodeSessionBoundTask>();
            var finished = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "First", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.ChildTaskLifecycles = [];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Running, "Restored", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle with { ChildSession = child with { Title = "Child restored" } }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", OpenCodeToolStatus.Completed, "Restored", "input", "done", null)];
            session.ChildTaskLifecycles = [lifecycle with { Status = OpenCodeToolStatus.Completed }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Single(started);
            Assert.Single(finished);
            Assert.Equal("Restored", Assert.Single(control.SessionBoundTasks).Title);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionBoundTasksPreserveTranscriptTaskOrderForSameTimestamps()
    {
        await _session.Dispatch(async () =>
        {
            var timestamp = DateTimeOffset.UtcNow;
            var childLaterInTranscript = new OpenCodeSessionReference("child-later", "parent-1", "Later", null, "agent", null, "msg-a", "tool-a");
            var childFirstInTranscript = new OpenCodeSessionReference("child-first", "parent-1", "First", null, "agent", null, "msg-z", "tool-z");
            var session = FakeSession.CreateReady("parent-1");
            var control = new OpenCodeControl { Session = session };
            var started = new List<OpenCodeSessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);

            session.Messages =
            [
                CreateTaskMessage("msg-z", "tool-z", OpenCodeToolStatus.Running, "First in transcript", "input-z", null, null),
                CreateTaskMessage("msg-a", "tool-a", OpenCodeToolStatus.Running, "Later in transcript", "input-a", null, null),
            ];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(childLaterInTranscript, "parent-1", "msg-a", "tool-a", OpenCodeToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(childFirstInTranscript, "parent-1", "msg-z", "tool-z", OpenCodeToolStatus.Running, timestamp),
            ];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Equal(["child-first", "child-later"], control.SessionBoundTasks.Select(task => task.ChildSession.SessionId).ToArray());
            Assert.Equal(["child-first", "child-later"], started.Select(task => task.ChildSession.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    private static OpenCodeMessage CreateTaskMessage(string messageId, string toolCallId, OpenCodeToolStatus status, string? title, string? input, string? output, string? error)
    {
        return new OpenCodeMessage(
            messageId,
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [new OpenCodeToolMessagePart(toolCallId, "task", status, title, output, error) { Input = input }],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);
    }

    private static (OpenCodeSessionReference Child, OpenCodeChildTaskLifecycle Lifecycle, OpenCodeMessage Message) CreateBoundTaskFacts(
        int index,
        OpenCodeToolStatus status,
        string parentSessionId = "parent-1",
        string? title = null,
        string? output = null,
        string? error = null)
    {
        var messageId = $"msg-task-{index}";
        var toolCallId = $"tool-task-{index}";
        var child = new OpenCodeSessionReference(
            $"child-{index}",
            parentSessionId,
            title ?? $"Child {index}",
            null,
            "agent",
            null,
            messageId,
            toolCallId);
        return (
            child,
            CreateExactTaskLifecycle(child, parentSessionId, messageId, toolCallId, status, DateTimeOffset.UtcNow.AddTicks(index)),
            CreateTaskMessage(messageId, toolCallId, status, title ?? $"Child {index}", $"input-{index}", output, error));
    }

    [Fact]
    public async Task ActiveTaskChipFailsClosedWhenSessionBoundTaskIsAmbiguous()
    {
        await _session.Dispatch(async () =>
        {
            var childA = new OpenCodeSessionReference("child-a", "parent-1", "Child A", null, "agent", null, "msg-task", "tool-task");
            var childB = new OpenCodeSessionReference("child-b", "parent-1", "Child B", null, "agent", null, "msg-task", "tool-task");
            var timestamp = DateTimeOffset.UtcNow;
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", OpenCodeToolStatus.Running, "Ambiguous", "input", null, null)];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(childA, "parent-1", "msg-task", "tool-task", OpenCodeToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(childB, "parent-1", "msg-task", "tool-task", OpenCodeToolStatus.Running, timestamp.AddTicks(1)),
            ];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [childA, childB],
            };

            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Empty(control.SessionBoundTasks);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.Equal("task", chip.ToolName);
            Assert.False(chip.CanOpenChildSession);
            Assert.True(chip.IsStatusOnly);
            Assert.Null(chip.ChildSession);
            Assert.Equal(["child-a", "child-b"], control.ChildSessions.Select(reference => reference.SessionId).Order(StringComparer.Ordinal).ToArray());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveTaskChipUsesDeduplicatedSessionBoundTaskTarget()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-task");
            var timestamp = DateTimeOffset.UtcNow;
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", OpenCodeToolStatus.Running, "Duplicate", "input", null, null)];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-task", OpenCodeToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(child with { Title = "Child updated" }, "parent-1", "msg-task", "tool-task", OpenCodeToolStatus.Running, timestamp.AddTicks(1)),
            ];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };

            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            var publicTask = Assert.Single(control.SessionBoundTasks);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.Equal("child-1", publicTask.ChildSession.SessionId);
            Assert.Equal("Child updated", publicTask.ChildSession.Title);
            Assert.True(chip.CanOpenChildSession);
            Assert.Equal("child-1", chip.ChildSession!.SessionId);
            Assert.Equal("Child updated", chip.ChildSession.Title);
            Assert.Equal("Open child session for task", chip.AutomationName);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveToolsRemainSingleSurfaceWhilePreservingCumulativeChildSessionOutputs()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child", output: "partial output");
            var completed = CreateBoundTaskFacts(2, OpenCodeToolStatus.Completed, title: "Completed child", output: "done");
            var errored = CreateBoundTaskFacts(3, OpenCodeToolStatus.Error, title: "Errored child", error: "failed");
            var rawOnly = new OpenCodeSessionReference("child-raw", "parent-1", "Raw only", null, null, null, "msg-raw", "tool-raw");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message, completed.Message, errored.Message];
            session.ChildTaskLifecycles = [running.Lifecycle, completed.Lifecycle, errored.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child, completed.Child, errored.Child, rawOnly],
            };
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Equal(["child-1", "child-2", "child-3", "child-raw"], control.ChildSessions.Select(reference => reference.SessionId).Order(StringComparer.Ordinal).ToArray());
            Assert.Equal(4, viewModel.ChildSessions.Count);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.Equal("task", chip.ToolName);
            Assert.Equal("Running", chip.StatusText);
            Assert.True(chip.CanOpenChildSession);
            Assert.Equal("child-1", chip.ChildSession!.SessionId);
            Assert.Equal("partial output", Assert.Single(control.SessionBoundTasks.Where(task => task.IsActive)).Output);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveTaskChipClearsOnTranscriptTransitionWithoutCapabilitiesChange()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Equal("child-1", Assert.Single(viewModel.ActiveToolActivityChips).ChildSession!.SessionId);

            session.Messages = [CreateTaskMessage("msg-task-1", "tool-task-1", OpenCodeToolStatus.Completed, "Running child", "input-1", "done", null)];
            session.ChildTaskLifecycles = [running.Lifecycle with { Status = OpenCodeToolStatus.Completed }];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Empty(viewModel.ActiveToolActivityChips);
            Assert.Equal(["child-1"], control.ChildSessions.Select(reference => reference.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SessionMenuDoesNotRenderDuplicateActiveChildTaskSection()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new OpenCodeControl { Session = session };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.Null(control.FindControl<ItemsControl>("ChildSessionItems"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "Active child tasks");
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "Active tools");
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NavigableActiveTaskChipRaisesChildSessionNavigation()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            OpenCodeSessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var items = control.FindControl<ItemsControl>("ToolActivityItems");
            Assert.NotNull(items);
            var chip = Assert.Single(Assert.IsAssignableFrom<IEnumerable<OpenCodeToolActivityChipViewItem>>(items!.ItemsSource));
            Assert.True(chip.CanOpenChildSession);
            var open = new Button { CommandParameter = chip.ChildSession };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(request);
            Assert.Equal("child-1", request!.Target.SessionId);
            Assert.Equal(OpenCodeSessionNavigationDirection.Specific, request.Direction);
            Assert.Equal("child-session", request.Source);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveTaskChipWithoutDeterministicTargetDoesNotAdvertiseNavigation()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", OpenCodeToolStatus.Running, "Pending child", "input", null, null)];
            var control = new OpenCodeControl { Session = session };
            OpenCodeSessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.False(chip.CanOpenChildSession);
            Assert.True(chip.IsStatusOnly);
            Assert.Null(chip.ChildSession);
            Assert.Equal("task Running", chip.AutomationName);

            var open = new Button { CommandParameter = chip.ChildSession };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Null(request);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveTaskChipWithMismatchedChildSessionFactsFailsClosed()
    {
        await _session.Dispatch(async () =>
        {
            var child = new OpenCodeSessionReference("child-1", "parent-1", "Child", null, "agent", null, "other-message", "tool-task");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", OpenCodeToolStatus.Running, "Child", "input", null, null)];
            session.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-task", OpenCodeToolStatus.Running, DateTimeOffset.UtcNow)];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Empty(control.SessionBoundTasks);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.False(chip.CanOpenChildSession);
            Assert.Null(chip.ChildSession);
            Assert.Equal(["child-1"], control.ChildSessions.Select(reference => reference.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ActiveToolActivitiesWithSameCallIdRemainDistinctBySourceMessage()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady();
            session.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            session.Capabilities = session.Capabilities with { SupportsTaskProgress = true };
            session.SetToolActivitiesForTest(
            [
                new OpenCodeToolActivity("shared-call", "bash", OpenCodeToolStatus.Running, "First", null, DateTimeOffset.UtcNow)
                {
                    SourceMessageId = "message:first",
                },
                new OpenCodeToolActivity("shared-call", "read", OpenCodeToolStatus.Running, "Second", null, DateTimeOffset.UtcNow.AddTicks(1))
                {
                    SourceMessageId = "message",
                },
            ]);
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Equal(2, viewModel.ActiveToolActivityChips.Count);
            Assert.Contains(viewModel.ActiveToolActivityChips, chip => chip.SourceMessageId == "message:first" && chip.ToolCallId == "shared-call");
            Assert.Contains(viewModel.ActiveToolActivityChips, chip => chip.SourceMessageId == "message" && chip.ToolCallId == "shared-call");
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NonTaskActiveToolChipRemainsStatusOnly()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateToolOnlyTranscript(OpenCodeToolStatus.Running);
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.Equal("bash", chip.ToolName);
            Assert.False(chip.CanOpenChildSession);
            Assert.True(chip.IsStatusOnly);
            Assert.Null(chip.ChildSession);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task LateChildSessionTargetArrivalUpdatesActiveTaskChipNavigation()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            var control = new OpenCodeControl { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.False(Assert.Single(viewModel.ActiveToolActivityChips).CanOpenChildSession);

            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            session.RaiseChanged(OpenCodeSessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.True(chip.CanOpenChildSession);
            Assert.Equal("child-1", chip.ChildSession!.SessionId);

            session.ChildTaskLifecycles = [];
            session.RaiseChanged(OpenCodeSessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.False(chip.CanOpenChildSession);
            Assert.Null(chip.ChildSession);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(OpenCodeToolStatus.Completed)]
    [InlineData(OpenCodeToolStatus.Error)]
    public async Task FinishedTranscriptTaskDetailShowsOpenChildSessionAction(OpenCodeToolStatus status)
    {
        await _session.Dispatch(async () =>
        {
            var facts = CreateBoundTaskFacts(1, status, title: "Finished child", output: status == OpenCodeToolStatus.Completed ? "done" : null, error: status == OpenCodeToolStatus.Error ? "failed" : null);
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [facts.Message];
            session.ChildTaskLifecycles = [facts.Lifecycle];
            var control = new OpenCodeControl { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            OpenCodeSessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;
            await WaitUntilAsync(() => Assert.IsType<OpenCodeControlViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Empty(viewModel.ActiveToolActivityChips);
            var tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
            Assert.True(tool.CanOpenChildSession);
            Assert.Equal("child-1", tool.ChildSessionNavigationTarget!.SessionId);

            var open = new Button { CommandParameter = tool.ChildSessionNavigationTarget };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.NotNull(request);
            Assert.Equal("child-1", request!.Target.SessionId);
            Assert.Equal("child-session", request.Source);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptTaskDetailWithoutDeterministicTargetOmitsOpenChildSessionAction()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", OpenCodeToolStatus.Completed, "Finished", "input", "done", null)];
            var control = new OpenCodeControl { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<OpenCodeControlViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            var tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
            Assert.False(tool.CanOpenChildSession);
            Assert.Null(tool.ChildSessionNavigationTarget);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptTaskDetailNavigationTargetUpdatesAcrossCacheAndSessionSwitch()
    {
        await _session.Dispatch(async () =>
        {
            var completed = CreateBoundTaskFacts(1, OpenCodeToolStatus.Completed, title: "Completed child", output: "done");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [completed.Message];
            var control = new OpenCodeControl { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<OpenCodeControlViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            var tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
            Assert.False(tool.CanOpenChildSession);

            session.ChildTaskLifecycles = [completed.Lifecycle];
            session.RaiseChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity);
            await WaitUntilAsync(
                () => Assert.Single(Assert.Single(viewModel.Messages).ToolSegments).CanOpenChildSession,
                TimeSpan.FromSeconds(2));

            tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
            Assert.True(tool.CanOpenChildSession);
            Assert.Equal("child-1", tool.ChildSessionNavigationTarget!.SessionId);

            await control.ResetAsync();
            var replacementSession = FakeSession.CreateReady("parent-2");
            mount.Own(replacementSession);
            control.Session = replacementSession;
            await WaitUntilAsync(() => viewModel.Messages.Count == 0, TimeSpan.FromSeconds(2));

            Assert.Empty(viewModel.Messages);
            Assert.Empty(viewModel.ActiveToolActivityChips);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ShowChildSessionsToggleHidesTaskNavigationAffordancesWithoutDroppingBoundFacts()
    {
        await _session.Dispatch(async () =>
        {
            var running = CreateBoundTaskFacts(1, OpenCodeToolStatus.Running, title: "Running child");
            var completed = CreateBoundTaskFacts(2, OpenCodeToolStatus.Completed, title: "Completed child", output: "done");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message, completed.Message];
            session.ChildTaskLifecycles = [running.Lifecycle, completed.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child, completed.Child],
            };
            var control = new OpenCodeControl
            {
                FeatureToggles = OpenCodeFeatureToggles.Default with { ShowChildSessions = false },
                Session = session,
            };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<OpenCodeControlViewModel>(control.DataContext).Messages.Count == 2, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
            Assert.Equal(["child-1", "child-2"], control.ChildSessions.Select(reference => reference.SessionId).Order(StringComparer.Ordinal).ToArray());
            Assert.Equal(["child-1", "child-2"], control.SessionBoundTasks.Select(task => task.ChildSession.SessionId).Order(StringComparer.Ordinal).ToArray());
            Assert.False(Assert.Single(viewModel.ActiveToolActivityChips).CanOpenChildSession);
            Assert.False(viewModel.Messages.SelectMany(message => message.ToolSegments).Single(tool => tool.CallId == "tool-task-2").CanOpenChildSession);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeBlocksOperatorMutationMethods()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateReady("ses-monitor");
            var control = new OpenCodeControl
            {
                Session = session,
                InteractionMode = OpenCodeControlInteractionMode.Monitor,
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("blocked"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.CancelCurrentRunAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.SetModelAsync(new OpenCodeModelSelection("p", "m")));
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Fork));
            Assert.Equal(0, session.SubmitAsyncCallCount);
            Assert.Equal(0, session.CancelAsyncCallCount);
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllowUserInputFalseInteractiveKeepsCancelAvailableWithoutComposer()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRichWithActiveTool();
            var control = new OpenCodeControl
            {
                AllowUserInput = false,
                InteractionMode = OpenCodeControlInteractionMode.Interactive,
                Session = session,
            };
            var window = new Window { Content = control, Width = 900, Height = 700 };

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(control.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("SubmitButton")!));

            var cancelButton = control.FindControl<Button>("CancelButton");
            Assert.NotNull(cancelButton);
            Assert.True(IsEffectivelyVisible(cancelButton!));
            Assert.True(cancelButton.IsEnabled);

            cancelButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => session.CancelAsyncCallCount == 1, TimeSpan.FromSeconds(2));

            window.Close();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AllowUserInputFalseInteractiveKeepsPendingApprovalAndQuestionAffordances()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithApproval("session-approval", "approval-allow-false");
            var approvalControl = new OpenCodeControl
            {
                AllowUserInput = false,
                InteractionMode = OpenCodeControlInteractionMode.Interactive,
                Session = approvalSession,
            };
            var approvalWindow = new Window { Content = approvalControl, Width = 900, Height = 700 };

            approvalWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            var approvalButton = approvalControl.FindControl<Button>("ApprovalOnceButton");
            Assert.NotNull(approvalButton);
            Assert.True(IsEffectivelyVisible(approvalButton!));
            Assert.True(approvalButton.IsEnabled);

            approvalButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => approvalSession.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            Assert.Equal(OpenCodeApprovalReply.Once, approvalSession.LastApprovalDecision!.Reply);
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-allow-false");
            var questionControl = new OpenCodeControl
            {
                AllowUserInput = false,
                InteractionMode = OpenCodeControlInteractionMode.Interactive,
                Session = questionSession,
            };
            var questionWindow = new Window { Content = questionControl, Width = 900, Height = 700 };

            questionWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(questionControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));
            var questionButton = questionControl.FindControl<Button>("QuestionSubmitButton");
            Assert.NotNull(questionButton);
            Assert.True(IsEffectivelyVisible(questionButton!));
            Assert.True(questionButton.IsEnabled);

            questionButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => questionSession.LastQuestionResponse is not null, TimeSpan.FromSeconds(2));
            Assert.Equal("question-allow-false", questionSession.LastQuestionResponse!.RequestId);

            questionWindow.Close();
            await approvalSession.DisposeAsync();
            await questionSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeHidesPendingMutationAffordancesAndBlocksHostBridgeAutoResponse()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateBaseline();
            var bridge = new CountingPendingHostBridge();
            var control = new OpenCodeControl
            {
                InteractionMode = OpenCodeControlInteractionMode.Monitor,
                HostBridge = bridge,
                RoutePendingRequestsToHostBridge = true,
                Session = session,
            };
            var window = new Window { Content = control, Width = 900, Height = 700 };
            window.Show();
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("ApprovalCopyDebugInfoButton")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("SubmitButton")!));
            Assert.False(control.FindControl<Button>("CancelButton")!.IsEnabled);
            Assert.Equal(0, bridge.ApprovalRequestCount);
            Assert.Null(session.LastApprovalDecision);

            session.ReplacePendingQuestion("question-monitor");
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));
            Assert.Equal(0, bridge.QuestionRequestCount);
            Assert.Null(session.LastQuestionResponse);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorChildApprovalOptInShowsDirectApprovalOnlyAndKeepsOtherMutationAffordancesDisabled()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithApproval("session-child-monitor", "approval-child-monitor");
            var control = new OpenCodeControl
            {
                InteractionMode = OpenCodeControlInteractionMode.Monitor,
                AllowUserInput = false,
                AllowMonitorChildSessionApprovalActions = true,
                Session = session,
            };
            var window = new Window { Content = control, Width = 900, Height = 700 };
            var approvalEvents = 0;
            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };

            window.Show();
            await WaitForLayoutAsync(4);

            Assert.True(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.True(IsEffectivelyVisible(control.FindControl<Button>("ApprovalCopyDebugInfoButton")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("QuestionCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<Button>("SubmitButton")!));
            Assert.False(control.FindControl<Button>("CancelButton")!.IsEnabled);
            Assert.False(control.FindControl<Button>("CommandPaletteButton")!.IsVisible);
            Assert.Equal(0, approvalEvents);

            control.FindControl<Button>("ApprovalOnceButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => session.LastApprovalDecision is not null, TimeSpan.FromSeconds(2));
            Assert.Equal("approval-child-monitor", session.LastApprovalDecision!.RequestId);
            Assert.Equal(OpenCodeApprovalReply.Once, session.LastApprovalDecision.Reply);

            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeSuppressesRoutedChildPendingApprovalAndHostBridge()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithRoutedChildApproval("session-parent-monitor", "session-child-monitor", "approval-routed-monitor");
            var bridge = new CountingPendingHostBridge();
            var control = new OpenCodeControl
            {
                InteractionMode = OpenCodeControlInteractionMode.Monitor,
                AllowMonitorChildSessionApprovalActions = true,
                HostBridge = bridge,
                RoutePendingRequestsToHostBridge = true,
                Session = session,
            };
            var window = new Window { Content = control, Width = 900, Height = 700 };
            var approvalEvents = 0;
            control.ApprovalRequested += (_, args) =>
            {
                if (args.Approval is not null)
                {
                    approvalEvents++;
                }
            };
            window.Show();
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(control.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(control.FindControl<TextBox>("ComposerTextBox")!));
            Assert.Equal(0, approvalEvents);
            Assert.Equal(0, bridge.ApprovalRequestCount);
            Assert.Null(session.LastRoutedApprovalDecision);
            Assert.Null(session.LastApprovalDecision);

            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ParentControlRoutesChildQuestionThroughHostBridgeAndRepliesToRoutedRequest()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithRoutedChildQuestion("session-parent-question", "session-child-question", "question-routed-bridge");
            var bridge = new FakeHostBridge();
            var control = new OpenCodeControl
            {
                HostBridge = bridge,
                RoutePendingRequestsToHostBridge = true,
                Session = session,
            };
            var window = new Window { Content = control, Width = 900, Height = 700 };
            window.Show();

            var request = await bridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("question-routed-bridge", request.RequestId);
            Assert.Equal("session-child-question", request.SessionId);

            bridge.CompleteQuestion(new OpenCodeQuestionResponse("question-routed-bridge", [["continue"]]));
            await WaitUntilAsync(() => session.LastRoutedQuestionResponse is not null, TimeSpan.FromSeconds(2));

            Assert.Equal("question-routed-bridge", session.LastRoutedQuestionResponse!.RequestId);
            Assert.Null(session.LastQuestionResponse);

            window.Close();
            await control.ResetAsync();
            await session.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeToggleClearsPendingMutationAffordances()
    {
        await _session.Dispatch(async () =>
        {
            var approvalSession = FakeSession.CreateWithApproval("session-monitor-approval", "approval-monitor");
            var approvalControl = new OpenCodeControl { Session = approvalSession };
            var approvalWindow = new Window { Content = approvalControl, Width = 900, Height = 700 };
            approvalWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));

            approvalControl.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Button>("SubmitButton")!));
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithQuestion("session-monitor-question", "question-monitor");
            var questionControl = new OpenCodeControl { Session = questionSession };
            var questionWindow = new Window { Content = questionControl, Width = 900, Height = 700 };
            questionWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));

            questionControl.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));
            Assert.False(IsEffectivelyVisible(questionControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(questionControl.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(questionControl.FindControl<Button>("SubmitButton")!));
            questionWindow.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task MonitorInteractionModeToggleCancelsAndBlocksInFlightHostBridgeAutoResponses()
    {
        await _session.Dispatch(async () =>
        {
            var approvalBridge = new FakeHostBridge();
            var approvalSession = FakeSession.CreateWithApproval("session-approval", "approval-bridge-monitor");
            var approvalControl = new OpenCodeControl
            {
                HostBridge = approvalBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = approvalSession,
            };

            await approvalBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(approvalBridge.LastApprovalCancellationToken.IsCancellationRequested);

            approvalControl.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            Assert.True(approvalBridge.LastApprovalCancellationToken.IsCancellationRequested);
            approvalBridge.CompleteApproval(new OpenCodeApprovalDecision("approval-bridge-monitor", OpenCodeApprovalReply.Once));
            await WaitForLayoutAsync(4);

            Assert.Null(approvalSession.LastApprovalDecision);

            var questionBridge = new FakeHostBridge();
            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-bridge-monitor");
            var questionControl = new OpenCodeControl
            {
                HostBridge = questionBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = questionSession,
            };

            await questionBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(questionBridge.LastQuestionCancellationToken.IsCancellationRequested);

            questionControl.InteractionMode = OpenCodeControlInteractionMode.Monitor;
            Assert.True(questionBridge.LastQuestionCancellationToken.IsCancellationRequested);
            questionBridge.CompleteQuestion(new OpenCodeQuestionResponse("question-bridge-monitor", [["continue"]]));
            await WaitForLayoutAsync(4);

            Assert.Null(questionSession.LastQuestionResponse);
            return true;
        }, CancellationToken.None);
    }
}
