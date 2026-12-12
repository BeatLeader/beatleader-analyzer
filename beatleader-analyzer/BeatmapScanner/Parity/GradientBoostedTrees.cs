#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Analyzer.BeatmapScanner.Parity;

/// <summary>
/// An XGBoost binary classifier, exported by production.py (write_trees) of beatsaber-replays-ai-2's paritymodel.
///
/// The file is gzipped, little endian: the number of forests (int32), then for each forest its base logit (float64) and
/// number of trees (int32), then for each tree its number of nodes (int32) and the nodes: left child, right child, feature
/// (int32) and threshold (float32). A leaf has -1 as left child and its value as threshold.
///
/// The walk has no branches and takes the same number of steps for every row, which lets the CPU run several at once. It
/// needs the right child to be right after the left one, as XGBoost writes them, and leaves that lead back to themselves.
/// </summary>
internal sealed class GradientBoostedTrees
{
    private const int FeatureBits = 8;
    private const int FeatureMask = (1 << FeatureBits) - 1;
    private const int RowsPerBlock = 64;

    private readonly double baseLogit;
    private readonly Node[] nodes;
    private readonly Tree[] trees;

    private readonly record struct Node(int LeftChildAndFeature, float Threshold, float Value)
    {
        // Below the threshold goes to the left child, the rest (with NaN thresholds) to the right one
        public int Next(float[] row) =>
            (LeftChildAndFeature >> FeatureBits) + (row[LeftChildAndFeature & FeatureMask] < Threshold ? 0 : 1);
    }

    private readonly record struct Tree(int Root, int Depth);

    private GradientBoostedTrees(BinaryReader reader)
    {
        baseLogit = reader.ReadDouble();
        trees = new Tree[reader.ReadInt32()];
        var allNodes = new List<Node>();
        for (int i = 0; i < trees.Length; i++) trees[i] = ReadTree(reader, allNodes);
        nodes = allNodes.ToArray();
    }

    public static List<GradientBoostedTrees> Load(byte[] gzipped)
    {
        using var gzip = new GZipStream(new MemoryStream(gzipped), CompressionMode.Decompress);
        using var reader = new BinaryReader(gzip);
        int count = reader.ReadInt32();
        return Enumerable.Range(0, count).Select(_ => new GradientBoostedTrees(reader)).ToList();
    }

    /// <summary>Logit of the probability of each row</summary>
    public double[] Logits(float[][] rows)
    {
        var logits = new double[rows.Length];
        Array.Fill(logits, baseLogit);
        // By blocks of rows, so the nodes of a tree stay in the CPU's cache
        for (int start = 0; start < rows.Length; start += RowsPerBlock)
        {
            int end = Math.Min(start + RowsPerBlock, rows.Length);
            foreach (var tree in trees) AddTree(tree, rows, logits, start, end);
        }
        return logits;
    }

    // Four rows at a time: the CPU overlaps their walks
    private void AddTree(Tree tree, float[][] rows, double[] logits, int start, int end)
    {
        var nodes = this.nodes;
        int i = start;
        for (; i + 4 <= end; i += 4)
        {
            float[] rowA = rows[i], rowB = rows[i + 1], rowC = rows[i + 2], rowD = rows[i + 3];
            int a = tree.Root, b = tree.Root, c = tree.Root, d = tree.Root;
            for (int depth = 0; depth < tree.Depth; depth++)
            {
                a = nodes[a].Next(rowA);
                b = nodes[b].Next(rowB);
                c = nodes[c].Next(rowC);
                d = nodes[d].Next(rowD);
            }
            logits[i] += nodes[a].Value;
            logits[i + 1] += nodes[b].Value;
            logits[i + 2] += nodes[c].Value;
            logits[i + 3] += nodes[d].Value;
        }
        for (; i < end; i++)
        {
            int node = tree.Root;
            for (int depth = 0; depth < tree.Depth; depth++) node = nodes[node].Next(rows[i]);
            logits[i] += nodes[node].Value;
        }
    }

    private static Tree ReadTree(BinaryReader reader, List<Node> nodes)
    {
        int root = nodes.Count;
        var depths = new int[reader.ReadInt32()];
        for (int i = 0; i < depths.Length; i++)
        {
            int left = reader.ReadInt32(), right = reader.ReadInt32(), feature = reader.ReadInt32();
            float threshold = reader.ReadSingle();
            if (left < 0)
            {
                // NaN always goes to the right child: the leaf itself
                nodes.Add(new Node((root + i - 1) << FeatureBits, float.NaN, threshold));
                continue;
            }
            if (right != left + 1) throw new InvalidDataException("A right child isn't right after the left one");
            if (feature is < 0 or > FeatureMask) throw new InvalidDataException($"Feature {feature} doesn't fit in {FeatureBits} bits");

            depths[left] = depths[right] = depths[i] + 1;
            nodes.Add(new Node((root + left) << FeatureBits | feature, threshold, 0));
        }
        return new Tree(root, depths.Max());
    }
}
