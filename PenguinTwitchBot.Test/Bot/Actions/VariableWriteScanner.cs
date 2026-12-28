using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PenguinTwitchBot.Test.Bot.Actions
{
    /// <summary>
    /// Reads the bot's source to find which action variables each sub-action and trigger sets.
    /// Names built at runtime (such as raffle_winner_{n}) can't be read this way and are ignored.
    /// </summary>
    internal sealed class VariableWriteScanner
    {
        private static readonly string[] AddMethods = ["TryAdd", "Add", "AddOrUpdate", "GetOrAdd"];

        private readonly ILookup<string, MethodDeclarationSyntax> _methods;
        private readonly ILookup<string, InvocationExpressionSyntax> _calls;
        private readonly Dictionary<string, string> _constants;

        public IReadOnlyList<ClassDeclarationSyntax> Classes { get; }

        public VariableWriteScanner([CallerFilePath] string thisFile = "")
        {
            var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "PenguinTwitchBot", "Bot"));
            var nodes = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .AsParallel()
                .SelectMany(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetRoot().DescendantNodes())
                .ToList();

            Classes = nodes.OfType<ClassDeclarationSyntax>().ToList();
            _methods = nodes.OfType<MethodDeclarationSyntax>()
                .Where(m => m.Body != null || m.ExpressionBody != null)
                .ToLookup(m => m.Identifier.Text);
            _calls = nodes.OfType<InvocationExpressionSyntax>().ToLookup(CalledName);
            _constants = nodes.OfType<FieldDeclarationSyntax>()
                .Where(f => f.Modifiers.Any(SyntaxKind.ConstKeyword) || f.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
                .SelectMany(f => f.Declaration.Variables)
                .Where(v => v.Initializer?.Value is LiteralExpressionSyntax { Token.Value: string })
                .GroupBy(v => $"{ClassOf(v)}.{v.Identifier.Text}")
                .ToDictionary(g => g.Key, g => ((LiteralExpressionSyntax)g.First().Initializer!.Value).Token.ValueText);
        }

        public IEnumerable<InvocationExpressionSyntax> CallsTo(string method) => _calls[method];

        public HashSet<string> WrittenTo(MethodDeclarationSyntax method, string variable)
        {
            var walk = new Walk(false);
            AddHeld(method, variable, int.MaxValue, walk);
            return walk.Keys;
        }

        /// <summary>
        /// Keys in a dictionary argument when the call is made. With <paramref name="followCallers"/>, also the keys
        /// callers put in a dictionary they handed to the method.
        /// </summary>
        public HashSet<string> PassedTo(ExpressionSyntax argument, bool followCallers = true)
        {
            var walk = new Walk(followCallers);
            AddExpression(argument, walk);
            return walk.Keys;
        }

        /// <summary>Members of an enum or constants class an expression can evaluate to, following locals and parameters.</summary>
        public IEnumerable<string> MembersOf(ExpressionSyntax expression, string type)
        {
            var direct = expression.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>()
                .Where(m => TypeName(m.Expression) == type)
                .Select(m => m.Name.Identifier.Text)
                .ToList();
            if (direct.Count > 0 || expression is not IdentifierNameSyntax name) return direct;

            if (ParameterIndex(expression) is { } index)
                return CallersOf(expression).SelectMany(c => MembersOf(c.ArgumentList.Arguments[index].Expression, type));

            return MethodOf(expression)!.DescendantNodes().OfType<VariableDeclaratorSyntax>()
                .Where(v => v.Identifier.Text == name.Identifier.Text && v.Initializer != null)
                .SelectMany(v => MembersOf(v.Initializer!.Value, type));
        }

        public string? Text(ExpressionSyntax? expression) => expression switch
        {
            LiteralExpressionSyntax { Token.Value: string text } => text,
            IdentifierNameSyntax id => _constants.GetValueOrDefault($"{ClassOf(id)}.{id.Identifier.Text}"),
            MemberAccessExpressionSyntax member => _constants.GetValueOrDefault($"{TypeName(member.Expression)}.{member.Name.Identifier.Text}"),
            _ => null
        };

        public static MethodDeclarationSyntax? MethodOf(SyntaxNode node) => node.FirstAncestorOrSelf<MethodDeclarationSyntax>();

        public int? ParameterIndex(ExpressionSyntax expression)
        {
            if (expression is not IdentifierNameSyntax id || MethodOf(expression) is not { } method) return null;
            var index = method.ParameterList.Parameters.IndexOf(p => p.Identifier.Text == id.Identifier.Text);
            return index < 0 ? null : index;
        }

        public IEnumerable<InvocationExpressionSyntax> CallersOf(SyntaxNode node)
        {
            var method = MethodOf(node)!;
            return _calls[method.Identifier.Text].Where(c => ClassOf(c) == ClassOf(method) && MethodOf(c) != method);
        }

        private sealed record Walk(bool FollowCallers)
        {
            public HashSet<string> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<(SyntaxNode, string)> Visited { get; } = [];
        }

        private void AddExpression(ExpressionSyntax expression, Walk walk)
        {
            switch (expression)
            {
                case IdentifierNameSyntax id when MethodOf(id) is { } method:
                    AddHeld(method, id.Identifier.Text, id.SpanStart, walk);
                    if (walk.FollowCallers && ParameterIndex(id) is { } index)
                    {
                        foreach (var call in CallersOf(id).Where(c => index < c.ArgumentList.Arguments.Count))
                            AddExpression(call.ArgumentList.Arguments[index].Expression, walk);
                    }
                    break;
                case BaseObjectCreationExpressionSyntax creation:
                    foreach (var argument in creation.ArgumentList?.Arguments ?? [])
                        AddExpression(argument.Expression, walk);
                    foreach (var item in creation.Initializer?.Expressions ?? [])
                    {
                        AddKey(item switch
                        {
                            AssignmentExpressionSyntax { Left: ImplicitElementAccessSyntax access } => access.ArgumentList.Arguments[0].Expression,
                            InitializerExpressionSyntax pair => pair.Expressions.FirstOrDefault(),
                            _ => null
                        }, walk);
                    }
                    break;
                case InvocationExpressionSyntax invocation:
                    foreach (var method in Resolve(invocation))
                    {
                        if (!walk.Visited.Add((method, "return"))) continue;
                        if (method.ExpressionBody != null) AddExpression(method.ExpressionBody.Expression, walk);
                        foreach (var result in method.DescendantNodes().OfType<ReturnStatementSyntax>())
                        {
                            if (result.Expression != null) AddExpression(result.Expression, walk);
                        }
                    }
                    break;
                case ConditionalExpressionSyntax conditional:
                    AddExpression(conditional.WhenTrue, walk);
                    AddExpression(conditional.WhenFalse, walk);
                    break;
                case AwaitExpressionSyntax awaited:
                    AddExpression(awaited.Expression, walk);
                    break;
            }
        }

        private void AddHeld(MethodDeclarationSyntax method, string variable, int before, Walk walk)
        {
            if (!walk.Visited.Add((method, variable))) return;

            foreach (var node in method.DescendantNodes().Where(n => n.SpanStart < before))
            {
                switch (node)
                {
                    case VariableDeclaratorSyntax { Initializer: { } initializer } declarator when declarator.Identifier.Text == variable:
                        AddExpression(initializer.Value, walk);
                        break;
                    case AssignmentExpressionSyntax { Left: IdentifierNameSyntax left } assignment when left.Identifier.Text == variable:
                        AddExpression(assignment.Right, walk);
                        break;
                    case AssignmentExpressionSyntax { Left: ElementAccessExpressionSyntax { Expression: IdentifierNameSyntax target } access } when target.Identifier.Text == variable:
                        var key = access.ArgumentList.Arguments[0].Expression;
                        AddKey(key, walk);
                        if (key is IdentifierNameSyntax or MemberAccessExpressionSyntax &&
                            access.FirstAncestorOrSelf<CommonForEachStatementSyntax>() is { } loop)
                            AddExpression(loop.Expression, walk);
                        break;
                    case InvocationExpressionSyntax call:
                        if (call.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member &&
                            receiver.Identifier.Text == variable && AddMethods.Contains(member.Name.Identifier.Text))
                            AddKey(call.ArgumentList.Arguments[0].Expression, walk);

                        var index = call.ArgumentList.Arguments.IndexOf(a => a.Expression is IdentifierNameSyntax id && id.Identifier.Text == variable);
                        if (index < 0) break;
                        foreach (var callee in Resolve(call).Where(m => index < m.ParameterList.Parameters.Count))
                            AddHeld(callee, callee.ParameterList.Parameters[index].Identifier.Text, int.MaxValue, walk);
                        break;
                }
            }
        }

        private void AddKey(ExpressionSyntax? expression, Walk walk)
        {
            if (Text(expression) is { } key) walk.Keys.Add(key);
        }

        private List<MethodDeclarationSyntax> Resolve(InvocationExpressionSyntax call)
        {
            var count = call.ArgumentList.Arguments.Count;
            var candidates = _methods[CalledName(call)].Where(m => m.ParameterList.Parameters.Count >= count).ToList();
            var owner = call.Expression is MemberAccessExpressionSyntax member ? TypeName(member.Expression) : ClassOf(call);
            var owned = candidates.Where(m => ClassOf(m) == owner).ToList();
            return owned.Count > 0 ? owned : candidates;
        }

        private static string CalledName(InvocationExpressionSyntax call) => call.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
            SimpleNameSyntax name => name.Identifier.Text,
            _ => string.Empty
        };

        private static string TypeName(ExpressionSyntax expression) => expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            SimpleNameSyntax name => name.Identifier.Text,
            _ => string.Empty
        };

        private static string? ClassOf(SyntaxNode node) => node.FirstAncestorOrSelf<TypeDeclarationSyntax>()?.Identifier.Text;
    }
}
