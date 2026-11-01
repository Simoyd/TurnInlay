using OpenCodeAvalonia.DumpMcp;
using Xunit;

namespace OpenCodeAvalonia.DumpMcp.Tests;

public sealed class UnicodeSmokeTests
{
    [Fact]
    public void Smoke_commands_use_fixture_addresses_and_test_existing_sos_and_native_commands()
    {
        using var workspace = new TestWorkspace();
        var commands = UnicodeSmoke.Commands(Path.Combine(workspace.Root, "sos.dll"), [new("1234", "1240", 52)]);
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
}
