using CrawlForge.Data.Migrations.Schema;
using Xunit;

namespace CrawlForge.Data.Migrations.Tests.Support;

/// <summary>
/// AH-25 ratchet for the schema catalog version. Migrations are append-only, so the
/// latest version may only ever INCREASE: a legitimate additive migration never fails
/// this guard, while a released migration disappearing does. Raise <see cref="Baseline"/>
/// in the same commit that adds a migration (the pattern of governance/wiring-baseline.json).
/// </summary>
public static class SchemaVersionRatchet
{
    /// <summary>Highest reviewed schema version (2026-12-15: version 9, finding priority columns).</summary>
    public const int Baseline = 9;

    /// <summary>Asserts the catalog has not regressed below the reviewed baseline.</summary>
    public static void AssertNotBelowBaseline()
    {
        Assert.True(
            SchemaCatalog.LatestVersion >= Baseline,
            $"SchemaCatalog.LatestVersion is {SchemaCatalog.LatestVersion}, below the reviewed baseline {Baseline}: a released migration was removed. If that is intentional, lower SchemaVersionRatchet.Baseline in the same commit.");
    }
}
