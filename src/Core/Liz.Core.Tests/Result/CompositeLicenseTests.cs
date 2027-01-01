using System.Text.Json;
using System.Xml.Linq;
using ArrangeContext.Moq;
using Liz.Core.License.Contracts.Models;
using Liz.Core.License.Sources.LicenseInformation;
using Liz.Core.Logging.Contracts;
using Liz.Core.PackageReferences.Contracts.Models;
using Liz.Core.Result;
using Liz.Core.Result.Contracts;
using Liz.Core.Result.Contracts.Exceptions;
using Liz.Core.Settings;
using Moq;
using Xunit;

namespace Liz.Core.Tests.Result;

public sealed class CompositeLicenseTests
{
    [Fact]
    public async Task Exports_Individual_Types_And_Keeps_The_Expression_In_Json_And_Print_Output()
    {
        const string expression = "(MIT OR Apache-2.0) AND (MIT OR GPL-2.0+ WITH Classpath-exception-2.0)";
        var package = await ReadPackageAsync(expression);
        var info = package.LicenseInformation;
        info.Url = "https://example.org/license";
        info.AddLicenseType("Other"); // A fallback URL mapping must not change the declaration.

        var json = JsonSerializer.Serialize(package, SourceGenerationContext.Default.PackageReference);
        using var document = JsonDocument.Parse(json);
        var license = document.RootElement.GetProperty("LicenseInformation");
        Assert.Equal(new[] { "MIT", "Apache-2.0", "GPL-2.0+ WITH Classpath-exception-2.0" },
            license.GetProperty("Types").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(expression, license.GetProperty("Expression").GetString());
        Assert.Equal(info.Url, license.GetProperty("Url").GetString());

        var logger = new Mock<ILogger>();
        var printer = new PrintPackageDetailsResultProcessor(Mock.Of<ExtractLicensesSettingsBase>(), logger.Object);
        await printer.ProcessResultsAsync(new[] { package });

        logger.Verify(log => log.Log(LogLevel.Information,
            It.Is<string>(message => message.Contains(expression) && message.Contains(info.Url)), null), Times.Once);
    }

    [Theory]
    [InlineData("MIT AND ISC", true, false)]
    [InlineData("MIT OR ISC", true, false)]
    [InlineData("MIT OR Apache-2.0", true, true)]
    [InlineData("Apache-2.0 OR BSD-2-Clause", false, false)]
    [InlineData("MIT AND Apache-2.0", false, false)]
    [InlineData("MIT OR Apache-2.0 AND BSD-2-Clause", true, true)]
    [InlineData("Apache-2.0 AND GPL-2.0-only WITH Classpath-exception-2.0 OR MIT", true, true)]
    [InlineData("Apache-2.0 AND (GPL-2.0-only WITH Classpath-exception-2.0 OR MIT)", false, false)]
    [InlineData("MIT\tAND\n(ISC OR Apache-2.0)", true, true)]
    [InlineData("(MIT OR Apache-2.0) AND BSD-2-Clause", false, false)]
    [InlineData("(MIT OR Apache-2.0) AND ISC", true, true)]
    [InlineData("MIT AND (Apache-2.0 OR BSD-2-Clause)", false, false)]
    [InlineData("(MIT AND Apache-2.0) OR (ISC AND BSD-2-Clause)", false, false)]
    public async Task Applies_Operators_To_Both_Lists(string expression, bool allowed, bool warning)
    {
        var package = await ReadPackageAsync(expression);

        foreach (var useWhitelist in new[] { true, false })
        {
            var settings = Mock.Of<ExtractLicensesSettingsBase>();
            var logger = new Mock<ILogger>();
            IResultProcessor processor;
            if (useWhitelist)
            {
                settings.LicenseTypeWhitelist = new List<string> { "mit", "ISC" };
                processor = new ValidateLicenseTypesWhitelistResultProcessor(settings, logger.Object);
            }
            else
            {
                settings.LicenseTypeBlacklist = new List<string>
                {
                    "apache-2.0", "BSD-2-Clause", "GPL-2.0-only WITH Classpath-exception-2.0"
                };
                processor = new ValidateLicenseTypesBlacklistResultProcessor(settings, logger.Object);
            }

            if (allowed)
            {
                await processor.ProcessResultsAsync(new[] { package });
            }
            else
            {
                var error = await Assert.ThrowsAsync<LicenseTypesInvalidException>(
                    () => processor.ProcessResultsAsync(new[] { package }));
                Assert.Contains(expression, error.Message);
            }

            logger.Verify(log => log.Log(LogLevel.Warning,
                It.Is<string>(message => message.Contains(package.Name) && message.Contains(expression)), null),
                warning ? Times.Once() : Times.Never());
        }
    }

    [Fact]
    public async Task Matches_The_Whole_Qualified_Type()
    {
        const string qualified = "GPL-2.0+ WITH Classpath-exception-2.0";
        var package = await ReadPackageAsync($"MIT AND {qualified}");
        var settings = Mock.Of<ExtractLicensesSettingsBase>();
        settings.LicenseTypeWhitelist = new List<string> { "MIT", "GPL-2.0+" };
        var validator = new ValidateLicenseTypesWhitelistResultProcessor(settings, Mock.Of<ILogger>());

        await Assert.ThrowsAsync<LicenseTypesInvalidException>(
            () => validator.ProcessResultsAsync(new[] { package }));

        settings.LicenseTypeWhitelist.Add(qualified);
        await validator.ProcessResultsAsync(new[] { package });
    }

    [Fact]
    public async Task Preserves_The_Existing_Rules_For_Multiple_Inferred_Types()
    {
        var package = new PackageReference("Example", "net8.0", "1.0.0");
        package.LicenseInformation.AddLicenseType("MIT");
        package.LicenseInformation.AddLicenseType("Apache-2.0");
        var settings = Mock.Of<ExtractLicensesSettingsBase>();
        settings.LicenseTypeWhitelist = new List<string> { "MIT" };
        var logger = new Mock<ILogger>();
        var whitelist = new ValidateLicenseTypesWhitelistResultProcessor(settings, logger.Object);

        await whitelist.ProcessResultsAsync(new[] { package });
        logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<string>(), null), Times.Never);

        settings.LicenseTypeWhitelist.Clear();
        settings.LicenseTypeBlacklist = new List<string> { "Apache-2.0" };
        var blacklist = new ValidateLicenseTypesBlacklistResultProcessor(settings, logger.Object);
        await Assert.ThrowsAsync<LicenseTypesInvalidException>(() => blacklist.ProcessResultsAsync(new[] { package }));
    }

    [Theory]
    [InlineData("Custom-License")]
    [InlineData("MIT OR")]
    [InlineData("(MIT AND ISC")]
    [InlineData("MIT OR OR ISC")]
    [InlineData("MIT AND (Apache-2.0 OR)")]
    [InlineData("MIT WITH")]
    [InlineData("MIT OR ISC)")]
    [InlineData("MIT ()")]
    [InlineData("MIT OR +")]
    public async Task Does_Not_Extract_A_Partial_List_From_Unrecognized_Values(string value)
    {
        var package = await ReadPackageAsync(value);

        Assert.Equal(new[] { value }, package.LicenseInformation.Types);
    }

    private static async Task<PackageReference> ReadPackageAsync(string expression)
    {
        var source = ArrangeContext<LicenseElementLicenseInformationSource>.Create().Build();
        var context = new GetLicenseInformationContext
        {
            NugetSpecificationFileXml = XDocument.Parse($"""
                <package xmlns="http://schemas.microsoft.com/packaging/2012/06/nuspec.xsd">
                    <metadata><license type="expression">{expression}</license></metadata>
                </package>
                """)
        };

        await source.GetInformationAsync(context);

        return new PackageReference("Example", "net8.0", "1.0.0")
        {
            LicenseInformation = context.LicenseInformation
        };
    }
}
