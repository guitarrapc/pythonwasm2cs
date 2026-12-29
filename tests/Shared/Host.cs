using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using PythonWasm2Cs;
using Wasm2Cs.Wasi;

namespace PythonWasm2Cs.Tests;

/// <summary>
/// The least a host does to run Python on <see cref="PythonModule"/>: the standard library
/// archive unpacked into a file system in memory, the module's imports, and the calls of
/// python-wasm's embedding API (py.h) as wasmify exports it: a protobuf-framed request in guest
/// memory, a packed pointer and length back. Compiled into the tests and into the package's
/// smoke test.
/// </summary>
internal sealed class Host : IDisposable
{
    private readonly WasiPreview1 _wasi;
    private readonly PythonModule _m;
    private readonly ulong _handle;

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

    public Host()
    {
        _wasi = new WasiPreview1(new WasiConfig
        {
            Args = ["python"],
            Preopens = [new WasiPreopen("/", StdlibFileSystem())],
        });
        _m = new PythonModule(new PythonModule.Imports
        {
            WasiSnapshotPreview1 = new PythonModule.WasiImports(_wasi),
            Env = new Env(),
            Wasmify = new Wasmify(),
        });
        _m._initialize();
        _m.wasm_init();

        var request = new List<byte>();
        Bytes(request, 1, "/");
        var created = Fields(Invoke(request, PyNew));
        if (created.TryGetValue(15, out var error)) throw new InvalidOperationException("py_new: " + Encoding.UTF8.GetString(error.Bytes));
        _handle = created[1].Varint;
        if (_handle == 0) throw new InvalidOperationException("py_new gave no interpreter");
    }

    public void Dispose() => _wasi.Dispose();

    /// <summary>Evaluates <paramref name="source"/>, whose last expression is a str, and gives that string.</summary>
    public string EvalString(string source)
    {
        var request = new List<byte>();
        Varint(request, 1 << 3);
        Varint(request, _handle);
        Bytes(request, 2, source);
        var evaluated = Fields(Invoke(request, PyEval));
        if (evaluated.TryGetValue(15, out var error)) throw new InvalidOperationException("py_eval: " + Encoding.UTF8.GetString(error.Bytes));

        // The envelope: status 0 (ok), then the result node: tag 6 (str), u32 length, UTF-8.
        byte[] envelope = evaluated[1].Bytes;
        if (envelope[0] != 0) throw new InvalidOperationException($"py_eval: status {envelope[0]}");
        if (envelope[1] != 6) throw new InvalidOperationException($"py_eval: the result has tag {envelope[1]}, not str");
        int length = BinaryPrimitives.ReadInt32LittleEndian(envelope.AsSpan(2));
        return Encoding.UTF8.GetString(envelope, 6, length);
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
                if ((tag & 7) != 2) throw new InvalidOperationException($"unexpected wire type {tag & 7}");
                int n = (int)Read();
                fields[(uint)(tag >> 3)] = (0, d.AsSpan(i, n).ToArray());
                i += n;
            }
        }
        return fields;
    }

    private byte[] Invoke(List<byte> request, Func<PythonModule, int, int, long> call)
    {
        int p = _m.wasm_alloc(request.Count);
        request.ToArray().CopyTo(_m.memory.Slice((uint)p, request.Count));
        long packed = call(_m, p, request.Count);
        _m.wasm_free(p);
        uint ptr = (uint)((ulong)packed >> 32), len = (uint)packed;
        if (len == 0) return [];
        byte[] response = _m.memory.Slice(ptr, (int)len).ToArray();
        _m.wasm_free((int)ptr);
        return response;
    }
}
