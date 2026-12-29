using System.Diagnostics;
using System.Runtime.CompilerServices;
using PythonWasm2Cs;
using PythonWasm2Cs.Tests;

var watch = Stopwatch.StartNew();
using var host = new Host();
string value = host.EvalString("import sys, json\njson.dumps({'version': sys.version.split()[0], 'power': 2 ** 100})");
Console.WriteLine(value);
Console.WriteLine($"{(RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "NativeAOT")}, {watch.ElapsedMilliseconds} ms to the first result");
string want = $"{{\"version\": \"{PythonStdlib.PythonVersion}\", \"power\": 1267650600228229401496703205376}}";
if (value != want)
{
    Console.Error.WriteLine($"package-smoke: expected {want}");
    return 1;
}
return 0;
