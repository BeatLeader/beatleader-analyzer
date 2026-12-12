#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// The network's scores of a hand's swings: Backhand and Forehand for each parity, Keep for keeping the parity of the
/// previous swing, Merge when positive for a swing hit together with the previous one, and the cut direction as vectors for
/// each parity.
/// </summary>
public record NetworkScores(float[] Backhand, float[] Forehand, float[] Keep, float[] Merge,
    (float X, float Y)[] ForehandDirection, (float X, float Y)[] BackhandDirection);

/// <summary>The neural network of the parity model (parity_nn.onnx), which reads both hands together.</summary>
internal static class ParityNetwork
{
    private static readonly ThreadLocal<InferenceSession> Session = new(() => new InferenceSession(MlParityModel.Resource("parity_nn.onnx"),
        new SessionOptions { IntraOpNumThreads = 1, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL }));

    public static (NetworkScores A, NetworkScores B) Run(float[][] handA, float[][] handB)
    {
        List<NamedOnnxValue> inputs = [NamedOnnxValue.CreateFromTensor("xa", ToTensor(handA)), NamedOnnxValue.CreateFromTensor("xb", ToTensor(handB))];
        using var outputs = Session.Value!.Run(inputs);
        float[] Output(string name) => outputs.First(o => o.Name == name).AsTensor<float>().ToArray();

        NetworkScores Scores(string hand)
        {
            var parity = Output($"unary_{hand}");
            var direction = Output($"dir_{hand}");
            return new NetworkScores(
                Backhand: Column(parity, 2, 0),
                Forehand: Column(parity, 2, 1),
                Keep: Output($"stay_{hand}"),
                Merge: Output($"merge_{hand}"),
                ForehandDirection: Column(direction, 4, 0).Zip(Column(direction, 4, 1), (x, y) => (x, y)).ToArray(),
                BackhandDirection: Column(direction, 4, 2).Zip(Column(direction, 4, 3), (x, y) => (x, y)).ToArray());
        }
        return (Scores("a"), Scores("b"));
    }

    private static float[] Column(float[] matrix, int columns, int column) =>
        Enumerable.Range(0, matrix.Length / columns).Select(row => matrix[row * columns + column]).ToArray();

    private static DenseTensor<float> ToTensor(float[][] rows) =>
        new(rows.SelectMany(row => row).ToArray(), new[] { 1, rows.Length, ParityFeatures.NetworkInputCount });
}
