using Liz.Core.Logging;
using Liz.Core.Logging.Contracts;
using Liz.Core.PackageReferences.Contracts.Models;
using Liz.Core.Result.Contracts;
using Liz.Core.Settings;

namespace Liz.Core.Result;

internal sealed class ValidateLicenseTypesWhitelistResultProcessor : IResultProcessor
{
    private readonly ILogger _logger;
    private readonly ExtractLicensesSettingsBase _settings;

    public ValidateLicenseTypesWhitelistResultProcessor(
        ExtractLicensesSettingsBase settings,
        ILogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task ProcessResultsAsync(IEnumerable<PackageReference> packageReferences)
    {
        if (packageReferences == null)
        {
            throw new ArgumentNullException(nameof(packageReferences));
        }

        var whitelist = _settings.LicenseTypeWhitelist;
        if (!whitelist.Any())
        {
            return Task.CompletedTask;
        }

        _logger.LogDebug($"Validating package-references against whitelist ({string.Join(", ", whitelist)})");

        LicenseTypeValidator.Validate(packageReferences, whitelist, _logger, isWhitelist: true);
        return Task.CompletedTask;
    }
}
