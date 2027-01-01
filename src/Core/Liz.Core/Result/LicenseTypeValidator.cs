using Liz.Core.Logging;
using Liz.Core.Logging.Contracts;
using Liz.Core.PackageReferences.Contracts.Models;
using Liz.Core.Result.Contracts.Exceptions;

namespace Liz.Core.Result;

internal static class LicenseTypeValidator
{
    public static void Validate(
        IEnumerable<PackageReference> packageReferences,
        IEnumerable<string> entries,
        ILogger logger,
        bool isWhitelist)
    {
        var listName = isWhitelist ? "whitelist" : "blacklist";
        var listed = entries.ToHashSet(StringComparer.InvariantCultureIgnoreCase);
        var invalid = new List<string>();

        bool IsAllowed(string type) => listed.Contains(type) == isWhitelist;

        foreach (var package in packageReferences)
        {
            var info = package.LicenseInformation;
            if (!info.Types.Any())
            {
                continue;
            }

            if (info.ParsedExpression is { } expression)
            {
                if (expression.IsSatisfiedBy(IsAllowed))
                {
                    var rejected = expression.Types.Where(type => !IsAllowed(type)).ToArray();
                    if (rejected.Length > 0)
                    {
                        logger.LogWarning($"{package.Name} ({package.Version}) satisfies the {listName} " +
                                          $"with only some choices in '{expression.Text}'. " +
                                          $"Disallowed license types: {string.Join(", ", rejected)}.");
                    }

                    continue;
                }
            }
            // Preserve the existing rules for types inferred from text or URL mappings.
            else if (isWhitelist ? info.Types.Any(IsAllowed) : info.Types.All(IsAllowed))
            {
                continue;
            }

            invalid.Add($"> {package.Name} ({package.Version}): {info.DisplayTypes}");
        }

        if (invalid.Count > 0)
        {
            var message = "The determined package-references contain invalid license-types according to the provided " +
                          $"{listName} ({string.Join(", ", entries)}):{Environment.NewLine}" +
                          string.Join(Environment.NewLine, invalid);
            throw new LicenseTypesInvalidException(message);
        }
    }
}
