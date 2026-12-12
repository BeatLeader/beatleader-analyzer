using beatleader_analyzer;
using beatleader_parser;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Parser.Map;

namespace Benchmark;

[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net90)]
public class SpeedBenchmark
{
    private const string MapLink = "https://r2cdn.beatsaver.com/417f22a92dc4efb0750a4ea538e45eaf50ce628b.zip";

    private BeatmapV3 map;

    [GlobalSetup]
    public void LoadMap() => map = new Parse().TryDownloadLink(MapLink);

    [Benchmark]
    public object GetRating() => new Analyze().GetRating(map, "Standard");
}
