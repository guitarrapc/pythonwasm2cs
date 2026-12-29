namespace PythonWasm2Cs;

/// <summary>
/// The standard library that goes with <see cref="PythonModule"/>: python-wasm's
/// <c>python_stdlib.zip</c>, a trimmed copy of CPython's <c>Lib/</c> tree of the release the
/// interpreter is built from. The interpreter has no module of the standard library inside it, so
/// a host unpacks the archive into the file system it gives the guest and passes that directory
/// to <c>py_new</c>.
/// </summary>
public static class PythonStdlib
{
    /// <summary>The CPython release the interpreter and the archive are built from.</summary>
    public const string PythonVersion = "3.14.6";

    /// <summary>Opens the archive, a zip file whose entries are paths below <c>Lib/</c>. The caller disposes the stream.</summary>
    public static Stream OpenZip() =>
        typeof(PythonStdlib).Assembly.GetManifestResourceStream("PythonWasm2Cs.stdlib.zip")
        ?? throw new InvalidOperationException("PythonWasm2Cs: the standard library archive is missing from the assembly");
}
