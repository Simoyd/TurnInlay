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
using TurnInlay.Core;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;


public sealed partial class AgentSessionViewTests
{
    [Fact]
    public void XamlHelperImplementationTypesAreNotExportedPublicApi()
    {
        var assembly = typeof(AgentSessionView).Assembly;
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
            var type = assembly.GetType($"TurnInlay.Controls.{helperName}");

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

        var firstUserBrush = roleConverter.Convert(nameof(TurnInlayMessageRole.User), typeof(IBrush), null, CultureInfo.InvariantCulture);
        var secondUserBrush = roleConverter.Convert(nameof(TurnInlayMessageRole.User), typeof(IBrush), null, CultureInfo.InvariantCulture);
        var firstKeywordBrush = syntaxConverter.Convert(TurnInlaySyntaxTokenKind.Keyword, typeof(IBrush), null, CultureInfo.InvariantCulture);
        var secondKeywordBrush = syntaxConverter.Convert(TurnInlaySyntaxTokenKind.Keyword, typeof(IBrush), null, CultureInfo.InvariantCulture);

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
        var exported = typeof(AgentSessionView).Assembly
            .GetExportedTypes()
            .Where(type => type.FullName?.StartsWith("TurnInlay.Controls.", StringComparison.Ordinal) == true)
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "TurnInlay.Controls.AgentSessionView",
                "TurnInlay.Controls.AgentSessionView+TurnInlayApprovalRequestedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayChildSessionsChangedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayChildTaskLifecyclesChangedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayErrorRaisedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayExternalOpenRequestedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayMessageInvokedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayPendingInteractionStateChangedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlaySessionNavigationRequestedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlaySessionStateChangedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayTaskFinishedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayTaskStartedEventArgs",
                "TurnInlay.Controls.AgentSessionView+TurnInlayUnreadOperatorInputStateChangedEventArgs",
                "TurnInlay.Controls.AgentSessionViewInteractionMode",
                "TurnInlay.Controls.AgentSessionViewStartupMode",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoChildOperatorRepairSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoHostSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoIdCount",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoPaneLinkSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoParentSourceSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoRefreshSummary",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoRequestContext",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoRequestedEventArgs",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoSafeTaskSnapshot",
                "TurnInlay.Controls.TurnInlayPermissionDebugInfoTaskBindingSnapshot",
                "TurnInlay.Controls.TurnInlayWorkspaceSelector",
            ],
            exported);
    }

    [Fact]
    public void PermissionDebugPublicHostHookSurfaceMatchesContract()
    {
        var controlType = typeof(AgentSessionView);

        var eventInfo = controlType.GetEvent(
            nameof(AgentSessionView.PermissionDebugInfoRequested),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotNull(eventInfo);
        Assert.Equal(typeof(EventHandler<TurnInlayPermissionDebugInfoRequestedEventArgs>), eventInfo!.EventHandlerType);

        var parentHelper = controlType.GetMethod(
            nameof(AgentSessionView.CreatePermissionDebugInfoParentSourceSnapshot),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(string)],
            modifiers: null);
        Assert.NotNull(parentHelper);
        Assert.Equal(typeof(TurnInlayPermissionDebugInfoParentSourceSnapshot), parentHelper!.ReturnType);

        var eventRefreshHelper = controlType.GetMethod(
            nameof(AgentSessionView.CreatePermissionDebugInfoEventRefreshStatusSnapshot),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(TurnInlayPermissionDebugInfoRequestContext)],
            modifiers: null);
        Assert.NotNull(eventRefreshHelper);
        Assert.Equal(typeof(TurnInlayPermissionDebugInfoEventRefreshStatusSnapshot), eventRefreshHelper!.ReturnType);

        var eventArgsMembers = typeof(TurnInlayPermissionDebugInfoRequestedEventArgs)
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(member => member.MemberType is MemberTypes.Method or MemberTypes.Property)
            .Where(member => !member.Name.StartsWith("get_", StringComparison.Ordinal))
            .Select(member => member.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                nameof(TurnInlayPermissionDebugInfoRequestedEventArgs.HostSnapshot),
                nameof(TurnInlayPermissionDebugInfoRequestedEventArgs.Request),
                nameof(TurnInlayPermissionDebugInfoRequestedEventArgs.SetHostSnapshot),
            ],
            eventArgsMembers);
    }

    [Fact]
    public void WorkspaceSelectorExposesNarrowReusableSurface()
    {
        var publicMembers = typeof(TurnInlayWorkspaceSelector)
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
                nameof(TurnInlayWorkspaceSelector.ApplyRequested),
                nameof(TurnInlayWorkspaceSelector.BrowseRequested),
                nameof(TurnInlayWorkspaceSelector.CanApply),
                nameof(TurnInlayWorkspaceSelector.CanApplyProperty),
                nameof(TurnInlayWorkspaceSelector.CanBrowse),
                nameof(TurnInlayWorkspaceSelector.CanBrowseProperty),
                nameof(TurnInlayWorkspaceSelector.CanCancel),
                nameof(TurnInlayWorkspaceSelector.CanCancelProperty),
                nameof(TurnInlayWorkspaceSelector.CanChange),
                nameof(TurnInlayWorkspaceSelector.CanChangeProperty),
                nameof(TurnInlayWorkspaceSelector.CanUseHome),
                nameof(TurnInlayWorkspaceSelector.CanUseHomeProperty),
                nameof(TurnInlayWorkspaceSelector.CancelRequested),
                nameof(TurnInlayWorkspaceSelector.ChangeRequested),
                nameof(TurnInlayWorkspaceSelector.CurrentPath),
                nameof(TurnInlayWorkspaceSelector.CurrentPathProperty),
                nameof(TurnInlayWorkspaceSelector.EditorPath),
                nameof(TurnInlayWorkspaceSelector.EditorPathProperty),
                nameof(TurnInlayWorkspaceSelector.FocusEditor),
                nameof(TurnInlayWorkspaceSelector.HomeRequested),
                nameof(TurnInlayWorkspaceSelector.IsEditing),
                nameof(TurnInlayWorkspaceSelector.IsEditingProperty),
                nameof(TurnInlayWorkspaceSelector.IsStatusError),
                nameof(TurnInlayWorkspaceSelector.IsStatusErrorProperty),
                nameof(TurnInlayWorkspaceSelector.StatusText),
                nameof(TurnInlayWorkspaceSelector.StatusTextProperty),
            ],
            publicMembers);
    }

    [Fact]
    public void FooterContentSlotIsNotPublicControlApi()
    {
        Assert.Null(typeof(AgentSessionView).GetProperty("FooterContent"));
        Assert.Null(typeof(AgentSessionView).GetField("FooterContentProperty"));
    }

    [Fact]
    public void AgentSessionViewPublicAvaloniaPropertiesRemainDirectProperties()
    {
        var propertyFields = typeof(AgentSessionView)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => typeof(AvaloniaProperty).IsAssignableFrom(field.FieldType))
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                nameof(AgentSessionView.AllowMonitorChildSessionApprovalActionsProperty),
                nameof(AgentSessionView.AllowUserInputProperty),
                nameof(AgentSessionView.DiagnosticsEnabledProperty),
                nameof(AgentSessionView.FeatureTogglesProperty),
                nameof(AgentSessionView.HasRecordedUserMessageProperty),
                nameof(AgentSessionView.HasUnreadOperatorInputProperty),
                nameof(AgentSessionView.HeaderContentProperty),
                nameof(AgentSessionView.HeaderTitleProperty),
                nameof(AgentSessionView.HostBridgeProperty),
                nameof(AgentSessionView.InteractionModeProperty),
                nameof(AgentSessionView.PersistenceOptionsProperty),
                nameof(AgentSessionView.PlaceholderTextProperty),
                nameof(AgentSessionView.RoutePendingRequestsToHostBridgeProperty),
                nameof(AgentSessionView.RuntimeConfigurationProperty),
                nameof(AgentSessionView.SessionProperty),
                nameof(AgentSessionView.StartupModeProperty),
                nameof(AgentSessionView.StorageRootProperty),
                nameof(AgentSessionView.ToolbarContentProperty),
                nameof(AgentSessionView.ToolbarDetailContentProperty),
                nameof(AgentSessionView.WorkspacePathProperty),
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
    public async Task AgentSessionViewPublicDirectPropertiesPreserveClrDefaults()
    {
        await _session.Dispatch(() =>
        {
            var control = new AgentSessionView();

            Assert.Null(control.RuntimeConfiguration);
            Assert.Null(control.Session);
            Assert.Null(control.HostBridge);
            Assert.False(control.RoutePendingRequestsToHostBridge);
            Assert.Null(control.StorageRoot);
            Assert.Equal(TurnInlayPersistenceOptions.Disabled, control.PersistenceOptions);
            Assert.True(control.AllowUserInput);
            Assert.False(control.AllowMonitorChildSessionApprovalActions);
            Assert.Equal(AgentSessionViewInteractionMode.Interactive, control.InteractionMode);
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
            Assert.Equal(TurnInlayFeatureToggles.Default, control.FeatureToggles);
            Assert.Equal(AgentSessionViewStartupMode.Automatic, control.StartupMode);
            Assert.False(string.IsNullOrWhiteSpace(control.WorkspacePath));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VisualAttachDetachAndRemountOwnTranscriptPresentationLifetime()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateWithState(TurnInlaySessionState.Ready, "Ready");
            var control = new AgentSessionView { Session = session };
            Assert.Null(session.TranscriptPresentationOwner);

            var descriptor = CreateCompactionRegionDescriptor(
                "msg-start",
                "marker-1",
                1,
                1,
                "msg-summary",
                "summary");
            session.TranscriptBaseline = new TurnInlayTranscriptBaseline([descriptor]);

            var firstWindow = new Window { Content = control };
            firstWindow.Show();
            await WaitForLayoutAsync(4);
            Assert.Same(control, session.TranscriptPresentationOwner);
            Assert.Equal(1, session.TranscriptPresentationAttachCallCount);

            await session.SelectCompactionRegionAsync(descriptor);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);

            firstWindow.Content = null;
            await WaitForLayoutAsync(4);
            Assert.Null(session.TranscriptPresentationOwner);
            Assert.Equal(1, session.TranscriptPresentationDetachCallCount);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.None, session.SelectedCompactionRegion.Status);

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
        Assert.StartsWith("turninlay-working:v2:", TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("work", "first-child"), StringComparison.Ordinal);
        Assert.StartsWith("turninlay-compacted:v2:", TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryMessageId("work"), StringComparison.Ordinal);
        Assert.NotEqual(
            TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("work:pre", "tail"),
            TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("work", "pre:tail"));
        Assert.Equal("v1:working|message:msg", TurnInlayTranscriptProjectionKeys.CreateWorkingExpansionKey("msg"));
        Assert.Equal("v1:compaction-summary|message:msg", TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey("msg"));
        Assert.Equal("v1:generated-context|message:msg|part:2", TurnInlayTranscriptProjectionKeys.CreateGeneratedContextExpansionKey("msg", 2));
        Assert.Equal("v1:reasoning|message:msg|part:3", TurnInlayTranscriptProjectionKeys.CreateReasoningExpansionKey("msg", 3));
        Assert.Equal("v2:tool|m:bXNn|c:Y2FsbC0x", TurnInlayTranscriptProjectionKeys.CreateToolCallExpansionKey("msg", "call-1"));
        Assert.Equal("v2:tool|m:dW5rbm93bg|o:4|n:YWJjZGVm", TurnInlayTranscriptProjectionKeys.CreateToolOrdinalExpansionKey(string.Empty, 4, "abcdef"));
        Assert.Equal("msg:working", TurnInlayTranscriptProjectionKeys.CreateWorkingBlockKey("msg"));
        Assert.Equal("msg:compaction-summary", TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryBlockKey("msg"));
        Assert.Equal("msg:generated-context:2", TurnInlayTranscriptProjectionKeys.CreateGeneratedContextBlockKey("msg", 2));
        Assert.Equal("msg:text:2", TurnInlayTranscriptProjectionKeys.CreateTextBlockKey("msg", 2));
        Assert.Equal("msg:reasoning:2", TurnInlayTranscriptProjectionKeys.CreateReasoningBlockKey("msg", 2));
        Assert.Equal("msg:compaction:2", TurnInlayTranscriptProjectionKeys.CreateCompactionBlockKey("msg", 2));
        Assert.Equal("v2:child|m:bXNn|s:c2Vz", TurnInlayTranscriptProjectionKeys.CreateChildSessionBlockKey("msg", "ses"));
        Assert.NotEqual(
            TurnInlayTranscriptProjectionKeys.CreateChildSessionBlockKey("message:child", "session"),
            TurnInlayTranscriptProjectionKeys.CreateChildSessionBlockKey("message", "child:session"));
        Assert.Equal("msg:file:2", TurnInlayTranscriptProjectionKeys.CreateFileBlockKey("msg", 2));
        Assert.Equal("msg:protocol-notice", TurnInlayTranscriptProjectionKeys.CreateProtocolNoticeBlockKey("msg"));
        Assert.Equal("copy-reasoning", TurnInlayTranscriptProjectionKeys.CopyReasoningAction);
        Assert.Equal("copy-tool-input", TurnInlayTranscriptProjectionKeys.CopyToolInputAction);
        Assert.Equal("copy-tool-output", TurnInlayTranscriptProjectionKeys.CopyToolOutputAction);
        Assert.Equal("copy-tool-error", TurnInlayTranscriptProjectionKeys.CopyToolErrorAction);
        Assert.True(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|c:Y2FsbC0x"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:|c:Y2FsbC0x"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|c:Y2FsbC0x="));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:-1|n:YmFzaA"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:01|n:YmFzaA"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v2:tool|m:bXNn|o:1|n:"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:tool|message:msg|call:call-1"));
        Assert.True(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey(
            TurnInlayTranscriptProjectionKeys.CreateWorkingExpansionKey(
                TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId("msg", "span"))));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:working|message:msg"));
        Assert.True(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:generated-context|message:msg|part:2"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:compaction-summary|message:msg"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:reasoning|message:msg|part:3"));
        Assert.False(TurnInlayTranscriptProjectionKeys.IsPersistentExpansionKey("v1:unknown|message:msg"));
    }

    [Fact]
    public void ControlAdvancedEscapeHatchesAreEditorBrowsableAdvanced()
    {
        AssertEditorBrowsable(typeof(AgentSessionView).GetField(nameof(AgentSessionView.SessionProperty))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.Session))!, EditorBrowsableState.Advanced);
        AssertEditorBrowsable(
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.StageContextAsync), [typeof(TurnInlayStagedContext), typeof(CancellationToken)])!,
            EditorBrowsableState.Advanced);
    }

    [Fact]
    public void ControlMainlineApiRemainsEditorBrowsableByDefault()
    {
        MemberInfo[] members =
        [
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.RuntimeConfiguration))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.AllowMonitorChildSessionApprovalActions))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.AllowUserInput))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.InteractionMode))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.HasRecordedUserMessage))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.PlaceholderText))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.HeaderTitle))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.HeaderContent))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.ToolbarContent))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.ToolbarDetailContent))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.StorageRoot))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.PersistenceOptions))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.HostBridge))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.RoutePendingRequestsToHostBridge))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.DiagnosticsEnabled))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.FeatureToggles))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.StartupMode))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.WorkspacePath))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.ActiveSessionId))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.ChildSessions))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.ChildTaskLifecycles))!,
            typeof(AgentSessionView).GetProperty(nameof(AgentSessionView.SessionBoundTasks))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.StartAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ShutdownAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ResetAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.SubmitPromptAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.SubmitActiveRunFollowUpAsync), [typeof(TurnInlayPromptSubmission), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.AppendVisibleContextAsync), [typeof(TurnInlayVisibleContext), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.GetDraftText))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.CancelCurrentRunAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.RetryLastTurnAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.FocusComposer))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.SetModelAsync), [typeof(TurnInlayModelSelection), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.SetVariantAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.SetAgentAsync), [typeof(string), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ExecuteCommandAsync), [typeof(TurnInlayCommandInvocation), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ExecuteShellCommandAsync), [typeof(TurnInlayShellCommandInvocation), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ExecuteRuntimeActionAsync), [typeof(TurnInlayRuntimeActionKind), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ExecuteRuntimeActionAsync), [typeof(TurnInlayRuntimeActionInvocation), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.DrainPresentationAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ExportSessionSnapshotAsync))!,
            typeof(AgentSessionView).GetMethod(nameof(AgentSessionView.ImportSessionSnapshotAsync), [typeof(TurnInlaySessionSnapshot), typeof(CancellationToken)])!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.PromptSubmitted))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.StartupRequested))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.RecordedUserMessageStateChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.CancelRequested))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.ExternalOpenRequested))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.SessionStateChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.MessageInvoked))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.ApprovalRequested))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.PendingInteractionStateChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.SessionNavigationRequested))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.ChildSessionsChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.ChildTaskLifecyclesChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.TaskStarted))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.TaskFinished))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.UnreadOperatorInputStateChanged))!,
            typeof(AgentSessionView).GetEvent(nameof(AgentSessionView.ErrorRaised))!,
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", new TurnInlayModelSelection("provider", "model"), "msg-1", null);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var observed = new List<IReadOnlyList<TurnInlaySessionReference>>();
            control.ChildSessionsChanged += (_, args) => observed.Add(args.ChildSessions);

            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };
            session.RaiseChanged(TurnInlaySessionChangeKind.Children);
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
            var control = new AgentSessionView { Session = session };
            var observed = new List<IReadOnlyList<TurnInlaySessionReference>>();
            control.ChildSessionsChanged += (_, args) => observed.Add(args.ChildSessions);

            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [new TurnInlaySessionReference("child-1", "parent-1", "Old", null, "agent-a", new TurnInlayModelSelection("provider", "model-a"), "msg-1", null)],
            };
            session.RaiseChanged(TurnInlaySessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            session.Capabilities = session.Capabilities with
            {
                ChildSessions = [new TurnInlaySessionReference("child-1", "parent-1", "New", null, "agent-b", new TurnInlayModelSelection("provider", "model-b"), "msg-1", null)],
            };
            session.RaiseChanged(TurnInlaySessionChangeKind.Children);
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
        var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-1", "tool-1")
        {
            TaskOrigin = new TurnInlayTaskOrigin("parent-1", "msg-1", "tool-1", "child-1", "agent", false)
            {
                AgentProvenance = TurnInlayTaskOriginAgentProvenance.Valid,
            },
        };
        session.SetToolActivitiesForTest(
        [
            new TurnInlayToolActivity("tool-1", "task", TurnInlayToolStatus.Running, "title", "summary", DateTimeOffset.UnixEpoch)
            {
                SourceMessageId = "msg-1",
            },
        ]);
        session.ChildTaskLifecycles =
        [
            new TurnInlayChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UnixEpoch)
            {
                Authority = TurnInlayTaskBindingAuthority.ExactLiveOrigin,
                OriginAgent = "agent",
                OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Valid,
                InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Valid,
                OriginBackground = false,
                InputClassification = TurnInlayTaskInputClassification.Fresh,
            },
        ];
        var method = typeof(AgentSessionView).GetMethod(
            "CreateToolActivityPresentationFingerprint",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        string Capture() => Assert.IsType<string>(method.Invoke(null, [session]));

        var baseline = Capture();
        Assert.Equal(baseline, Capture());
        session.SetToolActivitiesForTest([session.ToolActivities[0] with { SourceMessageId = "msg-2" }]);
        var sourceChanged = Capture();
        session.SetToolActivitiesForTest([session.ToolActivities[0] with { Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) }]);
        var timestampChanged = Capture();
        session.ChildTaskLifecycles = [session.ChildTaskLifecycles[0] with { OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Absent }];
        var provenanceChanged = Capture();
        session.ChildTaskLifecycles =
        [
            session.ChildTaskLifecycles[0] with
            {
                ChildSession = child with
                {
                    TaskOrigin = child.TaskOrigin! with { AgentProvenance = TurnInlayTaskOriginAgentProvenance.Absent },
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", new TurnInlayModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new TurnInlayChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var observed = new List<IReadOnlyList<TurnInlayChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
                    var child = new TurnInlaySessionReference($"child-{index}", "parent-1", $"Child {index}", null, "agent", new TurnInlayModelSelection("provider", "model"), $"msg-{index}", $"tool-{index}");
                    return new TurnInlayChildTaskLifecycle(child, "parent-1", $"msg-{index}", $"tool-{index}", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
                })
                .ToArray();
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var observed = new List<IReadOnlyList<TurnInlayChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = lifecycles;
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var published = Assert.Single(observed.Where(items => items.Count == 3));
            Assert.Equal(["child-1", "child-2", "child-3"], published.Select(item => item.ChildSession.SessionId).ToArray());
            Assert.Equal(["child-1", "child-2", "child-3"], control.ChildTaskLifecycles.Select(item => item.ChildSession.SessionId).ToArray());
            Assert.All(control.ChildTaskLifecycles, lifecycle => Assert.Equal(TurnInlayToolStatus.Running, lifecycle.Status));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ChildTaskLifecyclesChangedDoesNotRepublishTimestampOnlyChanges()
    {
        await _session.Dispatch(async () =>
        {
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", new TurnInlayModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new TurnInlayChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", TurnInlayToolStatus.Completed, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var observed = new List<IReadOnlyList<TurnInlayChildTaskLifecycle>>();
            control.ChildTaskLifecyclesChanged += (_, args) => observed.Add(args.ChildTaskLifecycles);

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.ChildTaskLifecycles = [lifecycle with { Timestamp = lifecycle.Timestamp.AddSeconds(30) }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", new TurnInlayModelSelection("provider", "model"), "msg-1", "tool-1");
            var lifecycle = new TurnInlayChildTaskLifecycle(child, "parent-1", "msg-1", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            IReadOnlyList<TurnInlayChildTaskLifecycle>? eventSnapshot = null;
            control.ChildTaskLifecyclesChanged += (_, args) => eventSnapshot = args.ChildTaskLifecycles;

            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var propertySnapshot = control.ChildTaskLifecycles;
            Assert.NotNull(eventSnapshot);
            Assert.IsNotType<TurnInlayChildTaskLifecycle[]>(propertySnapshot);
            Assert.IsNotType<TurnInlayChildTaskLifecycle[]>(eventSnapshot!);
            Assert.True(Assert.IsAssignableFrom<IList<TurnInlayChildTaskLifecycle>>(propertySnapshot).IsReadOnly);
            Assert.True(Assert.IsAssignableFrom<IList<TurnInlayChildTaskLifecycle>>(eventSnapshot!).IsReadOnly);

            var source = new[] { lifecycle };
            var args = new AgentSessionView.TurnInlayChildTaskLifecyclesChangedEventArgs(source);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", "Investigate", "agent", new TurnInlayModelSelection("provider", "model"), "msg-task", "tool-1");
            var runningLifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var started = new List<TurnInlaySessionBoundTask>();
            var finished = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            await WaitForLayoutAsync(4);
            Assert.Empty(started);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Pending, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.ChildTaskLifecycles = [runningLifecycle with { Status = TurnInlayToolStatus.Pending }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(started);
            Assert.Equal(TurnInlayToolStatus.Pending, Assert.Single(control.SessionBoundTasks).Status);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Explore", "{\"prompt\":\"inspect\"}", null, null)];
            session.ChildTaskLifecycles = [runningLifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var startedTask = Assert.Single(started);
            Assert.Equal("parent-1", startedTask.ParentSessionId);
            Assert.Equal("msg-task", startedTask.SourceMessageId);
            Assert.Equal("tool-1", startedTask.ToolCallId);
            Assert.Equal("child-1", startedTask.ChildSession.SessionId);
            Assert.Equal(TurnInlayToolStatus.Running, startedTask.Status);
            Assert.Equal("Explore", startedTask.Title);
            Assert.Equal("{\"prompt\":\"inspect\"}", startedTask.Input);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Completed, "Explore", "{\"prompt\":\"inspect\"}", "done", null)];
            session.ChildTaskLifecycles = [runningLifecycle with { Status = TurnInlayToolStatus.Completed }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var finishedTask = Assert.Single(finished);
            Assert.Equal(TurnInlayToolStatus.Completed, finishedTask.Status);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var pending = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Pending, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Pending, "Work", "input", null, null)];
            session.ChildTaskLifecycles = [pending];
            var control = new AgentSessionView();
            var started = new List<TurnInlaySessionBoundTask>();
            var finished = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            control.Session = session;
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Empty(started);
            Assert.Equal(TurnInlayToolStatus.Pending, Assert.Single(control.SessionBoundTasks).Status);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Work", "input", null, null)];
            var summary = new TurnInlayTaskActivitySummary(
                "glob",
                TurnInlayToolStatus.Running,
                "Current resumed turn",
                DateTimeOffset.UtcNow);
            session.ChildTaskActivitySummaries = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>
            {
                [new TurnInlaySessionBoundTaskKey("parent-1", "msg-task", "tool-1")] = summary,
            };
            session.ChildTaskLifecycles =
            [
                pending with
                {
                    Status = TurnInlayToolStatus.Running,
                    InputClassification = TurnInlayTaskInputClassification.Supplied,
                },
            ];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Empty(started);
            Assert.Empty(finished);
            var unauthorized = Assert.Single(control.SessionBoundTasks);
            Assert.Equal(TurnInlayTaskInputClassification.Supplied, unauthorized.InputClassification);
            Assert.Null(unauthorized.ActivitySummary);

            var authorizedLifecycle = session.ChildTaskLifecycles[0] with { };
            SetAnyProperty(authorizedLifecycle, "ChildTurnMessageId", "child-turn-1");
            SetAnyProperty(authorizedLifecycle, "InvocationActivityAuthorized", true);
            session.ChildTaskLifecycles = [authorizedLifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var running = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var started = new List<TurnInlaySessionBoundTask>();
            var finished = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);
            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Work", "input", null, null)];
            session.ChildTaskLifecycles = [running];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Completed, "Work", "input", "done", null)];
            session.ChildTaskLifecycles =
            [
                running with
                {
                    Status = TurnInlayToolStatus.Completed,
                    Authority = TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt,
                    ChildSession = new TurnInlaySessionReference(string.Empty, "parent-1", null, null, null, null, "msg-task", "tool-1"),
                    VerifiedDescription = "frozen work",
                },
            ];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Single(started);
            var completed = Assert.Single(finished);
            Assert.Equal(TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt, completed.Authority);
            Assert.False(completed.CanNavigate);
            Assert.Equal(string.Empty, completed.ChildSession.SessionId);
            Assert.Equal("frozen work", completed.VerifiedDescription);
            var publishedReceipt = Assert.Single(control.ChildTaskLifecycles);
            Assert.Equal(TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt, publishedReceipt.Authority);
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
                    TurnInlayMessageRole.Assistant,
                    [new TurnInlayChildSessionMessagePart(new TurnInlaySessionReference(sentinel, "parent-1", null, null, null, null, null, null))]),
            ];
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new TurnInlayDiagnosticCaptureOptions());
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "general", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow) with
            {
                OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Valid,
                InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Valid,
            };
            var source = new TurnInlayToolMessagePart("tool-1", "  TaSk  ", TurnInlayToolStatus.Running, "Work", null, null)
            {
                PresentationFacts = new TurnInlayToolPresentationFacts
                {
                    Description = "work",
                    SubagentType = " GENERAL ",
                    InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Valid,
                    Background = false,
                    TaskInputClassification = TurnInlayTaskInputClassification.Fresh,
                },
            };
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTestMessage("msg-task", TurnInlayMessageRole.Assistant, [source])];
            session.ChildTaskLifecycles = [lifecycle];
            var control = new AgentSessionView();
            var started = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.Session = session;
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            var exact = Assert.Single(control.SessionBoundTasks);
            Assert.True(exact.CanNavigate);
            Assert.Equal(TurnInlayTaskInputClassification.Fresh, exact.InputClassification);
            Assert.Single(started);

            session.ChildTaskLifecycles = [lifecycle with { Authority = TurnInlayTaskBindingAuthority.Inferred }];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.ChildTaskLifecycles = [lifecycle with { OriginBackground = true }];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.True(Assert.Single(control.SessionBoundTasks).CanNavigate);
            Assert.Single(started); // Promotion does not create a second invocation.

            session.ChildTaskLifecycles = [lifecycle with { InputClassification = TurnInlayTaskInputClassification.Supplied }];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.ChildTaskLifecycles = [lifecycle with { InputClassification = TurnInlayTaskInputClassification.Unknown }];
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Equal(TurnInlayTaskInputClassification.Fresh, Assert.Single(control.SessionBoundTasks).InputClassification);

            session.Messages =
            [
                CreateTestMessage("msg-task", TurnInlayMessageRole.Assistant,
                [
                    source with
                    {
                        PresentationFacts = source.PresentationFacts! with
                        {
                            SubagentType = null,
                            InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Malformed,
                        },
                    },
                ]),
            ];
            session.ChildTaskLifecycles = [lifecycle with { InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Malformed }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var control = new AgentSessionView { Session = session };
            await using var mounted = MountControlForPresentation(control, session);
            await WaitForTranscriptAsync(control);
            control.IsVisible = visible;
            await WaitForLayoutAsync(4);

            var child = new TurnInlaySessionReference("child-1", session.SessionId, "Child", null, "general", null, "msg-task", "tool-1");
            var message = CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Work", "input", null, null);
            var lifecycle = CreateExactTaskLifecycle(child, session.SessionId, message.Id, "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var captures = 0;
            var started = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            session.OnCaptureTranscriptInput = first =>
            {
                // A separate recapture or a live getter can see a different generation.
                if (++captures != 1)
                    return first;
                return first with
                {
                    Messages = [message],
                    Baseline = new TurnInlayTranscriptBaseline([])
                    {
                        CurrentRows = [new(message.Id, TurnInlayTranscriptSemanticRowKind.Ordinary, message)],
                    },
                    ChildTasks = [lifecycle],
                };
            };
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Equal(0, captures); // An unchanged host tool-only event is still suppressed.

            session.SetToolActivitiesForTest([new("tool-1", "task", TurnInlayToolStatus.Running, "Work", null, message.CreatedAt) { SourceMessageId = message.Id }]);
            session.RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            if (visible)
                await WaitForTranscriptAsync(control);

            Assert.Equal(1, captures);
            Assert.Same(lifecycle, Assert.Single(control.ChildTaskLifecycles));
            var task = Assert.Single(control.SessionBoundTasks);
            Assert.Equal(child.SessionId, task.ChildSession.SessionId);
            Assert.Equal(task, Assert.Single(started));
            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var message = CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "First", "input", null, null);
            var tool = Assert.IsType<TurnInlayToolMessagePart>(Assert.Single(message.Parts));
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            var started = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            session.Messages =
            [
                message with
                {
                    Parts = new TurnInlayMessagePart[] { tool, tool with { Title = "Conflicting duplicate" } },
                },
            ];
            session.ChildTaskLifecycles = [lifecycle];

            window.Show();
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitUntilAsync(() => ReadViewModelMessages(control).Count() == 1, TimeSpan.FromSeconds(2));

            Assert.Empty(started);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages =
            [
                message with
                {
                    Parts = new TurnInlayMessagePart[]
                    {
                        tool with { Status = TurnInlayToolStatus.Completed, Title = "First updated", Summary = "first result" },
                        tool with { Status = TurnInlayToolStatus.Running, Title = "Second updated", Summary = "second result" },
                    },
                },
            ];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var started = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "First", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Second", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle with { ChildSession = child with { Title = "Child updated" } }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-1");
            var lifecycle = CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-1", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow);
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var started = new List<TurnInlaySessionBoundTask>();
            var finished = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);
            control.TaskFinished += (_, args) => finished.Add(args.Task);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "First", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.ChildTaskLifecycles = [];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);
            Assert.Empty(control.SessionBoundTasks);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Running, "Restored", "input", null, null)];
            session.ChildTaskLifecycles = [lifecycle with { ChildSession = child with { Title = "Child restored" } }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            session.Messages = [CreateTaskMessage("msg-task", "tool-1", TurnInlayToolStatus.Completed, "Restored", "input", "done", null)];
            session.ChildTaskLifecycles = [lifecycle with { Status = TurnInlayToolStatus.Completed }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var childLaterInTranscript = new TurnInlaySessionReference("child-later", "parent-1", "Later", null, "agent", null, "msg-a", "tool-a");
            var childFirstInTranscript = new TurnInlaySessionReference("child-first", "parent-1", "First", null, "agent", null, "msg-z", "tool-z");
            var session = FakeSession.CreateReady("parent-1");
            var control = new AgentSessionView { Session = session };
            var started = new List<TurnInlaySessionBoundTask>();
            control.TaskStarted += (_, args) => started.Add(args.Task);

            session.Messages =
            [
                CreateTaskMessage("msg-z", "tool-z", TurnInlayToolStatus.Running, "First in transcript", "input-z", null, null),
                CreateTaskMessage("msg-a", "tool-a", TurnInlayToolStatus.Running, "Later in transcript", "input-a", null, null),
            ];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(childLaterInTranscript, "parent-1", "msg-a", "tool-a", TurnInlayToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(childFirstInTranscript, "parent-1", "msg-z", "tool-z", TurnInlayToolStatus.Running, timestamp),
            ];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
            await WaitForLayoutAsync(4);

            Assert.Equal(["child-first", "child-later"], control.SessionBoundTasks.Select(task => task.ChildSession.SessionId).ToArray());
            Assert.Equal(["child-first", "child-later"], started.Select(task => task.ChildSession.SessionId).ToArray());
            return true;
        }, CancellationToken.None);
    }

    private static TurnInlayMessage CreateTaskMessage(string messageId, string toolCallId, TurnInlayToolStatus status, string? title, string? input, string? output, string? error)
    {
        return new TurnInlayMessage(
            messageId,
            TurnInlayMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            [new TurnInlayToolMessagePart(toolCallId, "task", status, title, output, error) { Input = input }],
            new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.Copy);
    }

    private static (TurnInlaySessionReference Child, TurnInlayChildTaskLifecycle Lifecycle, TurnInlayMessage Message) CreateBoundTaskFacts(
        int index,
        TurnInlayToolStatus status,
        string parentSessionId = "parent-1",
        string? title = null,
        string? output = null,
        string? error = null)
    {
        var messageId = $"msg-task-{index}";
        var toolCallId = $"tool-task-{index}";
        var child = new TurnInlaySessionReference(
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
            var childA = new TurnInlaySessionReference("child-a", "parent-1", "Child A", null, "agent", null, "msg-task", "tool-task");
            var childB = new TurnInlaySessionReference("child-b", "parent-1", "Child B", null, "agent", null, "msg-task", "tool-task");
            var timestamp = DateTimeOffset.UtcNow;
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", TurnInlayToolStatus.Running, "Ambiguous", "input", null, null)];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(childA, "parent-1", "msg-task", "tool-task", TurnInlayToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(childB, "parent-1", "msg-task", "tool-task", TurnInlayToolStatus.Running, timestamp.AddTicks(1)),
            ];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [childA, childB],
            };

            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "msg-task", "tool-task");
            var timestamp = DateTimeOffset.UtcNow;
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", TurnInlayToolStatus.Running, "Duplicate", "input", null, null)];
            session.ChildTaskLifecycles =
            [
                CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-task", TurnInlayToolStatus.Running, timestamp),
                CreateExactTaskLifecycle(child with { Title = "Child updated" }, "parent-1", "msg-task", "tool-task", TurnInlayToolStatus.Running, timestamp.AddTicks(1)),
            ];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };

            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child", output: "partial output");
            var completed = CreateBoundTaskFacts(2, TurnInlayToolStatus.Completed, title: "Completed child", output: "done");
            var errored = CreateBoundTaskFacts(3, TurnInlayToolStatus.Error, title: "Errored child", error: "failed");
            var rawOnly = new TurnInlaySessionReference("child-raw", "parent-1", "Raw only", null, null, null, "msg-raw", "tool-raw");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message, completed.Message, errored.Message];
            session.ChildTaskLifecycles = [running.Lifecycle, completed.Lifecycle, errored.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child, completed.Child, errored.Child, rawOnly],
            };
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            Assert.Equal("child-1", Assert.Single(viewModel.ActiveToolActivityChips).ChildSession!.SessionId);

            session.Messages = [CreateTaskMessage("msg-task-1", "tool-task-1", TurnInlayToolStatus.Completed, "Running child", "input-1", "done", null)];
            session.ChildTaskLifecycles = [running.Lifecycle with { Status = TurnInlayToolStatus.Completed }];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new AgentSessionView { Session = session };
            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = control,
            };
            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            var control = new AgentSessionView { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;

            window.Show();
            await WaitForLayoutAsync(4);
            await OpenSessionMenuAsync(control);

            var items = control.FindControl<ItemsControl>("ToolActivityItems");
            Assert.NotNull(items);
            var chip = Assert.Single(Assert.IsAssignableFrom<IEnumerable<TurnInlayToolActivityChipViewItem>>(items!.ItemsSource));
            Assert.True(chip.CanOpenChildSession);
            var open = new Button { CommandParameter = chip.ChildSession };
            InvokeNonPublicHandler(control, "OnChildSessionClick", open, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitForLayoutAsync(4);

            Assert.NotNull(request);
            Assert.Equal("child-1", request!.Target.SessionId);
            Assert.Equal(TurnInlaySessionNavigationDirection.Specific, request.Direction);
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
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", TurnInlayToolStatus.Running, "Pending child", "input", null, null)];
            var control = new AgentSessionView { Session = session };
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var child = new TurnInlaySessionReference("child-1", "parent-1", "Child", null, "agent", null, "other-message", "tool-task");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", TurnInlayToolStatus.Running, "Child", "input", null, null)];
            session.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, "parent-1", "msg-task", "tool-task", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow)];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [child],
            };
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            session.SetStateForTest(TurnInlaySessionState.WaitingForTool, "Using tools");
            session.Capabilities = session.Capabilities with { SupportsTaskProgress = true };
            session.SetToolActivitiesForTest(
            [
                new TurnInlayToolActivity("shared-call", "bash", TurnInlayToolStatus.Running, "First", null, DateTimeOffset.UtcNow)
                {
                    SourceMessageId = "message:first",
                },
                new TurnInlayToolActivity("shared-call", "read", TurnInlayToolStatus.Running, "Second", null, DateTimeOffset.UtcNow.AddTicks(1))
                {
                    SourceMessageId = "message",
                },
            ]);
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var session = FakeSession.CreateToolOnlyTranscript(TurnInlayToolStatus.Running);
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message];
            var control = new AgentSessionView { Session = session };
            await WaitForLayoutAsync(4);

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            Assert.False(Assert.Single(viewModel.ActiveToolActivityChips).CanOpenChildSession);

            session.ChildTaskLifecycles = [running.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child],
            };
            session.RaiseChanged(TurnInlaySessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            var chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.True(chip.CanOpenChildSession);
            Assert.Equal("child-1", chip.ChildSession!.SessionId);

            session.ChildTaskLifecycles = [];
            session.RaiseChanged(TurnInlaySessionChangeKind.Children);
            await WaitForLayoutAsync(4);

            chip = Assert.Single(viewModel.ActiveToolActivityChips);
            Assert.False(chip.CanOpenChildSession);
            Assert.Null(chip.ChildSession);
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(TurnInlayToolStatus.Completed)]
    [InlineData(TurnInlayToolStatus.Error)]
    public async Task FinishedTranscriptTaskDetailShowsOpenChildSessionAction(TurnInlayToolStatus status)
    {
        await _session.Dispatch(async () =>
        {
            var facts = CreateBoundTaskFacts(1, status, title: "Finished child", output: status == TurnInlayToolStatus.Completed ? "done" : null, error: status == TurnInlayToolStatus.Error ? "failed" : null);
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [facts.Message];
            session.ChildTaskLifecycles = [facts.Lifecycle];
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            TurnInlaySessionNavigationRequest? request = null;
            control.SessionNavigationRequested += (_, args) => request = args.Request;
            await WaitUntilAsync(() => Assert.IsType<AgentSessionViewViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            session.Messages = [CreateTaskMessage("msg-task", "tool-task", TurnInlayToolStatus.Completed, "Finished", "input", "done", null)];
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<AgentSessionViewViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var completed = CreateBoundTaskFacts(1, TurnInlayToolStatus.Completed, title: "Completed child", output: "done");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [completed.Message];
            var control = new AgentSessionView { Session = session };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<AgentSessionViewViewModel>(control.DataContext).Messages.Count == 1, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
            var tool = Assert.Single(Assert.Single(viewModel.Messages).ToolSegments);
            Assert.False(tool.CanOpenChildSession);

            session.ChildTaskLifecycles = [completed.Lifecycle];
            session.RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.ToolActivity);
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
            var running = CreateBoundTaskFacts(1, TurnInlayToolStatus.Running, title: "Running child");
            var completed = CreateBoundTaskFacts(2, TurnInlayToolStatus.Completed, title: "Completed child", output: "done");
            var session = FakeSession.CreateReady("parent-1");
            session.Messages = [running.Message, completed.Message];
            session.ChildTaskLifecycles = [running.Lifecycle, completed.Lifecycle];
            session.Capabilities = session.Capabilities with
            {
                SupportsChildSessions = true,
                ChildSessions = [running.Child, completed.Child],
            };
            var control = new AgentSessionView
            {
                FeatureToggles = TurnInlayFeatureToggles.Default with { ShowChildSessions = false },
                Session = session,
            };
            await using var mount = MountControlForPresentation(control, session);
            await WaitUntilAsync(() => Assert.IsType<AgentSessionViewViewModel>(control.DataContext).Messages.Count == 2, TimeSpan.FromSeconds(2));

            var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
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
            var control = new AgentSessionView
            {
                Session = session,
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => control.SubmitPromptAsync("blocked"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.CancelCurrentRunAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.SetModelAsync(new TurnInlayModelSelection("p", "m")));
            await Assert.ThrowsAsync<InvalidOperationException>(() => control.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Fork));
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
            var control = new AgentSessionView
            {
                AllowUserInput = false,
                InteractionMode = AgentSessionViewInteractionMode.Interactive,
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
            var approvalControl = new AgentSessionView
            {
                AllowUserInput = false,
                InteractionMode = AgentSessionViewInteractionMode.Interactive,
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
            Assert.Equal(TurnInlayApprovalReply.Once, approvalSession.LastApprovalDecision!.Reply);
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-allow-false");
            var questionControl = new AgentSessionView
            {
                AllowUserInput = false,
                InteractionMode = AgentSessionViewInteractionMode.Interactive,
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
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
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
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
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
            Assert.Equal(TurnInlayApprovalReply.Once, session.LastApprovalDecision.Reply);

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
            var control = new AgentSessionView
            {
                InteractionMode = AgentSessionViewInteractionMode.Monitor,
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
            var control = new AgentSessionView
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

            bridge.CompleteQuestion(new TurnInlayQuestionResponse("question-routed-bridge", [["continue"]]));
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
            var approvalControl = new AgentSessionView { Session = approvalSession };
            var approvalWindow = new Window { Content = approvalControl, Width = 900, Height = 700 };
            approvalWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.True(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));

            approvalControl.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            await WaitForLayoutAsync(4);

            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Border>("ApprovalCard")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<TextBox>("ComposerTextBox")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Button>("AttachButton")!));
            Assert.False(IsEffectivelyVisible(approvalControl.FindControl<Button>("SubmitButton")!));
            approvalWindow.Close();

            var questionSession = FakeSession.CreateWithQuestion("session-monitor-question", "question-monitor");
            var questionControl = new AgentSessionView { Session = questionSession };
            var questionWindow = new Window { Content = questionControl, Width = 900, Height = 700 };
            questionWindow.Show();
            await WaitForLayoutAsync(4);

            Assert.True(IsEffectivelyVisible(questionControl.FindControl<Border>("QuestionCard")!));

            questionControl.InteractionMode = AgentSessionViewInteractionMode.Monitor;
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
            var approvalControl = new AgentSessionView
            {
                HostBridge = approvalBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = approvalSession,
            };

            await approvalBridge.WaitForApprovalRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(approvalBridge.LastApprovalCancellationToken.IsCancellationRequested);

            approvalControl.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            Assert.True(approvalBridge.LastApprovalCancellationToken.IsCancellationRequested);
            approvalBridge.CompleteApproval(new TurnInlayApprovalDecision("approval-bridge-monitor", TurnInlayApprovalReply.Once));
            await WaitForLayoutAsync(4);

            Assert.Null(approvalSession.LastApprovalDecision);

            var questionBridge = new FakeHostBridge();
            var questionSession = FakeSession.CreateWithQuestion("session-question", "question-bridge-monitor");
            var questionControl = new AgentSessionView
            {
                HostBridge = questionBridge,
                RoutePendingRequestsToHostBridge = true,
                Session = questionSession,
            };

            await questionBridge.WaitForQuestionRequestAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(questionBridge.LastQuestionCancellationToken.IsCancellationRequested);

            questionControl.InteractionMode = AgentSessionViewInteractionMode.Monitor;
            Assert.True(questionBridge.LastQuestionCancellationToken.IsCancellationRequested);
            questionBridge.CompleteQuestion(new TurnInlayQuestionResponse("question-bridge-monitor", [["continue"]]));
            await WaitForLayoutAsync(4);

            Assert.Null(questionSession.LastQuestionResponse);
            return true;
        }, CancellationToken.None);
    }
}
