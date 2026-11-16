using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using System.Collections;
using System.Runtime.CompilerServices;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests
{
    [Fact]
    public async Task CollapsedWorkingDoesNotMaterializeChildrenOrRequestMarkdown()
    {
        await _session.Dispatch(async () =>
        {
            var parses = 0;
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
            var children = Enumerable.Range(0, 20).Select(index => WorkingRow($"hidden-{index}", kind: OpenCodeTranscriptSemanticRowKind.Working))
                .Select(row => row with { Message = row.Message with { Parts = [new OpenCodeTextMessagePart("# " + row.StableId, OpenCodeTextFormat.Markdown)] } }).ToArray();
            var final = WorkingRow("final", kind: OpenCodeTranscriptSemanticRowKind.Final);
            OpenCodeTranscriptSemanticRow[] rows = [prompt, .. children, final];
            session.Messages = rows.Select(row => row.Message).ToArray();
            session.TranscriptBaseline = new([]) { CurrentRows = rows };
            var control = new OpenCodeControl(text => { Interlocked.Increment(ref parses); return OpenCodeMarkdownRenderer.Render(text); }) { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForLayoutAsync(4);
                var vm = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
                var working = vm.Messages[1].Blocks.Single().Working!;
                Assert.False(working.IsExpanded);
                Assert.Empty(working.Messages);
                Assert.Equal(0, parses);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), item =>
                    item.DataContext is OpenCodeMessageViewItem message && message.Id.StartsWith("hidden-", StringComparison.Ordinal));
                var toggle = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "WorkingDetailToggleButton" && button.IsEffectivelyVisible);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(4);
                await vm.DrainRenderOperationsAsync();
                await WaitForLayoutAsync(2);
                Assert.Equal(20, working.Messages.Count);
                Assert.Equal(20, parses);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitForLayoutAsync(3);
                Assert.Empty(working.Messages);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), item =>
                    item.DataContext is OpenCodeMessageViewItem message && message.Id.StartsWith("hidden-", StringComparison.Ordinal));
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task WarmTabSwitchesReleaseVisualsWithoutReparsingOrGrowingOwnerMaps()
    {
        await _session.Dispatch(async () =>
        {
            var parses = 0;
            var session = FakeSession.CreateMarkdownMessage();
            session.UpdateTailMarkdownText("# Warm content");
            var control = new OpenCodeControl(text => { Interlocked.Increment(ref parses); return OpenCodeMarkdownRenderer.Render(text); }) { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForLayoutAsync(4);
                var vm = (OpenCodeControlViewModel)control.DataContext!;
                await vm.DrainRenderOperationsAsync(); await WaitForLayoutAsync(3);
                Assert.Equal(1, parses);
                var retired = new List<WeakReference>();
                for (var i = 0; i < 12; i++)
                {
                    retired.Add(CaptureMaterializedText(window));
                    window.Content = null;
                    await control.DrainPresentationAsync();
                    Assert.Empty(vm.Messages);
                    Assert.Empty(control.FindControl<ItemsRepeater>("TranscriptItems")!.Children);
                    Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messagesById"));
                    window.Content = control;
                    await WaitUntilAsync(() => vm.Messages.Count == 1 && vm.Messages[0].TextBlocks.Count > 0, TimeSpan.FromSeconds(2));
                    await WaitForLayoutAsync(2);
                    Assert.Equal(1, parses);
                    Assert.Single(ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache"));
                }
                await control.ResetAsync(); await WaitForInitialTranscriptFollowAsync();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Assert.All(retired, reference => Assert.False(reference.IsAlive));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messageRenderCache"));
                Assert.Empty(ReadNonPublicField<IDictionary>(vm, "_messagesById"));
                GC.KeepAlive(control);
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CaptureMaterializedText(Window window) =>
        new(window.GetVisualDescendants().OfType<SelectableTextBlock>().First(block => block.IsEffectivelyVisible));

    [Fact]
    public async Task DeferredTemplateReleasesItsBodyAndHasNoSourceSubscriptionAfterCollapse()
    {
        await _session.Dispatch(async () =>
        {
            var builds = 0;
            var source = new OpenCodeMessageViewItem("fixture");
            var deferred = new DeferredTranscriptContent
            {
                DataContext = source,
                BodyTemplate = new FuncDataTemplate(typeof(OpenCodeMessageViewItem), (_, _) => { builds++; return new Border { Child = new TextBlock { Text = "body" } }; }),
            };
            Assert.Null(deferred.Child);
            Assert.Equal(0, builds);
            var references = new List<WeakReference>();
            for (var index = 0; index < 20; index++) references.Add(OpenThenCloseDeferred(deferred));
            Assert.Equal(20, builds);
            Assert.Null(deferred.Child);
            await WaitForLayoutAsync(2);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Assert.All(references, reference => Assert.False(reference.IsAlive));
            GC.KeepAlive(deferred); GC.KeepAlive(source);
            return true;
        }, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenThenCloseDeferred(DeferredTranscriptContent deferred)
    {
        deferred.IsContentEnabled = true;
        var reference = new WeakReference(deferred.Child!);
        deferred.IsContentEnabled = false;
        return reference;
    }

    [Fact]
    public async Task ClosedWorkingSourceRemovalEvictsOnlyItsMarkdownOwner()
    {
        await _session.Dispatch(async () =>
        {
            var session = FakeSession.CreateRich();
            session.Capabilities = session.Capabilities with { SupportsMarkdown = true };
            var prompt = WorkingRow("prompt", OpenCodeMessageRole.User);
            var work = WorkingRow("work", kind: OpenCodeTranscriptSemanticRowKind.Working);
            work = work with { Message = work.Message with { Parts = [new OpenCodeTextMessagePart("# Retired body", OpenCodeTextFormat.Markdown)] } };
            var final = WorkingRow("final", kind: OpenCodeTranscriptSemanticRowKind.Final);
            final = final with { Message = final.Message with { Parts = [new OpenCodeTextMessagePart("# Current body", OpenCodeTextFormat.Markdown)] } };
            session.Messages = [prompt.Message, work.Message, final.Message];
            session.TranscriptBaseline = new([]) { CurrentRows = [prompt, work, final] };
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 760, Height = 700, Content = control };
            try
            {
                window.Show(); await WaitForLayoutAsync(4);
                var vm = (OpenCodeControlViewModel)control.DataContext!;
                var working = vm.Messages[1].Blocks.Single().Working!;
                vm.SetTranscriptDetailExpansion(working, true);
                await WaitForLayoutAsync(3); await vm.DrainRenderOperationsAsync(); await WaitForLayoutAsync(2);
                var cache = ReadNonPublicField<IDictionary>(vm, "_markdownRenderCache");
                Assert.True(cache.Contains("# Retired body")); Assert.True(cache.Contains("# Current body"));
                vm.SetTranscriptDetailExpansion(working, false);
                session.Messages = [prompt.Message, final.Message];
                session.TranscriptBaseline = new([]) { CurrentRows = [prompt, final] };
                session.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
                await WaitForLayoutAsync(4);
                Assert.False(cache.Contains("# Retired body"));
                Assert.True(cache.Contains("# Current body"));
            }
            finally { window.Close(); await control.ResetAsync(); await session.DisposeAsync(); }
            return true;
        }, CancellationToken.None);
    }
}
