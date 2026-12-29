using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Wasm2Cs.Wasi;
using Xunit;

namespace PythonWasm2Cs.Tests;

/// <summary>
/// What the assembly carries works on its own: the translated interpreter starts on the standard
/// library archive beside it and evaluates Python, with nothing of the host but that archive's
/// files in memory. The calls are python-wasm's embedding API (py.h) as wasmify exports it:
/// a protobuf-framed request in guest memory, a packed pointer and length back.
/// </summary>
public sealed class InterpreterTests
{
    // py_eval and py_new, by their method numbers in the wasmify bridge (python_wasm2go.go).
    private static long PyEval(PythonModule m, int ptr, int len) => m.w_0_10(ptr, len);
    private static long PyNew(PythonModule m, int ptr, int len) => m.w_0_20(ptr, len);

    private sealed class Env : PythonModule.IEnv
    {
        public int __cxa_allocate_exception(PythonModule m, int size) => m.wasm_alloc(size == 0 ? 64 : size);
        public void __cxa_throw(PythonModule m, int p0, int p1, int p2) => throw new InvalidOperationException("C++ exception thrown");
        public int getpid(PythonModule m) => 0;
        public int dlopen(PythonModule m, int p0, int p1) => 0;
        public int dlerror(PythonModule m) => 0;
        public int dlsym(PythonModule m, int p0, int p1) => 0;
    }

    private sealed class Wasmify : PythonModule.IWasmify
    {
        public long callback_invoke(PythonModule m, int p0, int p1, int p2, int p3) => 0;
    }

    private static MemoryFileSystem StdlibFileSystem()
    {
        var fs = new MemoryFileSystem();
        using var zip = new ZipArchive(PythonStdlib.OpenZip(), ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName.EndsWith('/'))
            {
                fs.AddDirectory(entry.FullName.TrimEnd('/'));
                continue;
            }
            using var data = new MemoryStream();
            using (var s = entry.Open()) s.CopyTo(data);
            fs.AddFile(entry.FullName, data.ToArray());
        }
        return fs;
    }

    private static void Varint(List<byte> b, ulong v)
    {
        while (v >= 0x80) { b.Add((byte)(v | 0x80)); v >>= 7; }
        b.Add((byte)v);
    }

    private static void Bytes(List<byte> b, uint field, string s)
    {
        byte[] u = Encoding.UTF8.GetBytes(s);
        Varint(b, field << 3 | 2);
        Varint(b, (ulong)u.Length);
        b.AddRange(u);
    }

    /// <summary>The fields of a response: varints by value, length-delimited ones by their bytes.</summary>
    private static Dictionary<uint, (ulong Varint, byte[] Bytes)> Fields(byte[] d)
    {
        var fields = new Dictionary<uint, (ulong, byte[])>();
        int i = 0;
        ulong Read()
        {
            ulong v = 0;
            for (int shift = 0; ; shift += 7)
            {
                byte c = d[i++];
                v |= (ulong)(c & 0x7f) << shift;
                if (c < 0x80) return v;
            }
        }
        while (i < d.Length)
        {
            ulong tag = Read();
            if ((tag & 7) == 0) fields[(uint)(tag >> 3)] = (Read(), []);
            else
            {
                Assert.Equal(2UL, tag & 7);
                int n = (int)Read();
                fields[(uint)(tag >> 3)] = (0, d.AsSpan(i, n).ToArray());
                i += n;
            }
        }
        return fields;
    }

    private static byte[] Invoke(PythonModule m, List<byte> request, Func<PythonModule, int, int, long> call)
    {
        int p = m.wasm_alloc(request.Count);
        request.ToArray().CopyTo(m.memory.Slice((uint)p, request.Count));
        long packed = call(m, p, request.Count);
        m.wasm_free(p);
        uint ptr = (uint)((ulong)packed >> 32), len = (uint)packed;
        if (len == 0) return [];
        byte[] response = m.memory.Slice(ptr, (int)len).ToArray();
        m.wasm_free((int)ptr);
        return response;
    }

    [Fact]
    public void StartsOnItsStandardLibraryAndEvaluates()
    {
        using var wasi = new WasiPreview1(new WasiConfig
        {
            Args = ["python"],
            Preopens = [new WasiPreopen("/", StdlibFileSystem())],
        });
        var m = new PythonModule(new PythonModule.Imports
        {
            WasiSnapshotPreview1 = new PythonModule.WasiImports(wasi),
            Env = new Env(),
            Wasmify = new Wasmify(),
        });
        m._initialize();
        m.wasm_init();

        var request = new List<byte>();
        Bytes(request, 1, "/");
        var created = Fields(Invoke(m, request, PyNew));
        Assert.False(created.ContainsKey(15), "py_new reported an error");
        ulong handle = created[1].Varint;
        Assert.NotEqual(0UL, handle);

        request = [];
        Varint(request, 1 << 3);
        Varint(request, handle);
        Bytes(request, 2, "import sys, json\njson.dumps([sys.version_info[:3], 2 ** 100])");
        var evaluated = Fields(Invoke(m, request, PyEval));
        Assert.False(evaluated.ContainsKey(15), "py_eval reported an error");

        // The envelope: status 0 (ok), then the result node: tag 6 (str), u32 length, UTF-8.
        byte[] envelope = evaluated[1].Bytes;
        Assert.Equal(0, envelope[0]);
        Assert.Equal(6, envelope[1]);
        int length = BinaryPrimitives.ReadInt32LittleEndian(envelope.AsSpan(2));
        string value = Encoding.UTF8.GetString(envelope, 6, length);
        var version = PythonStdlib.PythonVersion.Split('.');
        Assert.Equal($"[[{version[0]}, {version[1]}, {version[2]}], 1267650600228229401496703205376]", value);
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
