using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.BtcPay.Application;
using Innovayse.Hostpanel.Plugins.BtcPay.Domain;
using Innovayse.Hostpanel.Plugins.BtcPay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.BtcPay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The SHA-256 of the official logo, taken from the file BTCPay publishes at the source named in the readme. The
    /// text hashed is, joined by a line feed in file order, one line per <c>style</c>, <c>path</c>, <c>polygon</c> and
    /// <c>rect</c> element: its local name, its attributes sorted by name as <c>name=value</c> pairs joined by a
    /// semicolon, and, for the <c>style</c> element only, its text. The ids and the title are not part of it.
    /// </summary>
    private const string OfficialLogoDigest = "ccf164e23ba2cca152c56c51c68d6d35ceabd372a82cefe956149b5a171eafe7";

    /// <summary>
    /// The longest plugin id the host accepts, in characters.
    /// </summary>
    private const int MaxPluginIdLength = 64;

    /// <summary>
    /// The elements that make up the logo's shapes and colours.
    /// </summary>
    private static readonly string[] LogoElements = ["style", "path", "polygon", "rect"];

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    /// <remarks>
    /// The web defaults are used on purpose: they are how the host reads the same file (camelCase names, names
    /// matched without regard to case), so a manifest that parses here parses there.
    /// </remarks>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// Loads the icon shipped beside the test assembly as a document.
    /// </summary>
    /// <returns>The icon document.</returns>
    private static XDocument LoadIcon()
    {
        return XDocument.Load(Path.Combine(AppContext.BaseDirectory, "assets", "icon.svg"));
    }

    /// <summary>
    /// Describes one element of the logo for the digest: its local name, its attributes sorted by name, and its text
    /// for the style sheet.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The line that goes into the digest.</returns>
    private static string DescribeShape(XElement element)
    {
        var attributes = element.Attributes()
            .OrderBy(a => a.Name.LocalName, StringComparer.Ordinal)
            .Select(a => a.Name.LocalName + "=" + a.Value);
        var text = element.Name.LocalName == "style" ? element.Value : string.Empty;
        return element.Name.LocalName + "|" + string.Join(";", attributes) + "|" + text;
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_Declaration_IsAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(BtcPayPaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", manifest.Id);
        Assert.InRange(manifest.Id.Length, 1, MaxPluginIdLength);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The webhook is declared as the one callback route, a POST with no permission and no streaming, the manifest
    /// promises the endpoints capability, and the gateway implements the interface that promise means. No client or
    /// admin route and no external origin is declared: BTCPay is the merchant's own server and the webhook is inbound.
    /// </summary>
    [Fact]
    public void Manifest_Webhook_IsDeclaredAsTheOnlyCallbackRoute()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints }, manifest.Capabilities.ToArray());
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal(BtcPayPaymentGateway.WebhookRoute, route.Path);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(BtcPayPaymentGateway)));
    }

    /// <summary>
    /// The webhook secret is an optional secret setting, so the host stores it encrypted and never shows it again.
    /// </summary>
    [Fact]
    public void Manifest_WebhookSecret_IsAnOptionalSecret()
    {
        var setting = Load().GetSettings().Single(s => s.Key == BtcPayConfigKeys.WebhookSecret);

        Assert.Equal(PluginSettingType.Secret, setting.Type);
        Assert.False(setting.Required);
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_Assembly_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(BtcPayPaymentGateway).Assembly.GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>
    /// The entry point names the gateway class, and that class implements the payment contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPoint_IsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(BtcPayPaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(BtcPayPaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(BtcPayPaymentGateway).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        var expected = new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build);

        Assert.Equal(Version.Parse(Load().Version), expected);
    }

    /// <summary>
    /// The settings are typed: the address is a URL, the store id is text, the key is a secret, the currency is a
    /// select, and those four are required; the checkout settings are optional numbers and texts.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreTypedAndRequired()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Url, settings[BtcPayConfigKeys.ServerUrl].Type);
        Assert.Equal(PluginSettingType.Text, settings[BtcPayConfigKeys.StoreId].Type);
        Assert.Equal(PluginSettingType.Secret, settings[BtcPayConfigKeys.ApiKey].Type);
        Assert.Equal(PluginSettingType.Select, settings[BtcPayConfigKeys.Currency].Type);
        var required = new[]
        {
            BtcPayConfigKeys.ServerUrl, BtcPayConfigKeys.StoreId, BtcPayConfigKeys.ApiKey, BtcPayConfigKeys.Currency,
        };
        Assert.All(settings.Values, setting => Assert.Equal(required.Contains(setting.Key), setting.Required));
        Assert.Equal(PluginSettingType.Number, settings[BtcPayConfigKeys.PaymentTolerance].Type);
        Assert.Equal(0m, settings[BtcPayConfigKeys.PaymentTolerance].Min);
        Assert.Equal(100m, settings[BtcPayConfigKeys.PaymentTolerance].Max);
        Assert.Equal(PluginSettingType.Number, settings[BtcPayConfigKeys.ExpirationMinutes].Type);
        Assert.Equal(PluginSettingType.Number, settings[BtcPayConfigKeys.MonitoringMinutes].Type);
        Assert.Equal(PluginSettingType.Text, settings[BtcPayConfigKeys.SpeedPolicy].Type);
        Assert.Equal(PluginSettingType.Text, settings[BtcPayConfigKeys.DefaultPaymentMethod].Type);
        Assert.Equal(PluginSettingType.Text, settings[BtcPayConfigKeys.PaymentMethods].Type);
    }

    /// <summary>
    /// Every setting key the code reads is declared, and nothing is declared that the code ignores.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            BtcPayConfigKeys.ServerUrl,
            BtcPayConfigKeys.StoreId,
            BtcPayConfigKeys.ApiKey,
            BtcPayConfigKeys.Currency,
            BtcPayConfigKeys.PaymentTolerance,
            BtcPayConfigKeys.ExpirationMinutes,
            BtcPayConfigKeys.MonitoringMinutes,
            BtcPayConfigKeys.SpeedPolicy,
            BtcPayConfigKeys.DefaultPaymentMethod,
            BtcPayConfigKeys.PaymentMethods,
            BtcPayConfigKeys.WebhookSecret,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// The currency select offers exactly the currencies the code prices invoices in: each one is known to the code,
    /// and the code knows no three letter currency the select leaves out.
    /// </summary>
    [Fact]
    public void Manifest_CurrencySelect_OffersExactlyTheCurrenciesTheCodeKnows()
    {
        var offered = Load().GetSettings()
            .Single(s => s.Key == BtcPayConfigKeys.Currency)
            .Options.Select(o => o.Value)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();
        var known = new List<string>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var alpha = new string([first, second, third]);
                    if (BtcPayCurrencies.FromAlpha(alpha) is not null)
                    {
                        known.Add(alpha);
                    }
                }
            }
        }

        Assert.NotEmpty(offered);
        Assert.Equal(known, offered);
    }

    /// <summary>
    /// The select defaults are real options.
    /// </summary>
    [Fact]
    public void Manifest_SelectDefaults_AreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// English, Russian and Armenian define the same keys, none of them empty.
    /// </summary>
    [Fact]
    public void Manifest_Locales_DefineTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>
    /// Every label and description of a setting is a text key that exists in the English locale.
    /// </summary>
    [Fact]
    public void Manifest_SettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The icon is BTCPay Server's official logo: the style sheet and the attributes of every shape hash to the value
    /// taken from the logo file BTCPay publishes (the source named in the readme), so an edit or a redraw fails here.
    /// </summary>
    [Fact]
    public void Manifest_Icon_UsesTheOfficialLogoShapes()
    {
        var lines = LoadIcon().Descendants()
            .Where(e => LogoElements.Contains(e.Name.LocalName))
            .Select(DescribeShape)
            .ToList();

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
        var digest = Convert.ToHexString(hash).ToLowerInvariant();

        Assert.Equal(OfficialLogoDigest, digest);
    }

    /// <summary>
    /// The icon carries a role and a title, the two things added to the official file.
    /// </summary>
    [Fact]
    public void Manifest_Icon_HasARoleAndATitle()
    {
        var root = LoadIcon().Root ?? throw new InvalidOperationException("The icon has no root.");

        Assert.Equal("img", (string?)root.Attribute("role"));
        Assert.Equal("BTCPay Server", root.Descendants().Single(e => e.Name.LocalName == "title").Value);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root ?? throw new InvalidOperationException("The icon has no root.");
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        string[] forbidden = ["script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set"];
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value, StringComparison.Ordinal);
                }

                var isNamespaceDeclaration = attribute.Name.LocalName == "xmlns"
                    || attribute.Name.NamespaceName == "http://www.w3.org/2000/xmlns/";
                if (!isNamespaceDeclaration)
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
