using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class UnicodeSmokeTests
{
    [Fact]
    public void Smoke_commands_use_fixture_addresses_and_test_existing_sos_and_native_commands()
    {
        using var workspace = new TestWorkspace();
        var sos = Path.Combine(workspace.Root, "sos.dll");
        var commands = UnicodeSmoke.Commands(sos, [new("1234", "1240", 52)]);
        Assert.Equal([".unloadall", ".load " + sos, ".sympath .", ".chain"], commands[..4]);
        Assert.Contains("!sos.dumpobj 1234", commands);
        Assert.Contains("du 1240 L0n52", commands);
        Assert.Contains(".printf \"NATIVE: %mu\\n\", 1240", commands);
        Assert.Equal("q", commands[^1]);
    }

    [Fact]
    public void Unicode_verdict_is_based_on_rendered_value_not_label_or_exit_state()
    {
        var missing = UnicodeSmoke.Observe("completed_invocation", true, "String:      \r\nFields:\r\n");
        Assert.False(missing.UnicodePresent);
        Assert.False(missing.NativeUnicodePresent);
        var expected = new KnownValues().ExceptionMessage;
        var found = UnicodeSmoke.Observe("completed_invocation", true, "String:      " + expected + "\r\nNATIVE: " + expected + "\r\n");
        Assert.True(found.UnicodePresent);
        Assert.True(found.NativeUnicodePresent);
    }

    [Fact]
    public void Smoke_report_preserves_sos_identity_and_initialization_failure_without_inventing_string_output()
    {
        const string identity = "    C:\\installed\\sos.dll: image 10,0,15,501, API 2.0.0";
        const string failure = "SOS_HOSTING: Extension host initialization FAILED 80070005";
        var observation = UnicodeSmoke.Observe("completed_invocation", true,
            identity + "\r\n" + failure + "\r\nNo CLR runtime found.\r\n");

        Assert.Equal([identity, failure], observation.SosDiagnostics);
        Assert.Empty(observation.StringLines);
        Assert.False(observation.AsciiPresent);
        Assert.False(observation.UnicodePresent);
        Assert.False(observation.NativeUnicodePresent);

        var rendered = UnicodeSmoke.Observe("completed_invocation", true,
            "String:      ASCII: hello\r\nString:      \r\n");
        Assert.Equal(["String:      ASCII: hello", "String:      "], rendered.StringLines);
        Assert.Empty(rendered.SosDiagnostics);
    }
}
