using BenchmarkDotNet.Running;
using HfsReader.Benchmarks;

// Run all benchmarks
BenchmarkSwitcher.FromAssembly(typeof(HfsDiskBenchmarks).Assembly).Run(args);
