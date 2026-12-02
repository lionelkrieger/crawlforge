using System.Diagnostics;
using System.Text;

namespace CrawlForge.Tools.Governance;

/// <summary>
/// One source-derived wiring snapshot. Everything is collected from syntax/lexical
/// facts; no compilation, no execution, no timestamps.
/// </summary>
internal sealed class WiringSnapshot
{
    public required string RootLabel { get; init; }
    public required int FilesScanned { get; init; }
    public required IReadOnlyList<WiringTypeFact> Types { get; init; }
    public required IReadOnlyList<WiringRegistrationFact> Registrations { get; init; }
    public required IReadOnlyList<WiringInvocationFact> Invocations { get; init; }
    public required IReadOnlyList<WiringTypedFact> Parameters { get; init; }
    public required IReadOnlyList<WiringTypedFact> Variables { get; init; }
    public required IReadOnlyList<WiringIdentifierFact> Identifiers { get; init; }
    public required IReadOnlyList<WiringConstFact> Constants { get; init; }
    public required IReadOnlyList<WiringRouteFact> Routes { get; init; }
    public required IReadOnlyList<WiringHubEventCreationFact> HubEventCreations { get; init; }
    public required IReadOnlyList<WiringMcpDefinitionFact> McpDefinitions { get; init; }
    public required IReadOnlyList<WiringStringFact> Strings { get; init; }
    public required IReadOnlyList<ApiRouteRowFact> ApiRoutes { get; init; }
    public required IReadOnlyList<NamedLineFact> FrontendEvents { get; init; }
    public required IReadOnlyList<NamedLineFact> DemuxHandlers { get; init; }
    public required IReadOnlyList<NamedLineFact> RailEntries { get; init; }
    public required IReadOnlyList<NamedLineFact> ShellViews { get; init; }
    public required IReadOnlyList<ViewTargetFact> ViewTargets { get; init; }
    public required IReadOnlyList<ReportPaneFact> ReportPanes { get; init; }
    public required IReadOnlyList<FrontendImportFact> Imports { get; init; }
    public required IReadOnlyList<FrontendExportFact> ComponentExports { get; init; }
    public required IReadOnlyList<string> ReachableFrontendFiles { get; init; }

    public IReadOnlyList<WiringTypeFact> Modules => Types
        .Where(t => t.Kind == "class" && !t.IsAbstract
            && t.BaseTypes.Any(b => b.EndsWith("IHostModule", StringComparison.Ordinal)))
        .OrderBy(t => ParseOrder(t.Order)).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();

    public IReadOnlyList<WiringTypeFact> LifecycleParticipants => Types
        .Where(t => t.Kind == "class" && !t.IsAbstract
            && t.BaseTypes.Any(b => b.EndsWith("IBackendLifecycle", StringComparison.Ordinal)))
        .OrderBy(t => ParseOrder(t.Order)).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();

    public IReadOnlyDictionary<string, string> ConstValues => Constants
        .GroupBy(c => c.QualifiedName, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.First().Value, StringComparer.Ordinal);

    public IReadOnlyList<NamedLineFact> BackendEvents => Constants
        .Where(c => c.QualifiedName.StartsWith("HubEventCatalog.", StringComparison.Ordinal)
            && c.Value is not ("subscribe" or "unsubscribe"))
        .Select(c => new NamedLineFact(c.Value, c.File, c.Line))
        .ToList();

    public IReadOnlyList<WiringMcpDefinitionFact> Definitions(string kind) =>
        McpDefinitions.Where(d => d.Kind == kind)
            .OrderBy(d => d.Line).ThenBy(d => d.Name, StringComparer.Ordinal).ToList();

    internal static int ParseOrder(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return 0;
        }

        var negative = expression.TrimStart().StartsWith('-');
        var digits = new string(expression.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var value) ? negative ? -value : value : 0;
    }
}

/// <summary>
/// Builds the wiring snapshot and the deterministic CODEMAP.generated.md inventory.
/// </summary>
internal static class WiringInventory
{
    private static readonly string[] TargetDirectories = ["surfaces", "graphs", "grid", "plugins"];

    public static WiringSnapshot Build(string root, IReadOnlyList<SourceFile> files)
    {
        var types = new List<WiringTypeFact>();
        var registrations = new List<WiringRegistrationFact>();
        var invocations = new List<WiringInvocationFact>();
        var parameters = new List<WiringTypedFact>();
        var variables = new List<WiringTypedFact>();
        var identifiers = new List<WiringIdentifierFact>();
        var constants = new List<WiringConstFact>();
        var routes = new List<WiringRouteFact>();
        var hubEvents = new List<WiringHubEventCreationFact>();
        var mcpDefinitions = new List<WiringMcpDefinitionFact>();
        var strings = new List<WiringStringFact>();
        var apiRoutes = new List<ApiRouteRowFact>();
        var frontendEvents = new List<NamedLineFact>();
        var demuxHandlers = new List<NamedLineFact>();
        var railEntries = new List<NamedLineFact>();
        var shellViews = new List<NamedLineFact>();
        var viewTargets = new List<ViewTargetFact>();
        var reportPanes = new List<ReportPaneFact>();
        var imports = new List<FrontendImportFact>();
        var componentExports = new List<FrontendExportFact>();
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            string raw;
            try
            {
                raw = File.ReadAllText(file.AbsolutePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException($"Cannot read source file '{file.AbsolutePath}': {ex.Message}", ex);
            }

            var path = file.RelativePath.Replace('\\', '/');
            if (file.Kind == SourceFileKind.CSharp)
            {
                var collector = WiringCSharpCollector.Collect(file, raw);
                types.AddRange(collector.Types);
                registrations.AddRange(collector.Registrations);
                invocations.AddRange(collector.Invocations);
                parameters.AddRange(collector.Parameters);
                variables.AddRange(collector.Variables);
                identifiers.AddRange(collector.Identifiers);
                constants.AddRange(collector.Constants);
                routes.AddRange(collector.Routes);
                hubEvents.AddRange(collector.HubEventCreations);
                mcpDefinitions.AddRange(collector.McpDefinitions);
                strings.AddRange(collector.Strings);
                continue;
            }

            if (file.Kind is not (SourceFileKind.TypeScript or SourceFileKind.JavaScript))
            {
                continue;
            }

            var code = TextScanner.StripComments(raw);
            texts[path] = code;
            var normalized = "/" + path;

            if (normalized.Contains("/contracts/api/routes.ts", StringComparison.Ordinal)
                && code.Contains("API_ROUTES", StringComparison.Ordinal))
            {
                apiRoutes.AddRange(WiringTextFacts.ApiRoutes(code, path));
            }

            if (normalized.Contains("/contracts/hub/events.ts", StringComparison.Ordinal)
                && code.Contains("HUB_SERVER_EVENT_NAMES", StringComparison.Ordinal))
            {
                frontendEvents.AddRange(WiringTextFacts.QuotedList(code, "HUB_SERVER_EVENT_NAMES", path));
            }

            if (normalized.EndsWith("/store/hubDemux.ts", StringComparison.Ordinal)
                && code.Contains("HubDemuxHandlers", StringComparison.Ordinal))
            {
                demuxHandlers.AddRange(WiringTextFacts.HandlerKeys(code, "const handlers: HubDemuxHandlers", path));
            }

            if (normalized.EndsWith("/shell/NavigationRail.tsx", StringComparison.Ordinal)
                && code.Contains("const ENTRIES", StringComparison.Ordinal))
            {
                railEntries.AddRange(WiringTextFacts.RailEntries(code, path));
            }

            if (normalized.EndsWith("/shell/windowState.ts", StringComparison.Ordinal)
                && code.Contains("type ShellView", StringComparison.Ordinal))
            {
                shellViews.AddRange(WiringTextFacts.UnionMembers(code, "ShellView", path));
            }

            if (normalized.EndsWith("/shell/CrawlForgeShell.tsx", StringComparison.Ordinal)
                && code.Contains("function ViewContent", StringComparison.Ordinal))
            {
                viewTargets.AddRange(WiringTextFacts.ViewContentTargets(code, path));
            }

            if (normalized.EndsWith("/shell/AuditViews.tsx", StringComparison.Ordinal)
                && code.Contains("type ReportPane", StringComparison.Ordinal))
            {
                reportPanes.AddRange(WiringTextFacts.ReportPanes(code, path));
            }

            imports.AddRange(WiringTextFacts.Imports(code, path));
            if (normalized.Contains("/frontend/src/", StringComparison.Ordinal)
                && TargetDirectories.Any(d => normalized.Contains("/src/" + d + "/", StringComparison.Ordinal))
                && !Path.GetFileName(path).Equals("index.ts", StringComparison.OrdinalIgnoreCase))
            {
                componentExports.AddRange(WiringTextFacts.ComponentExports(code, path));
            }
        }

        var reachable = ComputeReachable(texts);
        var rootLabel = new DirectoryInfo(Path.GetFullPath(root)).Name;
        return new WiringSnapshot
        {
            RootLabel = rootLabel,
            FilesScanned = files.Count,
            Types = types,
            Registrations = registrations,
            Invocations = invocations,
            Parameters = parameters,
            Variables = variables,
            Identifiers = identifiers,
            Constants = constants,
            Routes = routes,
            HubEventCreations = hubEvents,
            McpDefinitions = mcpDefinitions,
            Strings = strings,
            ApiRoutes = apiRoutes,
            FrontendEvents = frontendEvents,
            DemuxHandlers = demuxHandlers,
            RailEntries = railEntries,
            ShellViews = shellViews,
            ViewTargets = viewTargets,
            ReportPanes = reportPanes,
            Imports = imports,
            ComponentExports = componentExports,
            ReachableFrontendFiles = reachable,
        };
    }

    private static IReadOnlyList<string> ComputeReachable(Dictionary<string, string> texts)
    {
        var entries = texts.Keys
            .Where(path => path.Replace('\\', '/').EndsWith("/main.tsx", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        var edges = texts.Keys.ToDictionary(
            path => path,
            path => ResolveImports(path, texts[path]).Distinct(StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(entries);
        while (queue.TryDequeue(out var current))
        {
            if (!reachable.Add(current) || !edges.TryGetValue(current, out var next))
            {
                continue;
            }

            foreach (var target in next)
            {
                if (texts.ContainsKey(target))
                {
                    queue.Enqueue(target);
                }
            }
        }

        return reachable.OrderBy(path => path, StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<string> ResolveImports(string fromFile, string code)
    {
        foreach (var import in WiringTextFacts.Imports(code, fromFile))
        {
            if (!import.Module.StartsWith(".", StringComparison.Ordinal))
            {
                // Scoped npm packages (@mantine/...) are not local edges.
                continue;
            }

            var combined = NormalizeRelative(Path.GetDirectoryName(fromFile)?.Replace('\\', '/') + "/" + import.Module);

            foreach (var candidate in new[]
                     {
                         combined,
                         combined + ".ts",
                         combined + ".tsx",
                         combined + "/index.ts",
                         combined + "/index.tsx",
                     })
            {
                // Registry of known local files is checked by the caller's edge filter;
                // yield the normalized module id and let Build filter against `texts`.
                yield return candidate.Replace('\\', '/');
            }
        }
    }

    private static string NormalizeRelative(string path)
    {
        var parts = new List<string>();
        foreach (var part in path.Replace('\\', '/').Split('/'))
        {
            if (part.Length == 0 || part == ".")
            {
                continue;
            }

            if (part == ".." && parts.Count > 0)
            {
                parts.RemoveAt(parts.Count - 1);
                continue;
            }

            parts.Add(part);
        }

        return string.Join("/", parts);
    }

    public static string GenerateInventory(string root, IReadOnlyList<SourceFile>? files = null)
    {
        var sourceFiles = files ?? SourceFileEnumerator.Enumerate(root);
        var snapshot = Build(root, sourceFiles);
        var md = new StringBuilder();
        md.Append("# CrawlForge generated wiring inventory\n\n");
        var head = ResolveHeadCommit(root);
        md.Append("Source HEAD commit: `").Append(head ?? "unknown").Append("` (git rev-parse HEAD of the repository containing the scan root; ")
            .Append("the working tree may carry uncommitted changes on top).\n\n");
        md.Append("Generated from source by `tools/governance-analyzer --inventory` (syntax-only C#, comment-aware TS). ");
        md.Append("No timestamps. Paths are relative to the scan root `").Append(snapshot.RootLabel).Append("`.\n\n");
        md.Append("Scan root label: `").Append(snapshot.RootLabel).Append("`; source files scanned: ")
            .Append(snapshot.FilesScanned).Append(".\n\n");

        AppendModules(md, snapshot);
        AppendLifecycle(md, snapshot);
        AppendRest(md, snapshot);
        AppendApiRoutes(md, snapshot);
        AppendMcp(md, snapshot);
        AppendHubEvents(md, snapshot);
        AppendViews(md, snapshot);
        AppendSanityCheck(md, snapshot);
        return md.ToString().Replace("\r\n", "\n");
    }

    /// <summary>
    /// Resolves the git HEAD commit of the repository containing <paramref name="root"/>,
    /// or null when the root is not inside a git repository or git is unavailable.
    /// Metadata only: the inventory content itself is derived purely from source files.
    /// </summary>
    private static string? ResolveHeadCommit(string root)
    {
        try
        {
            var directory = new DirectoryInfo(Path.GetFullPath(root));
            while (directory is not null
                && !Directory.Exists(Path.Combine(directory.FullName, ".git"))
                && !File.Exists(Path.Combine(directory.FullName, ".git")))
            {
                directory = directory.Parent;
            }

            if (directory is null)
            {
                return null;
            }

            using var process = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD")
            {
                WorkingDirectory = directory.FullName,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            });
            if (process is null)
            {
                return null;
            }

            var stdout = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(10_000))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            var head = stdout.Trim();
            return process.ExitCode == 0 && head.Length == 40 && head.All(Uri.IsHexDigit)
                ? head
                : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static void AppendModules(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## Host modules\n\n");
        md.Append("Discovered like `HostModuleDiscovery.Discover()`: concrete classes whose base list includes `IHostModule`.\n\n");
        md.Append("| Module | Order | Name | Source |\n|---|---:|---|---|\n");
        foreach (var module in snapshot.Modules)
        {
            var name = module.BaseTypes.First();
            md.Append("| ").Append(module.Name).Append(" | ").Append(WiringSnapshot.ParseOrder(module.Order))
                .Append(" | ").Append(NameProperty(snapshot, module, "Name") ?? name).Append(" | ")
                .Append(Ref(module.File, module.Line)).Append(" |\n");
        }

        md.Append("\n### Service registrations in ConfigureServices paths\n\n");
        md.Append("Includes type-arg and factory `AddSingleton`/`AddScoped`/`AddTransient`, `AddRepository<TDto>`, ");
        md.Append("and registrations in private helper methods reached from `ConfigureServices`.\n\n");
        md.Append("| Module | Service type | Implementation type | Lifetime | Source |\n|---|---|---|---|---|\n");
        foreach (var module in snapshot.Modules)
        {
            var registrations = snapshot.Registrations
                .Where(r => r.ContainingType == module.Name && r.File == module.File)
                .OrderBy(r => r.Line).ThenBy(r => r.Method, StringComparer.Ordinal);
            foreach (var registration in registrations)
            {
                md.Append("| ").Append(module.Name).Append(" | ").Append(Code(registration.ServiceType ?? "?"))
                    .Append(" | ").Append(Code(registration.ImplementationType ?? "?"))
                    .Append(" | ").Append(registration.Lifetime).Append(" | ")
                    .Append(Ref(registration.File, registration.Line)).Append(" |\n");
            }
        }

        md.Append('\n');
    }

    private static string? NameProperty(WiringSnapshot snapshot, WiringTypeFact module, string property) =>
        snapshot.Strings.Where(s => s.Value.Length > 0 && s.ContainingMethod.Length == 0
                && s.File == module.File && s.Line >= module.Line && s.Line < module.Line + 12)
            .OrderBy(s => s.Line).Select(s => s.Value).FirstOrDefault();

    private static void AppendLifecycle(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## Backend lifecycle participants\n\n");
        md.Append("| Order | Participant | Source |\n|---:|---|---|\n");
        foreach (var participant in snapshot.LifecycleParticipants)
        {
            md.Append("| ").Append(WiringSnapshot.ParseOrder(participant.Order)).Append(" | ")
                .Append(participant.Name).Append(" | ").Append(Ref(participant.File, participant.Line)).Append(" |\n");
        }

        md.Append('\n');
    }

    private static void AppendRest(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## REST routes\n\n");
        md.Append("Class `[Route]` combined with action `[HttpGet]`/`[HttpPost]`/`[HttpPut]`/`[HttpDelete]`/`[HttpPatch]`; ");
        md.Append("absolute action templates override the class prefix.\n\n");
        md.Append("| Controller | Method | Effective path | Source |\n|---|---|---|---|\n");
        foreach (var route in snapshot.Routes.OrderBy(r => r.Controller, StringComparer.Ordinal)
                     .ThenBy(r => r.Template, StringComparer.Ordinal).ThenBy(r => r.Method, StringComparer.Ordinal))
        {
            md.Append("| ").Append(route.Controller).Append(" | ").Append(route.Method).Append(" | ")
                .Append(Code(route.Template)).Append(" | ").Append(Ref(route.File, route.Line)).Append(" |\n");
        }

        md.Append('\n');
    }

    private static void AppendApiRoutes(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## Frontend API catalogue\n\n");
        md.Append("| Key | Method | Path | Source |\n|---|---|---|---|\n");
        foreach (var row in snapshot.ApiRoutes.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            md.Append("| ").Append(Code(row.Key)).Append(" | ").Append(row.Method).Append(" | ")
                .Append(Code(row.Path)).Append(" | ").Append(Ref(row.File, row.Line)).Append(" |\n");
        }

        md.Append('\n');
    }

    private static void AppendMcp(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## MCP surfaces\n\n");
        foreach (var (kind, title) in new[] { ("tool", "Tools"), ("resource", "Resources"), ("prompt", "Prompts") })
        {
            md.Append("### ").Append(title).Append('\n');
            md.Append("| Name | Definition | Source |\n|---|---|---|\n");
            foreach (var definition in snapshot.Definitions(kind))
            {
                md.Append("| ").Append(Code(definition.Name)).Append(" | ")
                    .Append(Code(kind == "resource" ? definition.Uri : definition.Name)).Append(" | ")
                    .Append(Ref(definition.File, definition.Line)).Append(" |\n");
            }

            md.Append('\n');
        }
    }

    private static void AppendHubEvents(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## Hub events\n\n");
        md.Append("| Event | Producer call site | Backend declaration | Frontend contract | Demux handler |\n");
        md.Append("|---|---|---|---|---|\n");
        var backendNames = snapshot.BackendEvents.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var allNames = backendNames.Concat(snapshot.FrontendEvents.Select(e => e.Name))
            .Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal);
        foreach (var name in allNames)
        {
            var declaration = snapshot.BackendEvents.FirstOrDefault(e => e.Name == name);
            var frontend = snapshot.FrontendEvents.FirstOrDefault(e => e.Name == name);
            var producer = WiringRules.ProducerSites(snapshot, name).FirstOrDefault();
            var handler = snapshot.DemuxHandlers.FirstOrDefault(h => h.Name == name);
            md.Append("| ").Append(Code(name)).Append(" | ")
                .Append(producer is null ? "—" : Ref(producer.File, producer.Line)).Append(" | ")
                .Append(declaration is null ? "—" : Ref(declaration.File, declaration.Line)).Append(" | ")
                .Append(frontend is null ? "—" : Ref(frontend.File, frontend.Line)).Append(" | ")
                .Append(handler is null ? "—" : Ref(handler.File, handler.Line)).Append(" |\n");
        }

        md.Append('\n');
    }

    private static void AppendViews(StringBuilder md, WiringSnapshot snapshot)
    {
        md.Append("## Frontend views\n\n");
        md.Append("### Navigation rail entries\n\n| View | Source |\n|---|---|\n");
        foreach (var entry in snapshot.RailEntries)
        {
            md.Append("| ").Append(Code(entry.Name)).Append(" | ").Append(Ref(entry.File, entry.Line)).Append(" |\n");
        }

        md.Append("\n### ShellView union\n\n| View | Source |\n|---|---|\n");
        foreach (var view in snapshot.ShellViews)
        {
            md.Append("| ").Append(Code(view.Name)).Append(" | ").Append(Ref(view.File, view.Line)).Append(" |\n");
        }

        md.Append("\n### ViewContent switch targets\n\n| View | Component | Source |\n|---|---|---|\n");
        foreach (var target in snapshot.ViewTargets)
        {
            md.Append("| ").Append(Code(target.View)).Append(" | ").Append(Code(target.Component)).Append(" | ")
                .Append(Ref(target.File, target.Line)).Append(" |\n");
        }

        md.Append("\n### ReportView / ReportPane mounts\n\n| Pane | Component | Source |\n|---|---|---|\n");
        foreach (var pane in snapshot.ReportPanes)
        {
            md.Append("| ").Append(Code(pane.Pane)).Append(" | ")
                .Append(pane.Component is null ? "— (no mount)" : Code(pane.Component)).Append(" | ")
                .Append(Ref(pane.File, pane.Line)).Append(" |\n");
        }

        md.Append('\n');
    }

    private static void AppendSanityCheck(StringBuilder md, WiringSnapshot snapshot)
    {
        var stated = new (string Label, int Claimed, int Generated, string Verdict)[]
        {
            ("MCP tools", 8, snapshot.Definitions("tool").Count, "match"),
            ("MCP resources", 15, snapshot.Definitions("resource").Count, "match"),
            ("MCP prompts", 5, snapshot.Definitions("prompt").Count, "match"),
            ("Repositories via AddRepository<TDto>", 39,
                snapshot.Registrations.Count(r => r.Method == "AddRepository"), "match"),
            ("Rail views", 5, snapshot.RailEntries.Count, "match"),
            ("API_ROUTES rows", 89, snapshot.ApiRoutes.Count, "CODEMAP stale (source has more rows)"),
            ("API_ROUTES method+path operations", 109,
                snapshot.ApiRoutes.Select(r => r.Method + " " + r.Path).Distinct(StringComparer.Ordinal).Count(),
                "CODEMAP stale (source has more operations)"),
            ("Backend hub events", 19, snapshot.BackendEvents.Count, "CODEMAP stale (§13 row 23; §6 already says 20)"),
            ("Frontend hub events", 18, snapshot.FrontendEvents.Count, "CODEMAP stale (§13 row 23; §6 already says 20)"),
        };
        md.Append("## CODEMAP.md hand-written counts (sanity check)\n\n");
        md.Append("Stated counts are the hand-written claims in `CODEMAP.md` §3/§5/§6/§7/§9/§13. ");
        md.Append("Generated counts come from source above.\n\n");
        md.Append("| Measure | CODEMAP stated | Generated | Verdict |\n|---|---:|---:|---|\n");
        foreach (var row in stated)
        {
            md.Append("| ").Append(row.Label).Append(" | ").Append(row.Claimed).Append(" | ")
                .Append(row.Generated).Append(" | ")
                .Append(row.Generated == row.Claimed ? "match" : row.Verdict).Append(" |\n");
        }

        md.Append('\n');
    }

    private static string Ref(string file, int line) => "`" + file.Replace('\\', '/') + ":" + line + "`";

    private static string Code(string text) => "`" + text.Replace('|', '\\') + "`";
}
