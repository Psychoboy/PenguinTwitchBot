using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace PenguinTwitchBot.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MustUseResultAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "PTB0001";

    private const string MustUseAttributeName = "MustUseResultAttribute";

    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Result return value must be checked or returned",
        messageFormat: "Return value of type '{0}' is not checked or returned. Inspect it, return it, or explicitly discard it with '_ = ...'.",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Methods returning types marked with [MustUseResult] must have their return value inspected, returned, or explicitly discarded.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterOperationAction(AnalyzeExpressionStatement, OperationKind.ExpressionStatement);
        context.RegisterOperationBlockStartAction(AnalyzeOperationBlockStart);
    }

    private static void AnalyzeExpressionStatement(OperationAnalysisContext context)
    {
        var statement = (IExpressionStatementOperation)context.Operation;
        var operation = statement.Operation;

        // Explicit discard (`_ = Foo();`) or storing into a variable/property/field (`x = Foo();`, `x ??= Foo();`) is allowed here.
        // Local variables that are never read are checked separately in AnalyzeOperationBlockStart.
        if (operation is IAssignmentOperation)
        {
            return;
        }

        var resultType = operation.Type;
        if (IsMustUseResultType(resultType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                statement.Syntax.GetLocation(),
                resultType!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    private static void AnalyzeOperationBlockStart(OperationBlockStartAnalysisContext blockStartContext)
    {
        var declaredLocals = new ConcurrentDictionary<ILocalSymbol, Location>(SymbolEqualityComparer.Default);
        var readLocals = new ConcurrentDictionary<ILocalSymbol, byte>(SymbolEqualityComparer.Default);

        blockStartContext.RegisterOperationAction(ctx =>
        {
            var declarator = (IVariableDeclaratorOperation)ctx.Operation;
            var local = declarator.Symbol;
            if (local.IsImplicitlyDeclared)
            {
                return;
            }

            if (IsMustUseResultType(local.Type))
            {
                declaredLocals.TryAdd(local, declarator.Syntax.GetLocation());
            }
        }, OperationKind.VariableDeclarator);

        blockStartContext.RegisterOperationAction(ctx =>
        {
            var localRef = (ILocalReferenceOperation)ctx.Operation;
            if (!IsMustUseResultType(localRef.Local.Type))
            {
                return;
            }

            // Writing directly to the local (`r = ...`) or passing as `out r` does not count as checking/reading it.
            if (localRef.Parent is ISimpleAssignmentOperation assignment &&
                ReferenceEquals(assignment.Target, localRef))
            {
                return;
            }

            if (localRef.Parent is IArgumentOperation argument &&
                argument.Parameter?.RefKind == RefKind.Out)
            {
                return;
            }

            readLocals.TryAdd(localRef.Local, 0);
        }, OperationKind.LocalReference);

        blockStartContext.RegisterOperationBlockEndAction(endContext =>
        {
            foreach (var kvp in declaredLocals)
            {
                if (!readLocals.ContainsKey(kvp.Key))
                {
                    endContext.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        kvp.Value,
                        kvp.Key.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                }
            }
        });
    }

    private static bool IsMustUseResultType(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            named.TypeArguments.Length == 1)
        {
            return IsMustUseResultType(named.TypeArguments[0]);
        }

        if (named.TypeArguments.Length == 1 &&
            named.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks" &&
            (named.Name == "Task" || named.Name == "ValueTask"))
        {
            return IsMustUseResultType(named.TypeArguments[0]);
        }

        var definition = named.OriginalDefinition;
        foreach (var attribute in definition.GetAttributes())
        {
            if (attribute.AttributeClass?.Name == MustUseAttributeName)
            {
                return true;
            }
        }

        return false;
    }
}
