using System.Text.RegularExpressions;

namespace CrawlForge.Tools.Governance;

/// <summary>
/// Opt-in WIRE-xx rule family. Kept out of RuleCatalog.All so the original
/// negative-requirement report (and its JSON shape) is byte-identical when the
/// new flags are not passed.
/// </summary>
public static class WiringRuleCatalog
{
    public const string Wire01 = "WIRE-01";
    public const string Wire02 = "WIRE-02";
    public const string Wire03 = "WIRE-03";
    public const string Wire04 = "WIRE-04";
    public const string Wire05 = "WIRE-05";
    public const string Wire06 = "WIRE-06";

    public static IReadOnlyList<GovernanceRule> All { get; } =
    [
        new(Wire01,
            "Registered but never consumed DI service",
            "CODEMAP.md §3 / §13 (registration without consumption)",
            GovernanceSeverity.Error,
            "Syntax-only: service types of AddSingleton/AddScoped/AddTransient/AddRepository registrations in "
            + "concrete IHostModule files (including private helper methods) are matched against parameter/variable "
            + "type references and GetRequiredService/GetService<T> type arguments in production C# outside the "
            + "registration file. LIMITS: factory-only registrations without an explicit generic service type are "
            + "inventoried but not treated as DI service identities; no semantic model, so factory returns are inferred "
            + "only from registration syntax; type names are normalized to their last namespace segment plus normalized "
            + "generic arguments; "
            + "registration-only uses inside the declaring module are deliberately ignored."),
        new(Wire02,
            "Dead production class (referenced nowhere outside its own file)",
            "CODEMAP.md §13 (code that exists but is never registered/invoked)",
            GovernanceSeverity.Error,
            "Syntax-only: concrete classes under src/backend are flagged when their identifier token appears in no "
            + "other production C# file. Records, DTO/options/wire-shaped names, entities, framework-discovered "
            + "controllers/converters/exceptions, DI implementation types and classes implementing a registered "
            + "service interface are excluded; tests are never scanned. LIMITS: references through strings, "
            + "reflection, base-class inheritance chains and identifiers with the same name in unrelated namespaces "
            + "can produce false negatives/positives."),
        new(Wire03,
            "REST / frontend API route drift",
            "CODEMAP.md §5 / §12(c) (route catalogue parity)",
            GovernanceSeverity.Error,
            "Syntax-only C# class [Route] + action [Http*] templates (absolute action routes override the prefix) "
            + "versus comment-aware lexical API_ROUTES rows. Templates are lowercased, route constraints {id:long} "
            + "are reduced to {id}, and leading/trailing slashes are ignored. LIMITS: minimal APIs, convention-based "
            + "routing and client-only routes are outside the comparison; intentionally non-UI backend routes need an "
            + "explicit allowlist entry in wiring-baseline.json."),
        new(Wire04,
            "Hub event drift (producer / frontend contract / demux)",
            "CODEMAP.md §6 / §12(d)",
            GovernanceSeverity.Error,
            "Syntax-only: backend names are string constants of HubEventCatalog (subscribe/unsubscribe excluded); a "
            + "producer is a new HubEvent(...) creation inside a PublishAsync call, or a direct hub-channel "
            + "Send*/PublishAsync call, whose first argument resolves to a known string constant (any catalog) or "
            + "literal. Frontend names and demux handlers are "
            + "comment-aware lexical lists in HUB_SERVER_EVENT_NAMES and the handlers object of createHubDemux. "
            + "LIMITS: indirect publisher wrappers, dynamic event names and dynamically generated handlers are not "
            + "resolved."),
        new(Wire05,
            "Unmounted frontend surface",
            "CODEMAP.md §9 / §12(f) / §13 (reachable UI path)",
            GovernanceSeverity.Error,
            "Comment-aware lexical static import graph starting at frontend main.tsx, following relative imports, "
            + "dynamic imports and re-exports with extension/index resolution. PascalCase component exports under "
            + "surfaces/, graphs/, grid/ and plugins/ in a file outside the reachable set are flagged. LIMITS: "
            + "file-level reachability (a reachable barrel makes its re-exported symbols reachable); alias/package "
            + "imports, runtime-generated mounts, type-only import() lookalikes and tests are outside the graph."),
        new(Wire06,
            "MCP definition without a dispatcher handler",
            "CODEMAP.md §7 / §12(e)",
            GovernanceSeverity.Error,
            "Syntax-only: tool/prompt names come from Definitions collection expressions; handlers are string cases "
            + "in McpToolSurface.InvokeToolAsync and McpPromptSurface.GetPromptAsync. Resource URIs are reduced to "
            + "their literal crawlforge:// path segments and matched against string cases in "
            + "McpResourceSurface.ReadResourceAsync. LIMITS: method-group and helper-indirected handlers are not "
            + "followed; URI definitions whose literal segments all appear in a switch arm are treated as handled."),
    ];

    public static bool IsWire(string id) => id is Wire01 or Wire02 or Wire03 or Wire04 or Wire05 or Wire06;
}

/// <summary>Evaluates the opt-in wiring rules against one source-derived snapshot.</summary>
internal static class WiringRules
{
    private static readonly string[] ServiceLookups =
        ["GetRequiredService", "GetService", "GetRequiredKeyedService", "GetKeyedService"];

    private static readonly string[] DtoSuffixes =
        ["Dto", "Wire", "Contract", "Options", "Settings", "Config", "Configuration", "Request", "Response", "Constants", "Extensions"];

    public static List<GovernanceViolation> Evaluate(WiringSnapshot snapshot)
    {
        var violations = new List<GovernanceViolation>();
        EvaluateRegistrations(snapshot, violations);
        EvaluateDeadClasses(snapshot, violations);
        EvaluateRoutes(snapshot, violations);
        EvaluateHubEvents(snapshot, violations);
        EvaluateSurfaces(snapshot, violations);
        EvaluateMcp(snapshot, violations);
        return violations
            .OrderBy(v => v, Comparer<GovernanceViolation>.Create(GovernanceViolation.Compare))
            .GroupBy(Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(v => v, Comparer<GovernanceViolation>.Create(GovernanceViolation.Compare))
            .ToList();
    }

    /// <summary>Stable finding identity: rule id plus a line-independent evidence token.</summary>
    public static string Key(GovernanceViolation violation) => violation.RuleId + "|" + violation.Evidence;

    public static bool IsBackendOnlyRoute(string normalized) =>
        normalized.StartsWith("backend-without-frontend:", StringComparison.Ordinal);

    private static void EvaluateRegistrations(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var consumed = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Add(string? typeName, string file)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                return;
            }

            var normalized = NormalizeType(typeName);
            if (!consumed.TryGetValue(normalized, out var files))
            {
                files = new HashSet<string>(StringComparer.Ordinal);
                consumed[normalized] = files;
            }

            files.Add(file);
        }

        foreach (var invocation in snapshot.Invocations)
        {
            if (!ServiceLookups.Contains(invocation.Method, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var typeArgument in invocation.TypeArguments)
            {
                Add(typeArgument, invocation.File);
            }
        }

        foreach (var parameter in snapshot.Parameters)
        {
            Add(parameter.TypeName, parameter.File);
        }

        foreach (var variable in snapshot.Variables)
        {
            Add(variable.TypeName, variable.File);
        }

        foreach (var registration in snapshot.Registrations)
        {
            if (string.IsNullOrWhiteSpace(registration.ServiceType) || registration.ServiceType == "?"
                || registration.ServiceType.Contains("(inferred from factory)", StringComparison.Ordinal)
                || registration.ContainingMethod == "AddRepository")
            {
                // The generic AddRepository<TDto> helper registers open type parameters;
                // the concrete registrations are its call sites.
                continue;
            }

            var service = NormalizeType(registration.ServiceType);
            if (consumed.TryGetValue(service, out var files) && files.Any(f => f != registration.File))
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire01, registration.File, registration.Line,
                "service:" + service,
                $"DI service '{service}' is registered at {registration.File}:{registration.Line} but is never "
                + "requested outside its registration file (constructor parameter, GetService<T> or factory argument).");
        }
    }

    private static void EvaluateDeadClasses(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var registeredImplementations = snapshot.Registrations
            .Where(r => !string.IsNullOrWhiteSpace(r.ImplementationType))
            .Select(r => NormalizeType(r.ImplementationType!))
            .ToHashSet(StringComparer.Ordinal);
        var registeredServices = snapshot.Registrations
            .Where(r => !string.IsNullOrWhiteSpace(r.ServiceType))
            .Select(r => NormalizeType(r.ServiceType!))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var type in snapshot.Types.Where(t => t.Kind == "class" && !t.IsAbstract)
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            if (IsDtoLike(type) || IsFrameworkDiscovered(type)
                || registeredImplementations.Contains(NormalizeType(type.Name))
                || type.BaseTypes.Any(b => registeredServices.Contains(NormalizeType(b))))
            {
                continue;
            }

            if (snapshot.Identifiers.Any(i => i.Name == type.Name && i.File != type.File))
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire02, type.File, type.Line,
                "class:" + type.FullName,
                $"Concrete class '{type.FullName}' is defined but its name appears in no other production C# file "
                + "(test references do not count).");
        }
    }

    private static void EvaluateRoutes(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var backend = snapshot.Routes.Select(r => RouteKey(r.Method, r.Template))
            .Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var frontend = snapshot.ApiRoutes.Select(r => RouteKey(r.Method, r.Path))
            .Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

        foreach (var row in snapshot.ApiRoutes.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var key = RouteKey(row.Method, row.Path);
            if (backend.Contains(key))
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire03, row.File, row.Line,
                "frontend-without-backend:" + key,
                $"API_ROUTES row '{row.Key}' ({key}) has no matching backend controller action.");
        }

        foreach (var route in snapshot.Routes.OrderBy(r => r.Template, StringComparer.Ordinal))
        {
            var key = RouteKey(route.Method, route.Template);
            if (frontend.Contains(key))
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire03, route.File, route.Line,
                "backend-without-frontend:" + key,
                $"Backend action {route.Controller}.{route.Method} {key} has no API_ROUTES row "
                + "(allowlist intentional non-UI routes in wiring-baseline.json).");
        }
    }

    public static IReadOnlyList<WiringHubEventCreationFact> ProducerSites(WiringSnapshot snapshot, string name) =>
        snapshot.HubEventCreations
            .Where(h => string.Equals(ResolveEventName(snapshot, h.NameExpression), name, StringComparison.Ordinal))
            .GroupBy(h => (h.File, h.Line, h.NameExpression))
            .Select(g => g.First())
            .OrderBy(h => h.File, StringComparer.Ordinal).ThenBy(h => h.Line).ToList();

    private static void EvaluateHubEvents(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var backend = snapshot.BackendEvents;
        var frontend = snapshot.FrontendEvents;
        var handlers = snapshot.DemuxHandlers.Select(h => h.Name).ToHashSet(StringComparer.Ordinal);
        var backendNames = backend.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var frontendNames = frontend.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var declaration in backend)
        {
            if (ProducerSites(snapshot, declaration.Name).Count == 0)
            {
                AddViolation(violations, WiringRuleCatalog.Wire04, declaration.File, declaration.Line,
                    "event:" + declaration.Name + ":backend-no-producer",
                    $"Backend hub event '{declaration.Name}' is catalogued but no detected PublishAsync/Send* "
                    + "producer references it.");
            }

            if (!frontendNames.Contains(declaration.Name))
            {
                AddViolation(violations, WiringRuleCatalog.Wire04, declaration.File, declaration.Line,
                    "event:" + declaration.Name + ":missing-frontend",
                    $"Backend hub event '{declaration.Name}' is absent from HUB_SERVER_EVENT_NAMES.");
            }
        }

        foreach (var declaration in frontend)
        {
            if (!backendNames.Contains(declaration.Name))
            {
                AddViolation(violations, WiringRuleCatalog.Wire04, declaration.File, declaration.Line,
                    "event:" + declaration.Name + ":missing-backend",
                    $"Frontend hub event '{declaration.Name}' has no backend HubEventCatalog entry.");
            }

            if (!handlers.Contains(declaration.Name))
            {
                AddViolation(violations, WiringRuleCatalog.Wire04, declaration.File, declaration.Line,
                    "event:" + declaration.Name + ":no-demux-handler",
                    $"Frontend hub event '{declaration.Name}' has no handler in the hub demux.");
            }
        }
    }

    private static void EvaluateSurfaces(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var reachable = snapshot.ReachableFrontendFiles.ToHashSet(StringComparer.Ordinal);
        foreach (var export in snapshot.ComponentExports.OrderBy(e => e.File, StringComparer.Ordinal).ThenBy(e => e.Symbol))
        {
            if (reachable.Contains(export.File))
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire05, export.File, export.Line,
                "surface:" + export.File + ":" + export.Symbol,
                $"Exported component '{export.Symbol}' in '{export.File}' is not reachable from the frontend "
                + "entry static import graph (test-only imports do not count).");
        }
    }

    private static void EvaluateMcp(WiringSnapshot snapshot, List<GovernanceViolation> violations)
    {
        var toolHandlers = HandlerStrings(snapshot, "McpToolSurface.cs", "InvokeToolAsync");
        var promptHandlers = HandlerStrings(snapshot, "McpPromptSurface.cs", "GetPromptAsync");
        var resourceHandlers = HandlerStrings(snapshot, "McpResourceSurface.cs", "ReadResourceAsync");

        foreach (var definition in snapshot.McpDefinitions.OrderBy(d => d.Kind).ThenBy(d => d.Line))
        {
            var handled = definition.Kind switch
            {
                "tool" => toolHandlers.Contains(definition.Name),
                "prompt" => promptHandlers.Contains(definition.Name),
                "resource" => ResourceHandled(resourceHandlers, definition.Uri),
                _ => true,
            };
            if (handled)
            {
                continue;
            }

            AddViolation(violations, WiringRuleCatalog.Wire06, definition.File, definition.Line,
                "mcp:" + definition.Kind + ":" + definition.Name,
                $"MCP {definition.Kind} '{definition.Name}' is defined but no dispatcher handler references it.");
        }
    }

    private static HashSet<string> HandlerStrings(WiringSnapshot snapshot, string fileName, string method) =>
        snapshot.Strings
            .Where(s => s.File.Replace('\\', '/').EndsWith("/" + fileName, StringComparison.Ordinal)
                && s.ContainingMethod == method)
            .Select(s => s.Value)
            .ToHashSet(StringComparer.Ordinal);

    private static bool ResourceHandled(HashSet<string> handlerStrings, string uri)
    {
        var withoutScheme = uri.StartsWith("crawlforge://", StringComparison.Ordinal)
            ? uri["crawlforge://".Length..]
            : uri;
        var segments = withoutScheme.Split('?')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        var host = segments.FirstOrDefault() ?? string.Empty;
        var tails = segments.Skip(1).Where(s => !s.StartsWith('{')).ToList();
        if (tails.Count == 0)
        {
            return handlerStrings.Contains(host);
        }

        return tails.All(handlerStrings.Contains);
    }

    private static string? ResolveEventName(WiringSnapshot snapshot, string expression)
    {
        var text = expression.Trim();
        if (text.Length >= 2 && text[0] is '"' or '\'')
        {
            return text[1..^1];
        }

        if (snapshot.ConstValues.TryGetValue(text, out var value))
        {
            return value;
        }

        var last = text.Split('.').Last();
        return snapshot.ConstValues.FirstOrDefault(c => c.Key.EndsWith("." + last, StringComparison.Ordinal)).Value;
    }

    private static bool IsFrameworkDiscovered(WiringTypeFact type)
    {
        if (type.BaseTypes.Any(b => b.EndsWith("ControllerBase", StringComparison.Ordinal)))
        {
            return true;
        }

        return new[] { "Exception", "Converter", "ConverterFactory", "Filter", "Module", "LifecycleParticipant" }
            .Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal));
    }

    private static bool IsDtoLike(WiringTypeFact type)
    {
        var path = type.File.Replace('\\', '/');
        if (path.Contains("/Contracts/Entities/", StringComparison.Ordinal)
            || path.Contains("/WireContracts", StringComparison.Ordinal)
            || path.EndsWith("Dto.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return DtoSuffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal));
    }

    private static string NormalizeType(string text)
    {
        var value = text.Trim().Replace(" ", string.Empty).Replace("global::", string.Empty);
        var open = value.IndexOf('<');
        if (open < 0)
        {
            return value.Split('.').Last();
        }

        var head = value[..open].Split('.').Last();
        var inner = value[(open + 1)..^1];
        return head + "<" + string.Join(",", inner.Split(',').Select(NormalizeType)) + ">";
    }

    private static string RouteKey(string method, string path)
    {
        var normalized = path.Split('?')[0].ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"\{([^}]+)\}",
            match => "{" + match.Groups[1].Value.Split(':')[0] + "}");
        normalized = "/" + normalized.Trim('/');
        return method.ToUpperInvariant() + " " + normalized;
    }

    private static void AddViolation(
        List<GovernanceViolation> violations, string ruleId, string file, int line, string evidence, string message)
    {
        var stable = evidence.Length <= 240 ? evidence : evidence[..240];
        violations.Add(new GovernanceViolation(
            ruleId, GovernanceSeverity.Error, file.Replace('\\', '/'), line, 1,
            stable.ReplaceLineEndings(" "), message));
    }
}
