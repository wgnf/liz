using Liz.Core.Logging;
using Liz.Core.Logging.Contracts;
using Liz.Core.PackageReferences.Contracts.Models;
using Liz.Core.Result.Contracts;
using Liz.Core.Settings;

namespace Liz.Core.Result;

internal sealed class ValidateLicenseTypesBlacklistResultProcessor : IResultProcessor
{
    private readonly ILogger _logger;
    private readonly ExtractLicensesSettingsBase _settings;

    public ValidateLicenseTypesBlacklistResultProcessor(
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

        var blacklist = _settings.LicenseTypeBlacklist;
        if (!blacklist.Any())
        {
            return Task.CompletedTask;
        }

        _logger.LogDebug($"Validating package-references against blacklist ({string.Join(", ", blacklist)})");

        LicenseTypeValidator.Validate(packageReferences, blacklist, _logger, isWhitelist: false);
        return Task.CompletedTask;
    }
}
