using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CrawlForge.Tools.Governance;

// ---------------------------------------------------------------------------
// Facts used by the generated wiring inventory and the opt-in WIRE-xx rules.
// C# facts are Roslyn SYNTAX-only (no compilation, no semantic model). TS facts
// come from the existing comment-aware lexical scanner plus narrowly scoped
// regexes applied to its comment-blanked text. Nothing here evaluates values.
// ---------------------------------------------------------------------------

internal sealed record WiringTypeFact(
    string Name, string FullName, string Kind, bool IsAbstract, bool IsStatic,
    IReadOnlyList<string> BaseTypes, string? Order, string File, int Line);

internal sealed record WiringRegistrationFact(
    string Method, string? ServiceType, string? ImplementationType, string Lifetime,
    string ContainingType, string ContainingMethod, string File, int Line);

internal sealed record WiringInvocationFact(
    string Method, IReadOnlyList<string> TypeArguments, IReadOnlyList<string> Arguments,
    string ContainingType, string ContainingMethod, string File, int Line);

internal sealed record WiringTypedFact(
    string TypeName, string ContainingType, string ContainingMethod, string File, int Line);

internal sealed record WiringIdentifierFact(string Name, string File, int Line);

internal sealed record WiringConstFact(
    string QualifiedName, string Value, string File, int Line);

internal sealed record WiringRouteFact(
    string Controller, string Method, string Template, string File, int Line);

internal sealed record WiringHubEventCreationFact(
    string NameExpression, string ContainingMethod, string File, int Line);

internal sealed record WiringMcpDefinitionFact(
    string Kind, string Name, string Uri, string File, int Line);

internal sealed record WiringStringFact(
    string Value, string ContainingMethod, string File, int Line);

internal sealed record ApiRouteRowFact(string Key, string Method, string Path, string File, int Line);

internal sealed record NamedLineFact(string Name, string File, int Line);

internal sealed record ViewTargetFact(string View, string Component, string File, int Line);

internal sealed record ReportPaneFact(string Pane, string? Component, string File, int Line);

internal sealed record FrontendImportFact(string Module, bool IsDynamic, string File, int Line);

internal sealed record FrontendExportFact(string Symbol, string File, int Line);

/// <summary>
/// Roslyn syntax-only collector for wiring facts. Trivia (comments) is never read;
/// a type is "referenced" only when its identifier token appears in code.
/// </summary>
internal sealed class WiringCSharpCollector : CSharpSyntaxWalker
{
    private static readonly HashSet<string> HubPublishMethods = new(StringComparer.Ordinal)
    {
        "PublishAsync", "PublishHubEventAsync", "SendAllAsync", "SendToGroupAsync", "SendAsync",
    };

    private readonly SourceFile _file;
    private readonly SyntaxTree _tree;
    private readonly List<WiringTypeFact> _types = [];
    private readonly List<WiringRegistrationFact> _registrations = [];
    private readonly List<WiringInvocationFact> _invocations = [];
    private readonly List<WiringTypedFact> _parameters = [];
    private readonly List<WiringTypedFact> _variables = [];
    private readonly List<WiringIdentifierFact> _identifiers = [];
    private readonly List<WiringConstFact> _constants = [];
    private readonly List<WiringRouteFact> _routes = [];
    private readonly List<WiringHubEventCreationFact> _hubEvents = [];
    private readonly List<WiringMcpDefinitionFact> _mcpDefinitions = [];
    private readonly List<WiringStringFact> _strings = [];
    private readonly Stack<string> _namespaces = new();
    private readonly Stack<string> _typesStack = new();
    private readonly Stack<string> _methods = new();

    private WiringCSharpCollector(SourceFile file, SyntaxTree tree)
        : base(SyntaxWalkerDepth.Token)
    {
        _file = file;
        _tree = tree;
    }

    public IReadOnlyList<WiringTypeFact> Types => _types;
    public IReadOnlyList<WiringRegistrationFact> Registrations => _registrations;
    public IReadOnlyList<WiringInvocationFact> Invocations => _invocations;
    public IReadOnlyList<WiringTypedFact> Parameters => _parameters;
    public IReadOnlyList<WiringTypedFact> Variables => _variables;
    public IReadOnlyList<WiringIdentifierFact> Identifiers => _identifiers;
    public IReadOnlyList<WiringConstFact> Constants => _constants;
    public IReadOnlyList<WiringRouteFact> Routes => _routes;
    public IReadOnlyList<WiringHubEventCreationFact> HubEventCreations => _hubEvents;
    public IReadOnlyList<WiringMcpDefinitionFact> McpDefinitions => _mcpDefinitions;
    public IReadOnlyList<WiringStringFact> Strings => _strings;

    public static WiringCSharpCollector Collect(SourceFile file, string text)
    {
        var tree = CSharpSyntaxTree.ParseText(text);
        var collector = new WiringCSharpCollector(file, tree);
        collector.Visit(tree.GetRoot());
        return collector;
    }

    private string CurrentNamespace => _namespaces.Count > 0 ? string.Join(".", _namespaces.Reverse()) : string.Empty;
    private string CurrentType => _typesStack.Count > 0 ? _typesStack.Peek() : string.Empty;
    private string CurrentMethod => _methods.Count > 0 ? _methods.Peek() : string.Empty;

    private (int Line, int Column) Position(SyntaxNode node)
    {
        var span = node.SyntaxTree.GetLineSpan(node.Span);
        return (span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1);
    }

    public override void VisitToken(SyntaxToken token)
    {
        if (token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText.Length > 0)
        {
            var line = _tree.GetLineSpan(token.Span).StartLinePosition.Line + 1;
            _identifiers.Add(new WiringIdentifierFact(token.ValueText, _file.RelativePath, line));
        }

        base.VisitToken(token);
    }

    public override void VisitNamespaceDeclaration(NamespaceDeclarationSyntax node)
    {
        _namespaces.Push(node.Name.ToString());
        base.VisitNamespaceDeclaration(node);
        _namespaces.Pop();
    }

    public override void VisitFileScopedNamespaceDeclaration(FileScopedNamespaceDeclarationSyntax node)
    {
        _namespaces.Push(node.Name.ToString());
        base.VisitFileScopedNamespaceDeclaration(node);
        _namespaces.Pop();
    }

    public override void VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        AddType(node.Identifier.Text, "class", node.Modifiers, node.BaseList, node);
        VisitInsideType(node.Identifier.Text, () => base.VisitClassDeclaration(node));
    }

    public override void VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        AddType(node.Identifier.Text, "record", node.Modifiers, node.BaseList, node);
        VisitInsideType(node.Identifier.Text, () => base.VisitRecordDeclaration(node));
    }

    public override void VisitStructDeclaration(StructDeclarationSyntax node)
    {
        AddType(node.Identifier.Text, "struct", node.Modifiers, node.BaseList, node);
        VisitInsideType(node.Identifier.Text, () => base.VisitStructDeclaration(node));
    }

    public override void VisitInterfaceDeclaration(InterfaceDeclarationSyntax node)
    {
        AddType(node.Identifier.Text, "interface", node.Modifiers, node.BaseList, node);
        VisitInsideType(node.Identifier.Text, () => base.VisitInterfaceDeclaration(node));
    }

    public override void VisitEnumDeclaration(EnumDeclarationSyntax node)
    {
        AddType(node.Identifier.Text, "enum", node.Modifiers, node.BaseList, node);
        VisitInsideType(node.Identifier.Text, () => base.VisitEnumDeclaration(node));
    }

    private void VisitInsideType(string name, Action visit)
    {
        _typesStack.Push(name);
        visit();
        _typesStack.Pop();
    }

    private void AddType(
        string name, string kind, SyntaxTokenList modifiers, BaseListSyntax? baseList, MemberDeclarationSyntax node)
    {
        var fullName = string.IsNullOrEmpty(CurrentNamespace) ? name : CurrentNamespace + "." + name;
        var orderProperty = node is TypeDeclarationSyntax type
            ? type.Members.OfType<PropertyDeclarationSyntax>()
                .FirstOrDefault(p => p.Identifier.Text == "Order" && p.ExpressionBody is not null)
            : null;
        _types.Add(new WiringTypeFact(
            name,
            fullName,
            kind,
            modifiers.Any(SyntaxKind.AbstractKeyword),
            modifiers.Any(SyntaxKind.StaticKeyword),
            baseList?.Types.Select(t => t.Type.ToString()).ToList() ?? [],
            orderProperty?.ExpressionBody?.Expression.ToString(),
            _file.RelativePath,
            Position(node).Line));

        if (_file.RelativePath.Replace('\\', '/').Contains("/Controllers/", StringComparison.Ordinal)
            && baseList?.Types.Any(t => t.Type.ToString() is "ApiControllerBase" or "ControllerBase") == true)
        {
            AddControllerRoutes(node, baseList);
        }
    }

    private void AddControllerRoutes(MemberDeclarationSyntax node, BaseListSyntax baseList)
    {
        var controller = (node as ClassDeclarationSyntax)?.Identifier.Text ?? "?";
        var classRoute = node.AttributeLists.SelectMany(a => a.Attributes)
            .FirstOrDefault(a => a.Name.ToString().EndsWith("Route", StringComparison.Ordinal))
            ?.ArgumentList?.Arguments.FirstOrDefault()?.ToString();
        classRoute = Unquote(classRoute) ?? string.Empty;

        foreach (var method in node.ChildNodes().OfType<MethodDeclarationSyntax>())
        {
            foreach (var attribute in method.AttributeLists.SelectMany(a => a.Attributes))
            {
                var name = attribute.Name.ToString().Split('.').Last();
                var verb = name.StartsWith("Http", StringComparison.Ordinal)
                    && name is "HttpGet" or "HttpPost" or "HttpPut" or "HttpDelete" or "HttpPatch"
                        ? name[4..].ToUpperInvariant()
                        : null;
                if (verb is null)
                {
                    continue;
                }

                var template = Unquote(attribute.ArgumentList?.Arguments.FirstOrDefault()?.ToString()) ?? string.Empty;
                var effective = template.StartsWith('/') ? template : JoinRoute(classRoute, template);
                _routes.Add(new WiringRouteFact(controller, verb, effective, _file.RelativePath, Position(attribute).Line));
            }
        }
    }

    private static string JoinRoute(string prefix, string suffix)
    {
        var combined = prefix.TrimEnd('/') + "/" + suffix.TrimStart('/');
        return combined.StartsWith('/') ? combined : "/" + combined;
    }

    private static string? Unquote(string? text)
    {
        if (text is null || text.Length < 2)
        {
            return text;
        }

        return text[0] switch
        {
            '"' => text[1..^1].Replace("\\\"", "\""),
            '@' when text[1] == '"' => text[2..^1].Replace("\"\"", "\""),
            _ => text,
        };
    }

    public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        _methods.Push(node.Identifier.Text);
        base.VisitMethodDeclaration(node);
        _methods.Pop();
    }

    public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        _methods.Push(".ctor");
        base.VisitConstructorDeclaration(node);
        _methods.Pop();
    }

    public override void VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        _methods.Push(node.Identifier.Text);
        base.VisitLocalFunctionStatement(node);
        _methods.Pop();
    }

    public override void VisitParameter(ParameterSyntax node)
    {
        if (node.Type is not null)
        {
            _parameters.Add(new WiringTypedFact(
                node.Type.ToString(), CurrentType, CurrentMethod, _file.RelativePath, Position(node).Line));
        }

        base.VisitParameter(node);
    }

    public override void VisitVariableDeclarator(VariableDeclaratorSyntax node)
    {
        if (node.Parent is VariableDeclarationSyntax declaration)
        {
            _variables.Add(new WiringTypedFact(
                declaration.Type.ToString(), CurrentType, CurrentMethod, _file.RelativePath, Position(node).Line));
        }

        base.VisitVariableDeclarator(node);
    }

    public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        _variables.Add(new WiringTypedFact(
            node.Type.ToString(), CurrentType, CurrentMethod, _file.RelativePath, Position(node).Line));
        base.VisitPropertyDeclaration(node);
    }

    public override void VisitFieldDeclaration(FieldDeclarationSyntax node)
    {
        if (node.Modifiers.Any(SyntaxKind.ConstKeyword))
        {
            foreach (var variable in node.Declaration.Variables)
            {
                if (variable.Initializer?.Value is LiteralExpressionSyntax literal
                    && literal.Token.ValueText is { } value)
                {
                    var qualified = string.IsNullOrEmpty(CurrentType)
                        ? variable.Identifier.Text
                        : CurrentType + "." + variable.Identifier.Text;
                    _constants.Add(new WiringConstFact(qualified, value, _file.RelativePath, Position(variable).Line));
                }
            }
        }

        var declaredType = node.Declaration.Type.ToString();
        if (declaredType.Contains("McpToolDefinition", StringComparison.Ordinal)
            || declaredType.Contains("McpResourceDefinition", StringComparison.Ordinal)
            || declaredType.Contains("McpPromptDefinition", StringComparison.Ordinal))
        {
            foreach (var variable in node.Declaration.Variables)
            {
                if (variable.Initializer?.Value is CollectionExpressionSyntax collection)
                {
                    AddMcpDefinitions(collection, declaredType);
                }
            }
        }

        base.VisitFieldDeclaration(node);
    }

    public override void VisitLiteralExpression(LiteralExpressionSyntax node)
    {
        if (node.IsKind(SyntaxKind.StringLiteralExpression) && node.Token.ValueText is { } value)
        {
            _strings.Add(new WiringStringFact(value, CurrentMethod, _file.RelativePath, Position(node).Line));
        }

        base.VisitLiteralExpression(node);
    }

    public override void VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
    {
        var creationName = node.Type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
            GenericNameSyntax generic => generic.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            _ => node.Type.ToString(),
        };

        if (creationName == "HubEvent" && node.Ancestors().OfType<InvocationExpressionSyntax>()
                .Any(i => HubPublishMethods.Contains(InvocationName(i))))
        {
            var first = node.ArgumentList?.Arguments.FirstOrDefault()?.Expression.ToString() ?? "?";
            _hubEvents.Add(new WiringHubEventCreationFact(first, CurrentMethod, _file.RelativePath, Position(node).Line));
        }

        base.VisitObjectCreationExpression(node);
    }

    private void AddMcpDefinitions(CollectionExpressionSyntax collection, string declaredType)
    {
        var kind = declaredType switch
        {
            var t when t.Contains("McpToolDefinition", StringComparison.Ordinal) => "tool",
            var t when t.Contains("McpResourceDefinition", StringComparison.Ordinal) => "resource",
            var t when t.Contains("McpPromptDefinition", StringComparison.Ordinal) => "prompt",
            _ => null,
        };
        if (kind is null)
        {
            return;
        }

        var creations = collection.Elements
            .Select(element => element is ExpressionElementSyntax expression ? expression.Expression : null)
            .OfType<ImplicitObjectCreationExpressionSyntax>();
        foreach (var element in creations)
        {
            var arguments = element.ArgumentList?.Arguments.Select(a => a.Expression.ToString()).ToList() ?? [];
            var first = Unquote(arguments.Count > 0 ? arguments[0] : null) ?? string.Empty;
            var name = kind == "resource" && arguments.Count > 1
                ? Unquote(arguments[1]) ?? first
                : first;
            _mcpDefinitions.Add(new WiringMcpDefinitionFact(kind, name, first, _file.RelativePath, Position(element).Line));
        }
    }

    public override void VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        var method = InvocationName(node);
        var typeArgs = node.Expression switch
        {
            GenericNameSyntax generic => generic.TypeArgumentList.Arguments.Select(a => a.ToString()).ToList(),
            MemberAccessExpressionSyntax { Name: GenericNameSyntax genericMember }
                => genericMember.TypeArgumentList.Arguments.Select(a => a.ToString()).ToList(),
            _ => [],
        };
        var args = node.ArgumentList.Arguments.Select(a => a.Expression.ToString()).ToList();
        _invocations.Add(new WiringInvocationFact(
            method, typeArgs, args, CurrentType, CurrentMethod, _file.RelativePath, Position(node).Line));

        if (HubPublishMethods.Contains(method) && args.Count > 0
            && !args[0].StartsWith("new HubEvent", StringComparison.Ordinal))
        {
            // Direct hub-channel emissions (e.g. the system-health heartbeat) name the
            // event as the first argument instead of constructing a HubEvent record.
            _hubEvents.Add(new WiringHubEventCreationFact(
                args[0], CurrentMethod, _file.RelativePath, Position(node).Line));
        }

        if (method is "AddSingleton" or "AddScoped" or "AddTransient")
        {
            var lifetime = method switch
            {
                "AddSingleton" => "singleton",
                "AddScoped" => "scoped",
                _ => "transient",
            };
            var service = typeArgs.Count > 0 ? typeArgs[0] : null;
            var implementation = typeArgs.Count > 1
                ? typeArgs[1]
                : args.Count > 0 && IsFactory(args[0]) ? "factory" : service;
            if (service is null && args.Count > 0 && IsFactory(args[0]))
            {
                var match = System.Text.RegularExpressions.Regex.Match(args[0], @"\bnew\s+([A-Z][A-Za-z0-9_]*)\s*\(");
                if (match.Success)
                {
                    service = match.Groups[1].Value + " (inferred from factory)";
                }
            }

            _registrations.Add(new WiringRegistrationFact(
                method, service, implementation, lifetime, CurrentType, CurrentMethod,
                _file.RelativePath, Position(node).Line));
        }
        else if (method == "AddRepository" && typeArgs.Count == 1)
        {
            _registrations.Add(new WiringRegistrationFact(
                method,
                "IReadRepository<" + typeArgs[0] + ">",
                "SqlRepository<" + typeArgs[0] + "> (+ IWriteRepository)",
                "singleton",
                CurrentType,
                CurrentMethod,
                _file.RelativePath,
                Position(node).Line));
        }

        base.VisitInvocationExpression(node);
    }

    private static bool IsFactory(string text) =>
        text.StartsWith("(", StringComparison.Ordinal)
        || text.Contains("=>", StringComparison.Ordinal)
        || text.StartsWith("delegate", StringComparison.Ordinal);

    private static string InvocationName(InvocationExpressionSyntax node) => node.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        GenericNameSyntax generic => generic.Identifier.Text,
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        _ => node.Expression.ToString(),
    };
}

/// <summary>
/// Narrow, comment-aware TS/TSX lexical extraction. All regexes run on
/// TextScanner.StripComments output so declarations in comments never count.
/// </summary>
internal static class WiringTextFacts
{
    private static readonly Regex ApiRouteRegex = new(
        @"^\s*['""]([^'""]+)['""]\s*:\s*\{\s*method:\s*['""]([A-Z]+)['""],\s*path:\s*['""]([^'""]+)['""]",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex QuotedItemRegex = new(@"^\s*['""]([^'""]+)['""]\s*,?\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex ViewEntryRegex = new(@"\bview:\s*['""]([^'""]+)['""]", RegexOptions.Compiled);

    private static readonly Regex ShellViewRegex = new(
        @"\btype\s+ShellView\s*=\s*([^;]+);", RegexOptions.Compiled);

    private static readonly Regex ViewCaseRegex = new(
        @"\bcase\s*['""]([^'""]+)['""]\s*:\s*return\s*<([A-Za-z_$][A-Za-z0-9_$]*)", RegexOptions.Compiled);

    private static readonly Regex ReportPaneRegex = new(
        @"\btype\s+ReportPane\s*=\s*([^;]+);", RegexOptions.Compiled);

    private static readonly Regex PaneMountRegex = new(
        @"\{\s*pane\s*===\s*['""]([^'""]+)['""]\s*\?\s*\(\s*<([A-Za-z_$][A-Za-z0-9_$]*)", RegexOptions.Compiled);

    private static readonly Regex PaneSetRegex = new(@"setPane\(\s*['""]([^'""]+)['""]", RegexOptions.Compiled);

    private static readonly Regex ReExportRegex = new(
        @"\bexport\s+(?:\*\s+)?(?:\{[^}]*\}\s+)?from\s*['""]([^'""]+)['""]", RegexOptions.Compiled);

    private static readonly Regex ComponentExportRegex = new(
        @"\bexport\s+(?:default\s+)?(?:function|class|const)\s+([A-Z][A-Za-z0-9_]*)", RegexOptions.Compiled);

    public static List<ApiRouteRowFact> ApiRoutes(string code, string file)
    {
        var (start, end) = Block(code, "API_ROUTES", "{", "}");
        return Matches(ApiRouteRegex, code, start, end)
            .Select(m => new ApiRouteRowFact(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value,
                file, LineOf(code, start + m.Index)))
            .ToList();
    }

    public static List<NamedLineFact> QuotedList(string code, string declaration, string file)
    {
        var (start, end) = Block(code, declaration, "[", "]");
        return Matches(QuotedItemRegex, code, start, end)
            .Select(m => new NamedLineFact(m.Groups[1].Value, file, LineOf(code, start + m.Index)))
            .ToList();
    }

    public static List<NamedLineFact> HandlerKeys(string code, string declaration, string file)
    {
        var (start, end) = Block(code, declaration, "{", "}");
        var regex = new Regex(@"^\s*['""]([^'""]+)['""]\s*:", RegexOptions.Compiled | RegexOptions.Multiline);
        return Matches(regex, code, start, end)
            .Select(m => new NamedLineFact(m.Groups[1].Value, file, LineOf(code, start + m.Index)))
            .ToList();
    }

    public static List<NamedLineFact> RailEntries(string code, string file)
    {
        var (start, end) = Block(code, "const ENTRIES", "[", "]");
        return Matches(ViewEntryRegex, code, start, end)
            .Select(m => new NamedLineFact(m.Groups[1].Value, file, LineOf(code, start + m.Index)))
            .ToList();
    }

    public static List<NamedLineFact> UnionMembers(string code, string typeName, string file)
    {
        var match = ShellViewRegex.IsMatch(code) && typeName == "ShellView"
            ? ShellViewRegex.Match(code)
            : ReportPaneRegex.Match(code);
        if (!match.Success)
        {
            return [];
        }

        return match.Groups[1].Value.Split('|')
            .Select(part => part.Trim().Trim('\'', '"'))
            .Where(part => part.Length > 0)
            .Select(part => new NamedLineFact(part, file, LineOf(code, match.Index)))
            .ToList();
    }

    public static List<ViewTargetFact> ViewContentTargets(string code, string file) =>
        ViewCaseRegex.Matches(code)
            .Select(m => new ViewTargetFact(m.Groups[1].Value, m.Groups[2].Value, file, LineOf(code, m.Index)))
            .ToList();

    public static List<ReportPaneFact> ReportPanes(string code, string file)
    {
        var mounts = PaneMountRegex.Matches(code)
            .ToDictionary(m => m.Groups[1].Value, m => (Component: m.Groups[2].Value, Line: LineOf(code, m.Index)));
        var navigated = PaneSetRegex.Matches(code).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var panes = UnionMembers(code, "ReportPane", file).Select(p => p.Name).ToList();
        var result = new List<ReportPaneFact>();
        foreach (var pane in panes)
        {
            if (mounts.TryGetValue(pane, out var mount))
            {
                result.Add(new ReportPaneFact(pane, mount.Component, file, mount.Line));
            }
            else
            {
                result.Add(new ReportPaneFact(pane, null, file, navigated.Contains(pane) ? LineOf(code, code.IndexOf(pane, StringComparison.Ordinal)) : 1));
            }
        }

        return result;
    }

    public static List<FrontendImportFact> Imports(string code, string file)
    {
        var facts = TextScanner.Scan(code).Imports
            .Select(i => new FrontendImportFact(i.Module, i.IsDynamic, file, i.Line))
            .ToList();
        foreach (Match match in ReExportRegex.Matches(code))
        {
            facts.Add(new FrontendImportFact(match.Groups[1].Value, false, file, LineOf(code, match.Index)));
        }

        return facts;
    }

    public static List<FrontendExportFact> ComponentExports(string code, string file) =>
        ComponentExportRegex.Matches(code)
            .Where(m => m.Groups[1].Value.Any(char.IsLower))
            .Select(m => new FrontendExportFact(m.Groups[1].Value, file, LineOf(code, m.Index)))
            .ToList();

    private static (int Start, int End) Block(string code, string declaration, string open, string close)
    {
        var declarationIndex = code.IndexOf(declaration, StringComparison.Ordinal);
        if (declarationIndex < 0)
        {
            return (0, 0);
        }

        var assignment = code.IndexOf('=', declarationIndex);
        var start = code.IndexOf(open, assignment >= 0 ? assignment : declarationIndex, StringComparison.Ordinal);
        if (start < 0)
        {
            return (0, 0);
        }

        var depth = 0;
        for (var i = start; i < code.Length; i++)
        {
            if (code[i] == open[0])
            {
                depth++;
            }
            else if (code[i] == close[0])
            {
                depth--;
                if (depth == 0)
                {
                    return (start + 1, i);
                }
            }
        }

        return (start + 1, code.Length);
    }

    private static MatchCollection Matches(Regex regex, string code, int start, int end) =>
        start >= end ? regex.Matches(string.Empty) : regex.Matches(code[start..end]);

    private static int LineOf(string code, int index)
    {
        var line = 1;
        for (var i = 0; i < index && i < code.Length; i++)
        {
            if (code[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }
}
