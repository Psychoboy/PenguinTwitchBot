using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using PenguinTwitchBot.Analyzers;

namespace PenguinTwitchBot.Test.Analyzers;

public class MustUseResultAnalyzerTests
{
    private const string ResultStubs = """
        using System;
        using System.Threading.Tasks;

        namespace PenguinTwitchBot.Bot.Common.Results
        {
            [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class, Inherited = false)]
            public sealed class MustUseResultAttribute : Attribute;

            [MustUseResult]
            public readonly record struct Result
            {
                public bool IsSuccess { get; }
                public bool IsFailure => !IsSuccess;
                public static Result Ok() => default;
            }

            [MustUseResult]
            public readonly record struct Result<T>
            {
                public bool IsSuccess { get; }
                public static Result<T> Ok(T value) => default;
            }

            [MustUseResult]
            public readonly record struct CommandResult
            {
                public bool ShouldApplyCooldown { get; }
                public static CommandResult Ok() => default;
            }

            [MustUseResult]
            public readonly record struct SubActionResult
            {
                public bool IsCompleted { get; }
                public static SubActionResult Completed() => default;
            }
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnosticsAsync(string userCode)
    {
        var syntaxTrees = new[]
        {
            CSharpSyntaxTree.ParseText(ResultStubs),
            CSharpSyntaxTree.ParseText(userCode)
        };

        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .ToList();

        var compilation = CSharpCompilation.Create(
            "AnalyzerTestAssembly",
            syntaxTrees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new MustUseResultAnalyzer());
        var withAnalyzers = compilation.WithAnalyzers(analyzers);
        var diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        return diagnostics.Where(d => d.Id == MustUseResultAnalyzer.DiagnosticId).ToImmutableArray();
    }

    [Fact]
    public async Task UncapturedSyncResult_ReportsPTB0001()
    {
        const string code = """
            using PenguinTwitchBot.Bot.Common.Results;

            public class Sample
            {
                private Result DoWork() => Result.Ok();
                public void Run()
                {
                    DoWork();
                }
            }
            """;

        var diagnostics = await GetAnalyzerDiagnosticsAsync(code);
        var diag = Assert.Single(diagnostics);
        Assert.Equal(MustUseResultAnalyzer.DiagnosticId, diag.Id);
        Assert.Equal(DiagnosticSeverity.Error, diag.Severity);
    }

    [Fact]
    public async Task UncapturedAsyncCommandResult_ReportsPTB0001()
    {
        const string code = """
            using System.Threading.Tasks;
            using PenguinTwitchBot.Bot.Common.Results;

            public class Sample
            {
                private Task<CommandResult> HandleAsync() => Task.FromResult(CommandResult.Ok());
                public async Task<CommandResult> OnCommand()
                {
                    await HandleAsync();
                    return CommandResult.Ok();
                }
            }
            """;

        var diagnostics = await GetAnalyzerDiagnosticsAsync(code);
        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task UnawaitedTaskCommandResult_ReportsPTB0001()
    {
        const string code = """
            using System.Threading.Tasks;
            using PenguinTwitchBot.Bot.Common.Results;

            public class Sample
            {
                private Task<CommandResult> HandleAsync() => Task.FromResult(CommandResult.Ok());
                public void Run()
                {
                    HandleAsync();
                }
            }
            """;

        var diagnostics = await GetAnalyzerDiagnosticsAsync(code);
        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task CapturedButNeverReadLocalResult_ReportsPTB0001()
    {
        const string code = """
            using System.Threading.Tasks;
            using PenguinTwitchBot.Bot.Common.Results;

            public class Sample
            {
                private Task<SubActionResult> ExecuteAsync() => Task.FromResult(SubActionResult.Completed());
                public async Task Run()
                {
                    var result = await ExecuteAsync();
                }
            }
            """;

        var diagnostics = await GetAnalyzerDiagnosticsAsync(code);
        Assert.Single(diagnostics);
    }

    [Fact]
    public async Task ReturnedInspectedAndExplicitlyDiscardedResults_ReportZeroDiagnostics()
    {
        const string code = """
            using System.Threading.Tasks;
            using PenguinTwitchBot.Bot.Common.Results;

            public class Sample
            {
                private Task<CommandResult> HandleAsync() => Task.FromResult(CommandResult.Ok());
                private Task<Result<string>> EnterAsync() => Task.FromResult(Result<string>.Ok("ok"));

                public Task<CommandResult> ReturnDirectly() => HandleAsync();

                public async Task<CommandResult> InspectResult()
                {
                    var enter = await EnterAsync();
                    return enter.IsSuccess ? CommandResult.Ok() : await HandleAsync();
                }

                public async Task ExplicitDiscard()
                {
                    _ = await HandleAsync();
                }

                public SubActionResult CoalesceAssignedAndReturned(SubActionResult? first, SubActionResult second)
                {
                    first ??= second;
                    return first.Value;
                }
            }
            """;

        var diagnostics = await GetAnalyzerDiagnosticsAsync(code);
        Assert.Empty(diagnostics);
    }
}
