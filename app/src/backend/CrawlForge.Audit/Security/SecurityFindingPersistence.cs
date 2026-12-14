using System.Globalization;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Security finding-draft → persistence mapping (owned by the security family).
/// Real-producer → real-consumer conformance target: the drafts produced by
/// <see cref="SecurityRuleAnalyzer"/> are mapped onto the locked
/// <see cref="FindingDto"/> shape, enriched with the first-seen audit reference
/// (§7.5), and persisted through the locked write repository with the shared
/// suppression rule (<see cref="FindingEmitter.IsSuppressed"/>). The repository
/// is the only external boundary and is the only thing a conformance test fakes.
/// </summary>
public sealed class SecurityFindingPersistence
{
    private readonly IReadRepository<FindingSuppressionDto> _suppressions;
    private readonly IWriteRepository<FindingDto> _findings;

    /// <summary>Creates the mapper over the locked repositories.</summary>
    /// <param name="suppressions">Suppression read repository.</param>
    /// <param name="findings">Finding write repository.</param>
    public SecurityFindingPersistence(
        IReadRepository<FindingSuppressionDto> suppressions,
        IWriteRepository<FindingDto> findings)
    {
        _suppressions = suppressions;
        _findings = findings;
    }

    /// <summary>
    /// Maps one draft onto the locked persistence shape. The taxonomy category,
    /// severity, URL scope, evidence and recommendation key are carried verbatim;
    /// the surrogate identifier is assigned by the repository.
    /// </summary>
    /// <param name="draft">Draft produced by the security family.</param>
    /// <param name="auditId">Owning audit.</param>
    /// <returns>The persistence-shaped finding.</returns>
    public static FindingDto ToFindingDto(FindingDraft draft, long auditId) => new(
        Id: 0,
        AuditId: auditId,
        RuleKey: draft.RuleKey,
        Category: draft.Category,
        Severity: draft.Severity,
        UrlId: draft.UrlId,
        EvidenceJson: draft.EvidenceJson,
        RecommendationKey: draft.RecommendationKey,
        IsSuppressed: false,
        BusinessImportance: draft.BusinessImportance,
        RemediationEffort: draft.RemediationEffort);

    /// <summary>
    /// Maps and persists drafts in order, applying the shared project-scoped
    /// suppression rule. Suppressed findings stay persisted and inspectable.
    /// </summary>
    /// <param name="auditId">Owning audit.</param>
    /// <param name="projectId">Owning project (suppression scope).</param>
    /// <param name="drafts">Security finding drafts.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The persisted findings, in draft order.</returns>
    public async Task<IReadOnlyList<FindingDto>> EmitAsync(
        long auditId,
        long projectId,
        IReadOnlyList<FindingDraft> drafts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        var suppressions = await LoadSuppressionsAsync(projectId, cancellationToken).ConfigureAwait(false);
        var persisted = new List<FindingDto>(drafts.Count);

        foreach (var draft in drafts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dto = ToFindingDto(draft, auditId) with
            {
                EvidenceJson = PipelineDiagnostics.MergeEvidence(draft.EvidenceJson, new Dictionary<string, object?>
                {
                    ["firstSeenAuditId"] = auditId,
                }),
                IsSuppressed = FindingEmitter.IsSuppressed(draft, suppressions),
            };

            persisted.Add(await _findings.CreateAsync(dto, cancellationToken).ConfigureAwait(false));
        }

        return persisted;
    }

    private async Task<IReadOnlyList<FindingSuppressionDto>> LoadSuppressionsAsync(
        long projectId,
        CancellationToken cancellationToken)
    {
        var page = await _suppressions.ListAsync(
            new ListQuery(
                Limit: 10000,
                Filters: new Dictionary<string, string>
                {
                    ["ProjectId"] = projectId.ToString(CultureInfo.InvariantCulture),
                }),
            cancellationToken).ConfigureAwait(false);
        return page.Items;
    }
}
