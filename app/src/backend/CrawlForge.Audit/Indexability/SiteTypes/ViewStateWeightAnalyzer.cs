using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// Per-page ViewState weight measurement (FS-CRAWL-001 §7.19): the decoded byte
/// weight of the ASP.NET <c>__VIEWSTATE</c> and <c>__EVENTVALIDATION</c> hidden
/// inputs, with the encoded character lengths as secondary evidence.
/// </summary>
/// <param name="ViewStateBytes">Decoded __VIEWSTATE weight (encoded length when the value is not valid base64).</param>
/// <param name="EventValidationBytes">Decoded __EVENTVALIDATION weight (encoded length fallback).</param>
/// <param name="TotalBytes">Combined weight compared against the threshold.</param>
/// <param name="ViewStateEncodedLength">Raw attribute character length of __VIEWSTATE.</param>
/// <param name="EventValidationEncodedLength">Raw attribute character length of __EVENTVALIDATION.</param>
/// <param name="Source">Capture measured: raw or rendered.</param>
/// <param name="DecodedFromBase64">False when any value fell back to its encoded length.</param>
public sealed record ViewStateMeasurement(
    long ViewStateBytes,
    long EventValidationBytes,
    long TotalBytes,
    long ViewStateEncodedLength,
    long EventValidationEncodedLength,
    string Source,
    bool DecodedFromBase64);

/// <summary>
/// ViewState weight rule (FS-CRAWL-001 §7.19, CR-009; CAP-C-X05; fixture trap
/// large-viewstate): the size of <c>__VIEWSTATE</c> and <c>__EVENTVALIDATION</c>
/// is measured per page and reported above a configurable threshold
/// (default 100 KB). The decoded base64 payload is the true page weight; values
/// that are not valid base64 fall back to their encoded character length
/// (never under-reported as zero).
/// </summary>
/// <remarks>
/// Pure function of the stored page context: no network, no database reads;
/// re-runs identically from stored artifacts on re-audit (§9.6). The raw
/// document is preferred (ViewState is server-emitted form state); the rendered
/// document is the fallback when no raw document exists.
/// </remarks>
public sealed class ViewStateWeightAnalyzer
{
    private static readonly JsonSerializerOptions EvidenceOptions = new(JsonSerializerDefaults.Web);

    private readonly SiteTypeOptions _options;

    /// <summary>Creates the analyzer with local configuration.</summary>
    /// <param name="options">Site-type options; null uses bundled defaults (100 KB threshold).</param>
    /// <exception cref="ArgumentOutOfRangeException">An option bound is invalid.</exception>
    public ViewStateWeightAnalyzer(SiteTypeOptions? options = null)
    {
        _options = options ?? SiteTypeOptions.Default;
        _options.Validate();
    }

    /// <summary>The configured threshold in bytes (default 102400 = 100 KB).</summary>
    public long ThresholdBytes => _options.ViewStateThresholdBytes;

    /// <summary>
    /// Measures the page's ViewState weight, or null when the page carries no
    /// <c>__VIEWSTATE</c>/<c>__EVENTVALIDATION</c> hidden inputs.
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>The measurement, or null.</returns>
    public ViewStateMeasurement? Measure(PageAuditContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Document is not null)
        {
            return MeasureDocument(context.Document, "raw");
        }

        return context.RenderedDocument is not null
            ? MeasureDocument(context.RenderedDocument, "rendered")
            : null;
    }

    /// <summary>
    /// Produces the <c>performance.viewstate-weight</c> finding when the combined
    /// weight exceeds the configured threshold.
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <param name="measurement">Measurement from <see cref="Measure"/>; null yields no finding.</param>
    /// <returns>The finding draft, or null when at/below threshold or unmeasured.</returns>
    public FindingDraft? CreateFinding(PageAuditContext context, ViewStateMeasurement? measurement)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (measurement is null || measurement.TotalBytes <= _options.ViewStateThresholdBytes)
        {
            return null;
        }

        string message = string.Format(
            CultureInfo.InvariantCulture,
            "ViewState weight: __VIEWSTATE + __EVENTVALIDATION total {0} bytes exceeds the {1}-byte threshold; large ViewState inflates page weight and slows crawling and rendering.",
            measurement.TotalBytes,
            _options.ViewStateThresholdBytes);

        return new FindingDraft(
            FindingRuleKeys.PerformanceViewstateWeight,
            AuditCategory.Performance,
            FindingSeverity.Warning,
            context.Url.Id,
            JsonSerializer.Serialize(new
            {
                message,
                pageUrl = context.Url.CanonicalUrl,
                viewStateBytes = measurement.ViewStateBytes,
                eventValidationBytes = measurement.EventValidationBytes,
                totalBytes = measurement.TotalBytes,
                thresholdBytes = _options.ViewStateThresholdBytes,
                viewStateEncodedLength = measurement.ViewStateEncodedLength,
                eventValidationEncodedLength = measurement.EventValidationEncodedLength,
                decodedFromBase64 = measurement.DecodedFromBase64,
                source = measurement.Source,
            }, EvidenceOptions),
            RecommendationKeys.ForRule(FindingRuleKeys.PerformanceViewstateWeight));
    }

    private static ViewStateMeasurement? MeasureDocument(DomDocument document, string source)
    {
        long viewStateBytes = 0;
        long eventValidationBytes = 0;
        long viewStateEncoded = 0;
        long eventValidationEncoded = 0;
        bool found = false;
        bool allDecoded = true;

        foreach (DomNode input in DomTraversal.Elements(document, "input"))
        {
            string? type = DomTraversal.Attribute(input, "type");
            if (!string.Equals(type?.Trim(), "hidden", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? name = DomTraversal.Attribute(input, "name")?.Trim();
            bool isViewState = string.Equals(name, "__VIEWSTATE", StringComparison.OrdinalIgnoreCase);
            bool isEventValidation = string.Equals(name, "__EVENTVALIDATION", StringComparison.OrdinalIgnoreCase);
            if (!isViewState && !isEventValidation)
            {
                continue;
            }

            string value = DomTraversal.Attribute(input, "value") ?? string.Empty;
            found = true;
            long encoded = value.Length;
            long weight = DecodeWeight(value, out bool decoded);
            allDecoded &= decoded;

            if (isViewState)
            {
                viewStateBytes += weight;
                viewStateEncoded += encoded;
            }
            else
            {
                eventValidationBytes += weight;
                eventValidationEncoded += encoded;
            }
        }

        return found
            ? new ViewStateMeasurement(
                viewStateBytes,
                eventValidationBytes,
                viewStateBytes + eventValidationBytes,
                viewStateEncoded,
                eventValidationEncoded,
                source,
                allDecoded)
            : null;
    }

    /// <summary>
    /// Decoded base64 byte weight; invalid base64 falls back to the encoded
    /// character length so oversized non-base64 payloads are never ignored.
    /// </summary>
    private static long DecodeWeight(string value, out bool decoded)
    {
        decoded = false;
        if (value.Length == 0)
        {
            return 0;
        }

        // Maximum decoded size of a base64 payload: 3 bytes per 4 characters.
        byte[] buffer = new byte[(value.Length / 4 * 3) + 3];
        if (Convert.TryFromBase64String(value, buffer, out int written))
        {
            decoded = true;
            return written;
        }

        return value.Length;
    }
}
