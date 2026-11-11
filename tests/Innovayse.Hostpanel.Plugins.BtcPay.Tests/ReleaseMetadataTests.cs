using System.Text.Json;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests;

/// <summary>
/// What a release must carry so the marketplace can show it completely: the optional manifest members that state the
/// host range, the permissions, the licence and the documentation and support links, and a <c>CHANGELOG.md</c> section
/// for the version, because the changelog ships inside the signed package and the marketplace takes the release notes
/// of the uploaded version from it. The marketplace refuses a version without notes, so these tests fail first, in this
/// repository, instead of at publish time.
/// </summary>
public sealed class ReleaseMetadataTests
{
    /// <summary>
    /// The shortest release notes the marketplace accepts, in characters.
    /// </summary>
    private const int MinNotesLength = 10;

    /// <summary>
    /// The longest release notes the marketplace accepts, in characters.
    /// </summary>
    private const int MaxNotesLength = 10000;

    /// <summary>
    /// The permission names a manifest may declare.
    /// </summary>
    private static readonly string[] KnownPermissions =
        ["process", "rawSockets", "reflectionEmit", "nativeInterop", "fileSystem"];

    /// <summary>
    /// A strict <c>major.minor.patch</c> version, the only form the host range accepts.
    /// </summary>
    private static readonly Regex StrictVersion = new(@"^\d+\.\d+\.\d+$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Reads the lines of the changelog as written in the repository.
    /// </summary>
    /// <returns>The lines of <c>CHANGELOG.md</c>.</returns>
    private static string[] ReadChangelogLines()
    {
        return File.ReadAllLines(Path.Combine(PluginFiles.RepositoryRoot(), "CHANGELOG.md"));
    }

    /// <summary>
    /// Reads a text member of the manifest.
    /// </summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is not text.</returns>
    private static string? Text(JsonDocument manifest, string name)
    {
        return manifest.RootElement.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;
    }

    /// <summary>
    /// Reads a text member of the manifest that must be there.
    /// </summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text.</returns>
    private static string RequiredText(JsonDocument manifest, string name)
    {
        return Text(manifest, name)
            ?? throw new InvalidOperationException($"The manifest has no text member '{name}'.");
    }

    /// <summary>
    /// The plugin is proprietary: the manifest says so and the LICENSE file opens with the all rights reserved notice,
    /// so the two cannot drift apart.
    /// </summary>
    [Fact]
    public void Manifest_License_IsProprietaryAndAgreesWithTheLicenceFile()
    {
        using var manifest = PluginFiles.ReadManifest();
        var licence = File.ReadAllText(Path.Combine(PluginFiles.RepositoryRoot(), "LICENSE"));

        Assert.Equal("Proprietary", Text(manifest, "license"));
        Assert.StartsWith("Copyright (c) 2026 Innovayse. All rights reserved.", licence, StringComparison.Ordinal);
    }

    /// <summary>
    /// The host range starts at a strict version, and an upper bound, when there is one, is a strict version that is
    /// not below it.
    /// </summary>
    [Fact]
    public void Manifest_HostRange_IsStrictVersions()
    {
        using var manifest = PluginFiles.ReadManifest();
        var minimum = RequiredText(manifest, "minHostVersion");
        var maximum = Text(manifest, "maxHostVersion");

        Assert.Matches(StrictVersion, minimum);
        if (maximum is not null)
        {
            Assert.Matches(StrictVersion, maximum);
            Assert.True(
                Version.Parse(maximum) >= Version.Parse(minimum), "maxHostVersion must not be below minHostVersion.");
        }
    }

    /// <summary>
    /// The manifest states its permissions: the list is present and holds only names the marketplace knows.
    /// </summary>
    [Fact]
    public void Manifest_Permissions_AreDeclaredAndKnown()
    {
        using var manifest = PluginFiles.ReadManifest();

        Assert.True(
            manifest.RootElement.TryGetProperty("permissions", out var permissions),
            "The manifest must state its permissions, even when it needs none.");
        Assert.Equal(JsonValueKind.Array, permissions.ValueKind);
        foreach (var permission in permissions.EnumerateArray())
        {
            Assert.Contains(permission.GetString() ?? string.Empty, KnownPermissions);
        }
    }

    /// <summary>
    /// The documentation link is https and the support link is https or mailto.
    /// </summary>
    [Fact]
    public void Manifest_Links_PointToDocumentationAndSupport()
    {
        using var manifest = PluginFiles.ReadManifest();
        var documentation = RequiredText(manifest, "documentationUrl");
        var support = RequiredText(manifest, "supportUrl");

        Assert.StartsWith("https://", documentation, StringComparison.Ordinal);
        var isHttps = support.StartsWith("https://", StringComparison.Ordinal);
        var isMailto = support.StartsWith("mailto:", StringComparison.Ordinal);
        Assert.True(isHttps || isMailto, "supportUrl must be an https address or a mailto address.");
    }

    /// <summary>
    /// The changelog has a section for the version being released, long enough for the marketplace to accept it as
    /// release notes.
    /// </summary>
    [Fact]
    public void Changelog_Section_HasReleaseNotesForTheVersion()
    {
        using var manifest = PluginFiles.ReadManifest();
        var lines = ReadChangelogLines();

        var heading = "## [" + RequiredText(manifest, "version") + "]";
        var start = Array.FindIndex(lines, line => line.StartsWith(heading, StringComparison.Ordinal));
        Assert.True(start >= 0, "CHANGELOG.md has no section '" + heading + "'.");

        var section = lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));
        var notes = string.Join('\n', section).Trim();

        Assert.InRange(notes.Length, MinNotesLength, MaxNotesLength);
    }
}
