using Wasm2Cs.Wasi;
using Xunit;

namespace PythonWasm2Cs.Tests;

/// <summary>
/// What the assembly carries works on its own: the translated interpreter starts on the standard
/// library archive beside it and evaluates Python, with nothing of the host but that archive's
/// files in memory (tests/Shared/Host.cs).
/// </summary>
public sealed class InterpreterTests
{
    [Fact]
    public void StartsOnItsStandardLibraryAndEvaluates()
    {
        using var host = new Host();
        string value = host.EvalString("import sys, json\njson.dumps([sys.version_info[:3], 2 ** 100])");
        var version = PythonStdlib.PythonVersion.Split('.');
        Assert.Equal($"[[{version[0]}, {version[1]}, {version[2]}], 1267650600228229401496703205376]", value);
    }

    [Fact]
    public void KeepsStateBetweenEvaluations()
    {
        using var host = new Host();
        Assert.Equal("1", host.EvalString("counter = 1\nstr(counter)"));
        Assert.Equal("2", host.EvalString("counter += 1\nstr(counter)"));
    }

    [Fact]
    public void TheGuestSeesNoHostFile()
    {
        using var host = new Host();
        string value = host.EvalString(
            "import os\n" +
            "try:\n" +
            "    open('/etc/passwd')\n" +
            "    found = 'opened'\n" +
            "except FileNotFoundError:\n" +
            "    found = 'missing'\n" +
            "names = os.listdir('/')\n" +
            "found + ' ' + str('os.py' in names) + ' ' + str('etc' in names)");
        // The root is the standard library archive and nothing else.
        Assert.Equal("missing True False", value);
    }

    [Fact]
    public void ANonBlockingPipeDoesNotWait()
    {
        using var host = new Host();
        string value = host.EvalString(
            "import os\n" +
            "r, w = os.pipe()\n" +
            "os.set_blocking(r, False)\n" +
            "try:\n" +
            "    first = os.read(r, 5)\n" +
            "except BlockingIOError:\n" +
            "    first = 'would block'\n" +
            "os.write(w, b'spam')\n" +
            "second = os.read(r, 5)\n" +
            "os.close(w)\n" +
            "third = os.read(r, 5)\n" +
            "os.close(r)\n" +
            "repr((first, second, third))");
        Assert.Equal("('would block', b'spam', b'')", value);
    }

    [Fact]
    public void GivesNothingOfTheHostByDefault()
    {
        // The interpreter's WASI imports are bound to a WasiPreview1, whose default configuration
        // has no directory, no network and no process spawn.
        var config = new WasiConfig();
        Assert.Empty(config.Preopens);
        Assert.Null(config.AllowConnect);
        Assert.Null(config.AllowResolve);
        Assert.Null(config.AllowCommand);
    }
}
