using BenchmarkDotNet.Running;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Benchmark;

internal static class Program
{
    private const string Usage = """
        Usage: Benchmark <command>

        Reports (map: BeatSaver download link, zip file or map folder)
          overview <map> [output.html]      ratings, patterns, walls and hardest swings
          swings <map> [output.html]        every swing with the values behind its difficulty and tech
          --no-open                         don't open the report in the browser

        Speed
          speed                             BenchmarkDotNet run of the analyzer (Release build)

        Parity model (trained in beatsaber-replays-ai-2, paritymodel)
          paritymaps <parity3 folder> <output folder> [--force]
                                            the maps as the analyzer sees them, for the training
          parityml-verify <parity_reference.json.gz> <parity maps folder>
                                            compares the C# model with the Python one on reference maps
          paritybench <parity maps folder> [count]
                                            time per map with and without the model
          parityoracle <labels.json.gz> <parity maps folder> <output.csv>
                                            ratings with the model and with the players' own swings in its place
          --maps <folder>[;<folder>...]     map caches of the parity commands (default: maps). Missing maps are
                                            downloaded from BeatSaver into the first one.
        """;

    private static async Task Main(string[] arguments)
    {
        var args = arguments.ToList();
        string mapFolders = TakeOption(args, "--maps") ?? "maps";
        bool force = args.Remove("--force");
        bool open = !args.Remove("--no-open");

        // From an IDE, without arguments
        if (args.Count == 0)
        {
            Console.WriteLine(Usage);
            Console.Write("\nCommand: ");
            args = (Console.ReadLine() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        string Argument(int index, string defaultValue) => args.Count > index ? args[index] : defaultValue;

        switch (Argument(0, ""))
        {
            case "overview" when args.Count > 1:
                MapReports.Overview(args[1], Argument(2, "overview.html"), open);
                break;
            case "swings" when args.Count > 1:
                MapReports.Swings(args[1], Argument(2, "swings.html"), open);
                break;
            case "speed":
                BenchmarkRunner.Run<SpeedBenchmark>();
                break;
            case "paritymaps" when args.Count > 2:
                await ParityMapExport.Run(args[1], args[2], new MapCache(mapFolders), force);
                break;
            case "parityml-verify" when args.Count > 2:
                await ParityModelCheck.Run(args[1], args[2], new MapCache(mapFolders));
                break;
            case "paritybench" when args.Count > 1:
                await ParityModelSpeed.Run(args[1], int.Parse(Argument(2, "200")), new MapCache(mapFolders));
                break;
            case "parityoracle" when args.Count > 3:
                await ParityOracle.Run(args[1], args[2], args[3], new MapCache(mapFolders));
                break;
            default:
                Console.WriteLine(Usage);
                break;
        }
    }

    private static string TakeOption(List<string> args, string name)
    {
        int index = args.IndexOf(name);
        if (index < 0 || index + 1 >= args.Count) return null;
        string value = args[index + 1];
        args.RemoveRange(index, 2);
        return value;
    }
}
