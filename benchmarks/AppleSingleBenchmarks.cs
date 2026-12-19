using BenchmarkDotNet.Attributes;

namespace AppleSingleReader.Benchmarks;

[MemoryDiagnoser]
public class AppleSingleBenchmarks
{
    private MemoryStream _single = null!;
    private MemoryStream _double = null!;
    private AppleSingleFile _file = null!;
    private byte[] _header = null!;

    [GlobalSetup]
    public void Setup()
    {
        string samples = Path.Combine(AppContext.BaseDirectory, "Samples");

        // Six entries, with a 40-byte data fork and a 1,854-byte resource fork.
        _single = new MemoryStream(File.ReadAllBytes(Path.Combine(samples, "Résumé ƒ.as")));

        // A macOS ._ file with Finder information, an extended attribute and the resource fork.
        _double = new MemoryStream(File.ReadAllBytes(Path.Combine(samples, "Résumé ƒ.appledouble")));

        _file = new AppleSingleFile(_single);
        _header = _single.ToArray()[..AppleSingleHeader.Size];
    }

    [Benchmark(Description = "Open AppleSingle (6 entries)")]
    public AppleSingleFile OpenSingle()
    {
        _single.Position = 0;
        return new AppleSingleFile(_single);
    }

    [Benchmark(Description = "Open AppleDouble (._ file)")]
    public AppleSingleFile OpenDouble()
    {
        _double.Position = 0;
        return new AppleSingleFile(_double);
    }

    [Benchmark(Description = "Parse header")]
    public AppleSingleHeader ParseHeader() => new(_header);

    [Benchmark(Description = "Read resource fork")]
    public byte[] ReadResourceFork() => _file.GetResourceFork();
}
