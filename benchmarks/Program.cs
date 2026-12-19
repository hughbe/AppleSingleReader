using BenchmarkDotNet.Running;
using AppleSingleReader.Benchmarks;

BenchmarkRunner.Run<AppleSingleBenchmarks>(args: args);
